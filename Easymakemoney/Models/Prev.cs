using System.Globalization;
using System.Text.RegularExpressions;
using Easymakemoney.Utilities;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>
    /// Prévisions (lots backend PREV, contrat docs/prev-gestion.md) : suivi en direct du plan (§ 8, r2), plan suivi (§ 5)
    /// et « Est-ce que je peux dépenser… ? » (§ 9). Montants en cents entiers dans la devise du site, ratios en nombres
    /// (1.0 = 100 %), dates AAAA-MM-JJ. Ce sont des estimations : le serveur calcule, l'application affiche tel quel.
    /// </summary>
    public class PrevTracking
    {
        public PrevPlanRef? plan { get; set; }
        public PrevPeriodRef? period { get; set; }
        public PrevWindow? window { get; set; }

        /// <summary>Pire couleur du jour : green, orange, red ou none.</summary>
        public string? color { get; set; }

        /// <summary>NO_PLAN, NO_PERIOD ou PERIOD_NOT_IN_PLAN quand il n'y a rien à suivre ; null sinon.</summary>
        public string? reason { get; set; }

        public List<PrevTrackingLine> lines { get; set; } = new();
        public PrevSales? sales { get; set; }
        public PrevProfitability? profitability { get; set; }

        /// <summary>Mises en garde du serveur (codes) : ESTIMATES, BUDGET_CHANGED_SINCE_PLAN…</summary>
        public List<string> caveats { get; set; } = new();

        /// <summary>
        /// Pastilles du tableau de bord de la période, par clé connue (sales, profitability, purchases, trip, advertising, other,
        /// shipping). Lues à part par <see cref="PrevRules.ReadDashboardPlan"/> : une pastille illisible est écartée sans
        /// emporter le reste du suivi.
        /// </summary>
        [JsonIgnore]
        public Dictionary<string, PrevBadge> Badges { get; set; } = new();

        public bool HasTracking => plan != null && string.IsNullOrEmpty(reason) && period != null;

        public PrevBadge? Badge(string? key) => key != null && Badges.TryGetValue(key, out var badge) ? badge : null;

        /// <summary>Postes du suivi du tableau de bord : les quatre du plan, plus le port quand le plan en a donné (pastille servie).</summary>
        public List<PrevTrackingLine> FollowUpLines()
        {
            var result = PlanLines();
            if (Badges.ContainsKey("shipping") && lines.FirstOrDefault(line => line.category == "shipping") is { } shipping)
                result.Add(shipping);
            return result;
        }

        /// <summary>Les quatre postes du plan, dans l'ordre du web ; le port et tout poste inconnu sont écartés.</summary>
        public List<PrevTrackingLine> PlanLines() =>
            PrevRules.Categories
                .Select(category => lines.FirstOrDefault(line => line.category == category))
                .Where(line => line != null)
                .Select(line => line!)
                .ToList();
    }

    /// <summary>
    /// Pastille d'un compteur du tableau de bord de la période (clé « badges » de GET dashboard/collection/{id}) :
    /// libellé court déjà traduit par le serveur, état, et parfois une explication. Toujours un symbole en plus de la couleur.
    /// </summary>
    public class PrevBadge
    {
        [JsonIgnore]
        public string Key { get; set; } = string.Empty;

        public string? state { get; set; }
        public string? label { get; set; }
        public string? reason { get; set; }

        /// <summary>Lot LISIBILITÉ C (serveur lisibilite-c) : montant au-delà du plan, en cents ; null quand il n'est pas servi.</summary>
        public long? overAmount { get; set; }

        /// <summary>on_track, watch, off_track ou none ; tout autre état devient none.</summary>
        public string State => PrevRules.BadgeStates.Contains(state ?? string.Empty) ? state! : "none";

        public string Symbol => PrevRules.BadgeSymbol(State);
        public Color StateColor => PrevRules.BadgeColor(State);

        /// <summary>
        /// Le libellé du serveur prime (« Au-delà du plan de 376,81 $ ») ; sans lui, un montant au-delà du plan s'écrit « Au-delà du
        /// plan de X », sinon le mot de l'état (« Hors plan » en repli).
        /// </summary>
        public string Label => !string.IsNullOrWhiteSpace(label)
            ? label.Trim()
            : overAmount is > 0 && State == "off_track"
                ? FigureTexts.OverPlan(SiteCurrency.FormatCents(overAmount.Value, null, SiteCurrency.CurrentCurrency))
                : PrevRules.BadgeWord(State);
        public string Text => $"{Symbol} {Label}";

        /// <summary>Explication à montrer au toucher ; null quand le serveur n'en donne pas.</summary>
        public string? ReasonText => PrevRules.BadgeReasonText(reason);
    }

    public class PrevPlanRef
    {
        public int id { get; set; }
        public int version { get; set; }
        public string? from { get; set; }
        public string? to { get; set; }
    }

    public class PrevPeriodRef
    {
        public int id { get; set; }
        public string? periodKey { get; set; }
        public string? name { get; set; }
        public string? from { get; set; }
        public string? to { get; set; }

        /// <summary>
        /// Nom du serveur (« Hiver 2026-2027 ») ; sans lui, le nom déduit de la clé (« 2027-Q1 » → « Hiver 2026-2027 », LISIBILITÉ C),
        /// sinon la clé telle quelle.
        /// </summary>
        public string Label => !string.IsNullOrWhiteSpace(name)
            ? name.Trim()
            : FigureTexts.GeneratedPeriodName(periodKey) is { } generated
                ? generated
                : !string.IsNullOrWhiteSpace(periodKey) ? periodKey.Trim() : $"Période {id}";

        /// <summary>Nombre de jours de la période, bornes comprises ; null sans dates lisibles.</summary>
        public int? Days => FigureTexts.DaysBetween(from, to);

        public string DatesText => from == null || to == null ? string.Empty : $"Du {PrevRules.Range(from, to)}";
    }

    /// <summary>
    /// Fenêtre suivie, aujourd'hui compris (§ 20.8) : dayIndex vaut 1 le premier jour (0 avant) ; c'est lui qui donne « jour X sur Y ».
    /// Absent (serveur d'avant), le libellé n'est pas écrit.
    /// </summary>
    public class PrevWindow
    {
        public string? from { get; set; }
        public string? to { get; set; }
        public int days { get; set; }
        public int elapsedDays { get; set; }
        public int? dayIndex { get; set; }

        /// <summary>Part du jour comptée dans les ventes attendues ; null hors fenêtre.</summary>
        public double? todayShare { get; set; }

        /// <summary>Lot LISIBILITÉ C (serveur lisibilite-c) : libellé rédigé par le serveur, affiché tel quel ; absent avec un serveur d'avant.</summary>
        public string? label { get; set; }

        /// <summary>« Jour 13 du plan sur 90 » ; vide sans dayIndex ou sans durée.</summary>
        public string DayText => dayIndex is { } index && days > 0 ? FigureTexts.PlanDay(index, days) : string.Empty;
    }

    public class PrevTrackingLine
    {
        public string category { get; set; } = string.Empty;
        public string? label { get; set; }
        public long planned { get; set; }
        public long actual { get; set; }

        /// <summary>« Il vous reste » ; négatif quand le poste est dépassé.</summary>
        public long remaining { get; set; }

        /// <summary>Réel / prévu (1.0 = 100 %) ; null quand rien n'est prévu.</summary>
        public double? ratio { get; set; }

        public string? status { get; set; }
        public string? color { get; set; }

        [JsonIgnore]
        public string? Currency { get; set; }

        public string Title => PrevRules.CategoryLabel(category);
        public string StateText => PrevRules.ColorWord(color);
        public string Symbol => PrevRules.ColorSymbol(color);
        public Color StateColor => PrevRules.ColorOf(color);

        public string PlannedText => $"Prévu {SiteCurrency.FormatCents(planned, null, Currency)}";
        public string ActualText => $"Dépensé {SiteCurrency.FormatCents(actual, null, Currency)}";

        public string RemainingText => ratio == null && planned == 0
            ? "Non prévu dans le plan"
            : remaining < 0
                ? FigureTexts.OverPlan(SiteCurrency.FormatCents(-remaining, null, Currency))
                : $"Il vous reste {SiteCurrency.FormatCents(remaining, null, Currency)}";

        /// <summary>Poste que le plan n'a pas prévu (statut none ou rien de prévu) : replié sous « Autres postes (non prévus) ».</summary>
        public bool IsUnplanned => status == "none" || planned == 0;

        /// <summary>Valeur de la barre, plafonnée à 1 ; le vrai pourcentage est écrit à côté.</summary>
        public double Progress => ratio is { } value && value > 0 ? Math.Min(1, value) : 0;

        public string PercentText => ratio is { } value ? Utilities.FigureTexts.Percent(Math.Round(value * 100, MidpointRounding.AwayFromZero), "0") : string.Empty;
    }

    public class PrevSales
    {
        public long expected { get; set; }
        public long actual { get; set; }
        public long planned { get; set; }

        /// <summary>(réel − attendu) / attendu ; null le premier jour.</summary>
        public double? gap { get; set; }

        public string? status { get; set; }
        public string? color { get; set; }
        public bool early { get; set; }
        public string? notice { get; set; }
    }

    public class PrevProfitability
    {
        public long resultToDate { get; set; }
        public long grossMarginToDate { get; set; }
        public long fixedCostsToDate { get; set; }
        public long projectedResult { get; set; }
        public long projectedSales { get; set; }
        public long? breakEvenSales { get; set; }
        public string? status { get; set; }
        public string? color { get; set; }
        public bool early { get; set; }

        /// <summary>
        /// Lot TABLEAU-PERIODE (serveur PROJ-PRUDENTE) : "pace" ou "plan" (réel à ce jour + prévu restant du plan). Lu à part par
        /// <see cref="PrevRules.ReadDashboardPlan"/> : une forme inattendue est ignorée sans emporter le suivi.
        /// </summary>
        [JsonIgnore]
        public string? ProjectionBasis { get; set; }

        /// <summary>Lot TABLEAU-PERIODE (serveur RESULTAT-OUVERT) : premier jour compté du résultat à date (AAAA-MM-JJ) ; null sinon.</summary>
        [JsonIgnore]
        public string? Since { get; set; }
    }

    /// <summary>Plan suivi (GET gestion/prev/plans/current). validatedBy (un courriel) n'est jamais lu ni affiché.</summary>
    public class PrevCurrentPlan
    {
        public int id { get; set; }
        public int version { get; set; }
        public string? from { get; set; }
        public string? to { get; set; }
        public PrevPending? pending { get; set; }
        public int? tripId { get; set; }
        public List<PrevPlanBudget> budgets { get; set; } = new();

        /// <summary>Vrai tant que le plan suit au moins une période ; absent = non dit.</summary>
        public bool? followed { get; set; }

        /// <summary>Date et heure de validation (ATOM) ; seul le jour est montré.</summary>
        public string? validatedAt { get; set; }

        /// <summary>periods = plan par périodes ; free = ancien plan en mois (periods vide).</summary>
        public string? scope { get; set; }

        public List<PrevPlanPeriod>? periods { get; set; }

        /// <summary>« En bref » (clé « summary »), lu en option : null quand le serveur ne le sert pas ou sous une forme inattendue.</summary>
        public PrevSummary? summary { get; set; }
    }

    public class PrevPending
    {
        public string? from { get; set; }
        public string? to { get; set; }
    }

    public class PrevPlanBudget
    {
        public int periodId { get; set; }
        public string? periodKey { get; set; }
        public string? from { get; set; }
        public string? to { get; set; }

        /// <summary>current = période en cours (réel déjà engagé + plan) ; plan = budgets du plan seuls.</summary>
        public string? mode { get; set; }

        public Dictionary<string, long> planned { get; set; } = new();

        [JsonIgnore]
        public string? Currency { get; set; }

        public string DatesText => PrevRules.Range(from, to);
        public bool IsCurrent => mode == "current";

        public string LinesText => string.Join(" · ", PrevRules.Categories
            .Where(category => planned.TryGetValue(category, out var value) && value > 0)
            .Select(category => $"{PrevRules.CategoryLabel(category)} {SiteCurrency.FormatCents(planned[category], null, Currency)}"))
            is { Length: > 0 } text ? text : "Aucune dépense prévue";
    }

    /// <summary>Réponse 202 de « Est-ce que je peux dépenser… ? » (§ 9) : le verdict est celui du serveur, jamais déduit.</summary>
    public class PrevSpendResult
    {
        public string? notice { get; set; }
        public PrevSpendRequest? spend { get; set; }
        public PrevPlanRef? plan { get; set; }
        public PrevPeriodRef? period { get; set; }
        public PrevSpendBudget? budget { get; set; }
        public long beyondPlan { get; set; }
        public long threshold { get; set; }
        public string? verdict { get; set; }
        public PrevSpendFigures? before { get; set; }
        public PrevSpendFigures? after { get; set; }
        public List<string> caveats { get; set; } = new();
        public int cost { get; set; }

        /// <summary>Lignes à montrer telles quelles, dans l'ordre servi (§ 20.9) ; absentes avec un serveur d'avant.</summary>
        public List<PrevSpendImpact>? impacts { get; set; }

        /// <summary>within_plan, affordable, affordable_unprofitable, not_affordable ou unknown ; toute autre valeur devient unknown.</summary>
        public string Verdict => PrevRules.Verdicts.Contains(verdict ?? string.Empty) ? verdict! : "unknown";
    }

    public class PrevSpendRequest
    {
        public long amount { get; set; }
        public string? category { get; set; }
        public string? date { get; set; }
    }

    public class PrevSpendBudget
    {
        public long planned { get; set; }
        public long actual { get; set; }
        public long remaining { get; set; }
        public long plan { get; set; }
    }

    public class PrevSpendFigures
    {
        public long? treasuryLowest { get; set; }

        /// <summary>Jour de la trésorerie la plus basse ; null sans solde.</summary>
        public string? treasuryLowestDate { get; set; }

        public long? treasuryEnd { get; set; }
        public long? result { get; set; }
        public long? sales { get; set; }
        public long? breakEven { get; set; }
    }

    /// <summary>Une ligne « avant → après » du résultat d'une dépense.</summary>
    public class PrevSpendRow
    {
        public string Label { get; set; } = string.Empty;
        public string BeforeText { get; set; } = string.Empty;
        public string AfterText { get; set; } = string.Empty;
    }

    /// <summary>Textes, couleurs et contrôles des prévisions ; un code inconnu donne un texte neutre, jamais un plantage.</summary>
    public static class PrevRules
    {
        public static readonly IReadOnlyList<string> Categories = new[] { "purchases", "trip", "advertising", "other" };

        /// <summary>Postes acceptés par « Est-ce que je peux dépenser… ? », dans l'ordre du web.</summary>
        public static readonly IReadOnlyList<string> SpendCategories = new[] { "purchases", "advertising", "trip", "other" };

        public static readonly IReadOnlyList<string> Verdicts = new[] { "within_plan", "affordable", "affordable_unprofitable", "not_affordable", "unknown" };

        public const string EstimatesText = "Estimations : calculées par l'application à partir de vos chiffres et du plan validé.";

        /// <summary>Clés de pastilles connues ; toute autre clé servie est ignorée.</summary>
        public static readonly IReadOnlyList<string> BadgeKeys = new[] { "sales", "profitability", "purchases", "trip", "advertising", "other", "shipping" };

        public static readonly IReadOnlyList<string> BadgeStates = new[] { "on_track", "watch", "off_track", "none" };

        // Compteurs du tableau de bord de la période qui portent une pastille (titres affichés tels quels).
        public const string CounterSales = "Ventes d'articles";
        public const string CounterResult = "Résultat de la période";
        public const string CounterResultAfterFixed = "Résultat après frais fixes";
        public const string CounterPurchases = "Investi en stock pendant la période";
        public const string CounterNotes = "Notes de frais";
        public const string CounterShipping = "Port payé aux fournisseurs";

        /// <summary>
        /// Compteur du tableau de bord qui porte la pastille d'une clé ; null quand la clé n'a pas de compteur (voyage, publicité :
        /// leur pastille n'est que dans « Budget par poste » et le suivi). La rentabilité va sur le résultat après frais fixes
        /// quand la période en a, sinon sur le résultat de la période.
        /// </summary>
        public static string? DashboardCounter(string? key, bool hasFixedCosts) => key switch
        {
            "sales" => CounterSales,
            "profitability" => hasFixedCosts ? CounterResultAfterFixed : CounterResult,
            "purchases" => CounterPurchases,
            "other" => CounterNotes,
            "shipping" => CounterShipping,
            _ => null,
        };

        public static string BadgeSymbol(string? state) => state switch
        {
            "on_track" => "✓",
            "watch" => "!",
            "off_track" => "✕",
            _ => "–",
        };

        public static Color BadgeColor(string? state) => state switch
        {
            "on_track" => ColorOf("green"),
            "watch" => ColorOf("orange"),
            "off_track" => ColorOf("red"),
            _ => ColorOf(null),
        };

        /// <summary>Libellé de secours, quand le serveur n'en sert pas.</summary>
        public static string BadgeWord(string? state) => state switch
        {
            "on_track" => "Dans le plan",
            "watch" => "À surveiller",
            "off_track" => FigureTexts.OffPlan,
            _ => "Non suivi",
        };

        /// <summary>Une explication servie en code (MAJUSCULES_SOULIGNÉES) est traduite ; un texte est montré tel quel.</summary>
        public static string? BadgeReasonText(string? reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return null;
            var text = reason.Trim();
            return Regex.IsMatch(text, "^[A-Z][A-Z0-9_]+$") ? CaveatText(text) : text;
        }

        /// <summary>
        /// Lecture tolérante de la clé « plan » de GET dashboard/collection/{id} : null, absente ou illisible donne null (rien ne
        /// change à l'écran) ; sinon la réponse de gestion/prev/suivi, avec ses pastilles. Une pastille de clé inconnue ou mal
        /// formée est ignorée.
        /// </summary>
        public static PrevTracking? ReadDashboardPlan(JToken? token)
        {
            if (token is not JObject value)
                return null;

            PrevTracking? tracking;
            try
            {
                tracking = value.ToObject<PrevTracking>();
            }
            catch (JsonException)
            {
                return null;
            }

            if (tracking == null)
                return null;

            tracking.lines = (tracking.lines ?? new()).Where(line => line != null).ToList();
            tracking.caveats = (tracking.caveats ?? new()).Where(code => !string.IsNullOrWhiteSpace(code)).ToList();
            if (tracking.profitability != null && value["profitability"] is JObject profitability)
            {
                tracking.profitability.ProjectionBasis = Text(profitability["projectionBasis"]);
                tracking.profitability.Since = Text(profitability["since"]) is { } since
                    && DateTime.TryParseExact(since, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                        ? since
                        : null;
            }
            if (value["badges"] is JObject badges)
            {
                foreach (var key in BadgeKeys)
                {
                    if (badges[key] is JObject badge)
                    {
                        tracking.Badges[key] = new PrevBadge
                        {
                            Key = key,
                            state = Text(badge["state"]),
                            label = Text(badge["label"]),
                            reason = Text(badge["reason"]),
                            overAmount = badge["overAmount"] is JValue { Type: JTokenType.Integer } over ? over.Value<long>() : null,
                        };
                    }
                }
            }

            return tracking;
        }

        private static string? Text(JToken? token) => token is JValue { Type: JTokenType.String } value ? value.Value<string>() : null;

        public static string CategoryLabel(string? category) => category switch
        {
            "purchases" => "Achats de stock",
            "trip" => "Voyage d'achat",
            "advertising" => "Publicité",
            "other" => "Autres dépenses",
            _ => "Autre poste",
        };

        public static string ColorWord(string? color) => color switch
        {
            "green" => "Dans le plan",
            "orange" => "À surveiller",
            "red" => "Au-delà du plan",
            _ => "Non suivi",
        };

        /// <summary>Jamais la couleur seule : un symbole l'accompagne toujours.</summary>
        public static string ColorSymbol(string? color) => color switch
        {
            "green" => "✓",
            "orange" => "!",
            "red" => "✕",
            _ => "–",
        };

        public static Color ColorOf(string? color) => color switch
        {
            "green" => Color.FromArgb("#15803D"),
            "orange" => Color.FromArgb("#B45309"),
            "red" => Color.FromArgb("#B91C1C"),
            _ => Color.FromArgb("#6B7280"),
        };

        public static string ReasonText(string? reason) => reason switch
        {
            "NO_PLAN" => "Aucun plan en cours pour l'instant. Faites-en un dans « Nouveau plan », puis suivez-le ici au jour le jour.",
            "NO_PERIOD" => "Aucune période en cours : créez la période du moment pour suivre le plan.",
            "PERIOD_NOT_IN_PLAN" => "Cette période n'est pas couverte par un plan suivi.",
            "NOT_STARTED" => "Cette période n'a pas encore commencé : son suivi démarrera le premier jour.",
            _ => "Rien à suivre pour l'instant.",
        };

        /// <summary>Lot TABLEAU-PERIODE (serveur PROJ-PRUDENTE) : projection prudente, réel à ce jour + prévu restant du plan.</summary>
        public const string ProjectionFromPlan = "PROJECTION_FROM_PLAN";

        public const string ProjectionFromPlanText = "Projection prudente : le réel à ce jour plus ce que le plan prévoit pour la suite.";

        /// <summary>La projection vient du plan (projectionBasis "plan", ou la mise en garde PROJECTION_FROM_PLAN).</summary>
        public static bool IsProjectionFromPlan(PrevTracking tracking) =>
            tracking.profitability?.ProjectionBasis == "plan" || tracking.caveats.Contains(ProjectionFromPlan);

        /// <summary>
        /// Titre de la carte des ventes : le libellé de la pastille des ventes quand le serveur le donne (le même mot qu'en haut du
        /// tableau de bord, lot TABLEAU-PERIODE), sinon l'état traduit comme avant.
        /// </summary>
        public static string SalesTitle(PrevTracking tracking) =>
            tracking.Badge("sales") is { label: { } label } && !string.IsNullOrWhiteSpace(label)
                ? $"Ventes : {label.Trim()}"
                : SalesStatusText(tracking.sales?.status);

        public static string SalesStatusText(string? status) => status switch
        {
            "on_track" => "Ventes dans le rythme du plan",
            "behind" => "Ventes en retard sur le plan",
            "far_behind" => "Ventes très en retard sur le plan",
            _ => "Ventes non suivies",
        };

        public static string ProfitabilityText(string? status) => status switch
        {
            "profitable" => "Au-dessus du point mort : rentable à ce rythme",
            "below_break_even" => "Sous le point mort : pas encore rentable à ce rythme",
            _ => "Rentabilité non calculable",
        };

        public static string VerdictText(string verdict) => verdict switch
        {
            "within_plan" => "Oui : cette dépense tient dans le budget du plan.",
            "affordable" => "Possible : elle dépasse le budget du plan, mais votre trésorerie le supporte.",
            "affordable_unprofitable" => "Possible, mais vous passez sous le point mort.",
            "not_affordable" => "Déconseillé : votre trésorerie ne le supporterait pas.",
            _ => "Impossible de conclure avec les chiffres disponibles.",
        };

        public static string VerdictSymbol(string verdict) => verdict switch
        {
            "within_plan" or "affordable" => "✓",
            "not_affordable" => "✕",
            _ => "!",
        };

        public static Color VerdictColor(string verdict) => verdict switch
        {
            "within_plan" or "affordable" => ColorOf("green"),
            "not_affordable" => ColorOf("red"),
            _ => ColorOf("orange"),
        };

        public static string CaveatText(string? code) => code switch
        {
            "ESTIMATES" => "Ce sont des estimations.",
            "NO_MARGIN_HISTORY" => "Pas encore d'historique de marge : une marge de départ est utilisée.",
            "ADS_EFFECT_ASSUMED_ZERO" => "L'effet de la publicité sur les ventes n'est pas compté.",
            "SHORT_HISTORY" => "Historique de ventes court : les chiffres sont moins sûrs.",
            "NO_CASH_BALANCE" => "Aucun solde de trésorerie saisi : la trésorerie n'est pas calculée.",
            "CASH_BALANCE_DATED" => "Le dernier solde de trésorerie saisi est ancien.",
            "LAST_YEAR_MISSING_USED_PACE" => "Pas de chiffres de l'an dernier : le rythme actuel est utilisé.",
            "STOCK_RUNS_OUT" => "Le stock risque de manquer avant la fin.",
            "BUDGET_NOT_FROM_PLAN" => "Le budget de cette période n'a pas été écrit par le plan.",
            "EARLY_IN_PERIOD" => "Début de période : les ventes et la rentabilité ne sont pas encore significatives.",
            "BUDGET_CHANGED_SINCE_PLAN" => "Un budget a été modifié depuis le plan.",
            "TARGET_EXCEEDS_STOCK" => "Les ventes visées dépassent le stock disponible : elles sont limitées à ce que le stock permet de vendre.",
            "UNKNOWN_COST" => "Des articles n'ont pas de prix d'achat connu : la marge est moins sûre.",
            "AVERAGE_MISSING_USED_PACE" => "Pas assez de périodes passées pour une moyenne : le rythme actuel est utilisé.",
            "TAXES_ESTIMATED" => "Les impôts et taxes sont estimés.",
            "TAXES_EXCLUDED" => "Les impôts et taxes ne sont pas comptés.",
            "EARLIER_PERIOD_REPLANNED" => "Une période plus tôt a été replanifiée par un plan plus récent : les chiffres de départ de celle-ci viennent encore de l'ancien calcul.",
            "ITEMS_AFTER_END" => "Des dépenses datées après la fin du plan ne sont pas comptées.",
            "PERIOD_HAS_OWN_PLAN" => "Cette période garde son propre plan.",
            "NO_LAST_YEAR" => "Pas de chiffres l'an dernier pour comparer.",
            "LAST_YEAR_TOO_SMALL" => "Les ventes de l'an dernier sont trop faibles pour une comparaison utile.",
            ProjectionFromPlan => ProjectionFromPlanText,
            _ => "Remarque de l'application sur ce calcul.",
        };

        /// <summary>« 01/12 au 31/12 » à partir de dates AAAA-MM-JJ ; une date illisible est écrite telle quelle.</summary>
        public static string Range(string? from, string? to) => $"{Day(from)} au {Day(to)}";

        public static string Day(string? iso) =>
            DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? FigureTexts.Day(date)
                : iso ?? "?";

        /// <summary>
        /// Corps de POST gestion/prev/depense et contrôles avant l'envoi : montant strictement positif, poste connu, date entre
        /// aujourd'hui et la fin du plan. Les problèmes sont rangés sous les noms du serveur (amount, category, date).
        /// </summary>
        public static (Dictionary<string, object>? Body, Dictionary<string, string> Problems) SpendBody(
            long? amountCents, string? category, DateTime date, DateTime today, string? planTo)
        {
            var problems = new Dictionary<string, string>();
            if (amountCents is not { } amount)
                problems["amount"] = "Indiquez un montant.";
            else if (amount <= 0)
                problems["amount"] = "Le montant doit être supérieur à zéro.";

            if (category == null || !SpendCategories.Contains(category))
                problems["category"] = "Choisissez un poste.";

            var end = DateTime.TryParseExact(planTo, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                ? parsed
                : (DateTime?)null;
            if (date.Date < today.Date)
                problems["date"] = "La date ne peut pas être passée.";
            else if (end is { } last && date.Date > last)
                problems["date"] = $"La date doit être au plus tard le {FigureTexts.Day(last)}, fin du plan.";

            if (problems.Count > 0)
                return (null, problems);

            return (new Dictionary<string, object>
            {
                ["amount"] = amountCents!.Value,
                ["category"] = category!,
                ["date"] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ["locale"] = "fr",
            }, problems);
        }

        /// <summary>Lignes « avant → après » ; une valeur nulle s'écrit « non calculable ».</summary>
        public static List<PrevSpendRow> SpendRows(PrevSpendResult result, string? currency)
        {
            string Money(long? cents) => cents is { } value ? SiteCurrency.FormatCents(value, null, currency) : "non calculable";
            var before = result.before ?? new PrevSpendFigures();
            var after = result.after ?? new PrevSpendFigures();
            return new List<PrevSpendRow>
            {
                new() { Label = "Trésorerie la plus basse", BeforeText = Money(before.treasuryLowest), AfterText = Money(after.treasuryLowest) },
                new() { Label = "Trésorerie de fin", BeforeText = Money(before.treasuryEnd), AfterText = Money(after.treasuryEnd) },
                new() { Label = "Résultat", BeforeText = Money(before.result), AfterText = Money(after.result) },
                new() { Label = "Ventes", BeforeText = Money(before.sales), AfterText = Money(after.sales) },
                new() { Label = "Point mort", BeforeText = Money(before.breakEven), AfterText = Money(after.breakEven) },
            };
        }

        /// <summary>Message pour un refus du serveur ; null quand l'erreur doit suivre le circuit habituel.</summary>
        public static string? RefusalText(string? code) => code switch
        {
            "NO_PLAN" => "Aucun plan suivi pour cette date : la question se pose sur les budgets d'un plan en cours.",
            "PLAN_OUTDATED" => "Le plan a changé entre-temps : l'écran a été relu, reposez la question.",
            "AI_NOT_INCLUDED" => "L'IA n'est pas comprise dans votre formule.",
            "AI_CREDITS_EXHAUSTED" => "Vos crédits IA du mois sont épuisés.",
            "AI_DAILY_LIMIT" => "Limite du jour atteinte pour l'IA : réessayez demain.",
            "TOO_MANY_REQUESTS" => "Trop de demandes en peu de temps : réessayez dans un instant.",
            _ => null,
        };
    }
}
