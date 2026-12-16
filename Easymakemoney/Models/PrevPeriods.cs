using System.Globalization;
using Easymakemoney.Utilities;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>
    /// Un plan se fait par périodes (lot backend PREV-CLAIR, contrat docs/prev-gestion.md § 19-20) : de 1 à maxPeriods périodes
    /// consécutives (« de [période] à [période] »), jamais en mois. Le serveur dérive le début, la fin et les mois ; l'application
    /// ne propose que des choix qu'il accepte et montre ses refus en clair.
    /// </summary>
    public class PrevPlannable
    {
        public string? today { get; set; }
        public string? frequency { get; set; }

        /// <summary>4 (2 en semestres) ; absent ou nul, 4.</summary>
        public int maxPeriods { get; set; }

        public List<PrevPlannablePeriod>? periods { get; set; }
    }

    /// <summary>Une période qu'on peut planifier (GET gestion/prev/periodes) : nom du serveur, dates en lecture seule, plan déjà suivi.</summary>
    public class PrevPlannablePeriod : PrevPeriodRef
    {
        /// <summary>current ou future.</summary>
        public string? state { get; set; }

        /// <summary>Plan suivi de la période ; null sans plan. scope « free » = ancien plan en mois qui la couvre.</summary>
        public PrevPeriodPlanRef? plan { get; set; }

        public bool IsCurrent => state == "current";

        /// <summary>« Hiver 2026-2027 (en cours) » : texte de la liste de choix.</summary>
        public string ChoiceText => IsCurrent ? $"{Label} (en cours)" : Label;
    }

    public class PrevPeriodPlanRef
    {
        public int planId { get; set; }
        public int version { get; set; }
        public string? scope { get; set; }
    }

    /// <summary>Ce que « Valider » reprend à un plan suivi touché (§ 19.4) : takes = périodes reprises, keeps = où il reste suivi.</summary>
    public class PrevReplace
    {
        public int planId { get; set; }
        public int version { get; set; }
        public string? scope { get; set; }
        public List<PrevPeriodRef>? takes { get; set; }
        public List<PrevPeriodRef>? keeps { get; set; }
    }

    /// <summary>Comparaison à l'an dernier rédigée par le serveur (§ 20.7) : le texte n'est montré que si shown ; jamais recalculée ici.</summary>
    public class PrevVsLastYear
    {
        public double? ratio { get; set; }
        public string? text { get; set; }
        public bool shown { get; set; }
        public string? reason { get; set; }

        /// <summary>Le texte du serveur quand il est à montrer ; sinon null (rien à l'écran).</summary>
        public string? ShownText => shown && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;
    }

    /// <summary>Une période d'un plan servi (§ 20.3) : suivie par ce plan, ou reprise par un plan plus récent.</summary>
    public class PrevPlanPeriod : PrevPeriodRef
    {
        public bool followed { get; set; }
        public PrevPlanVersionRef? replacedBy { get; set; }
        public List<string>? caveats { get; set; }
    }

    public class PrevPlanVersionRef
    {
        public int planId { get; set; }
        public int version { get; set; }
    }

    /// <summary>Mois des plans suivis, prévu contre réel (GET gestion/prev/plans/current/mois, § 16.4 et § 20.6).</summary>
    public class PrevPlanMonths
    {
        public string? notice { get; set; }
        public PrevPlanRef? plan { get; set; }
        public List<PrevPlanMonthsPlan>? plans { get; set; }
        public string? today { get; set; }
        public List<PrevPlanMonth>? months { get; set; }

        /// <summary>« En bref » (clé « summary »), lu en option : null quand le serveur ne le sert pas ou sous une forme inattendue.</summary>
        public PrevSummary? summary { get; set; }
    }

    public class PrevPlanMonthsPlan
    {
        public int id { get; set; }
        public int version { get; set; }
        public string? scope { get; set; }
    }

    public class PrevPlanMonth
    {
        public int planId { get; set; }
        public int version { get; set; }
        public string? scope { get; set; }
        public int periodId { get; set; }
        public int index { get; set; }
        public string? from { get; set; }
        public string? to { get; set; }
        public int? days { get; set; }
        public bool partial { get; set; }
        public int? fullDays { get; set; }
        public bool clipped { get; set; }

        /// <summary>past, current ou future.</summary>
        public string? state { get; set; }

        public PrevMonthFigures? planned { get; set; }

        /// <summary>Null pour un mois à venir : pas de réel, jamais des zéros.</summary>
        public PrevMonthFigures? actual { get; set; }

        /// <summary>Réel − prévu ramené aux jours écoulés, calculé par le serveur.</summary>
        public PrevMonthFigures? delta { get; set; }

        /// <summary>
        /// Lot LISIBILITÉ C (serveur lisibilite-c) : la part du prévu déjà écoulée, celle à laquelle l'écart compare, en cents ;
        /// null pour un mois à venir ou avec un serveur d'avant (le prévu du mois est alors montré comme avant).
        /// </summary>
        public PrevMonthFigures? plannedToDate { get; set; }

        /// <summary>Clé de la période du mois (« 2027-Q1 ») ; jamais montrée quand un nom existe.</summary>
        public string? period { get; set; }

        /// <summary>Lot LISIBILITÉ C : nom lisible de la période du mois (« Hiver 2026-2027 ») ; absent avec un serveur d'avant.</summary>
        public string? periodName { get; set; }

        public PrevVsLastYear? vsLastYear { get; set; }
        public List<string>? caveats { get; set; }
    }

    public class PrevMonthFigures
    {
        public long? sales { get; set; }
        public long? grossMargin { get; set; }
        public long? purchases { get; set; }
        public string? through { get; set; }
    }

    /// <summary>Une ligne d'impact de « Puis-je dépenser ? » (§ 20.9), montrée telle quelle dans l'ordre servi. Montants en cents.</summary>
    public class PrevSpendImpact
    {
        /// <summary>category, global, result ou treasury ; tout autre genre est écarté.</summary>
        public string? kind { get; set; }

        public string? category { get; set; }
        public string? label { get; set; }
        public bool highlight { get; set; }

        // category, global
        public long? budget { get; set; }
        public long? done { get; set; }
        public long? upcomingEntered { get; set; }
        public long? upcomingPlan { get; set; }
        public long? upcoming { get; set; }
        public long? spend { get; set; }
        public long? remaining { get; set; }
        public bool over { get; set; }

        // result, treasury
        public long? before { get; set; }
        public long? after { get; set; }
        public long? breakEven { get; set; }
        public string? date { get; set; }
        public long? threshold { get; set; }
        public bool below { get; set; }
    }

    /// <summary>Une ligne d'impact prête à l'écran : titre du serveur, détails en clair, mise en évidence écrite (jamais la couleur seule).</summary>
    public class PrevSpendImpactRow
    {
        public string Title { get; set; } = string.Empty;
        public List<string> Lines { get; set; } = new();
        public bool Highlight { get; set; }
        public string HighlightText => Highlight ? "! À regarder" : string.Empty;
        public string Text => string.Join("\n", Lines);
    }

    /// <summary>
    /// Une période d'un plan servi, prête à l'écran « Mon plan » (lot LISIBILITÉ F) : une petite carte avec le nom, les dates, une
    /// pastille (verte « Suivie par ce plan », grise sinon), les achats prévus et, pour la période en cours, ce que veut dire le budget.
    /// </summary>
    public class PrevPlanPeriodRow
    {
        public string Title { get; set; } = string.Empty;
        public string DatesText { get; set; } = string.Empty;
        public string StatusText { get; set; } = string.Empty;
        public bool IsFollowed { get; set; }
        public Color StatusColor => PrevRules.ColorOf(IsFollowed ? "green" : null);
        public bool HasStatus => StatusText.Length > 0;

        /// <summary>Une ligne par poste prévu : « Achats de stock prévus : 2 623,19 $ ».</summary>
        public string BudgetText { get; set; } = string.Empty;
        public bool HasBudget => BudgetText.Length > 0;

        /// <summary>« Période en cours : ce qui est déjà dépensé, plus ce que le plan prévoit jusqu'à la fin. » ; vide sinon.</summary>
        public string CurrentText { get; set; } = string.Empty;
        public bool HasCurrentText => CurrentText.Length > 0;

        /// <summary>Mises en garde de la période.</summary>
        public string NoteText { get; set; } = string.Empty;
        public bool HasNote => NoteText.Length > 0;
    }

    /// <summary>
    /// Un chiffre d'un mois commencé (lot LISIBILITÉ F) : le réel en gros, le prévu à ce jour en petit, puis une phrase colorée qui dit
    /// l'écart en mots. Pour les ventes et la marge, plus = bien (vert) ; pour les achats, plus = attention (orange).
    /// </summary>
    public class PrevMonthFigureRow
    {
        public string Label { get; set; } = string.Empty;

        /// <summary>Le réel, en gros (« 3 970,00 $ »).</summary>
        public string ActualText { get; set; } = string.Empty;

        /// <summary>« Prévu à ce jour : 109,05 $ (740,00 $ pour le mois) ».</summary>
        public string PlannedText { get; set; } = string.Empty;
        public bool HasPlanned => PlannedText.Length > 0;

        /// <summary>« 3 860,95 $ de plus que prévu », « … de moins que prévu » ou « Comme prévu » ; vide sans écart servi.</summary>
        public string GapText { get; set; } = string.Empty;
        public bool HasGap => GapText.Length > 0;

        /// <summary>Vrai quand l'écart va dans le bon sens pour ce poste (vert), faux quand il faut y regarder (orange).</summary>
        public bool IsGood { get; set; }
        public Color GapColor => PrevRules.ColorOf(IsGood ? "green" : "orange");

        /// <summary>✓ ou ! devant la phrase : jamais la couleur seule.</summary>
        public string GapSymbol => HasGap ? PrevRules.ColorSymbol(IsGood ? "green" : "orange") : string.Empty;
    }

    /// <summary>
    /// Un mois du plan, prêt à l'écran (lot LISIBILITÉ F) : une carte avec le mois, une pastille d'état, la période et le plan en petit ;
    /// un mois commencé montre ses trois chiffres (réel, prévu à ce jour, écart en mots), un mois à venir une ligne compacte du prévu.
    /// </summary>
    public class PrevPlanMonthRow
    {
        /// <summary>« Décembre 2026 ».</summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>« Hiver 2026-2027 · plan n° 2 » (le plan seulement quand il y en a plusieurs).</summary>
        public string SubTitle { get; set; } = string.Empty;
        public bool HasSubTitle => SubTitle.Length > 0;

        /// <summary>past, current ou future (servi).</summary>
        public string? State { get; set; }
        public string StateText => PrevPeriodRules.MonthStateText(State);
        public bool HasState => StateText.Length > 0;

        /// <summary>Pastille : bleue en cours, grise terminé, neutre à venir.</summary>
        public Color StateColor => PrevPeriodRules.MonthStateColor(State);
        public Color StateStroke => State == "future" ? PrevPeriodRules.NeutralStroke : StateColor;

        /// <summary>Réel servi : le mois a commencé, ses chiffres sont montrés un par un.</summary>
        public bool HasActual { get; set; }
        public bool IsPlannedOnly => !HasActual;

        public List<PrevMonthFigureRow> Figures { get; set; } = new();

        /// <summary>Mois sans réel : « Prévu : ventes 251,00 $ · marge 98,55 $ · achats 152,45 $ ».</summary>
        public string PlannedText { get; set; } = string.Empty;
        public bool HasPlannedText => IsPlannedOnly && PlannedText.Length > 0;

        /// <summary>Comparaison à l'an dernier rédigée en amont, montrée telle quelle.</summary>
        public string VsLastYearText { get; set; } = string.Empty;
        public bool HasVsLastYear => VsLastYearText.Length > 0;

        /// <summary>Notes en petit gris : jours couverts, mois raccourci, mises en garde.</summary>
        public string NoteText { get; set; } = string.Empty;
        public bool HasNote => NoteText.Length > 0;
    }

    /// <summary>Entrées de « Nouveau plan » : la plage de périodes et la méthode des ventes (null = laissée au serveur).</summary>
    public class PrevPlanInputs
    {
        public int FromId { get; set; }
        public int ToId { get; set; }
        public string? SalesMethod { get; set; }
    }

    public static class PrevPeriodRules
    {
        public const int MaxPlanMonths = 12;
        public const int DefaultMaxPeriods = 4;

        /// <summary>Méthodes des ventes proposées (le web en a une de plus, « Mon objectif », saisie mois par mois : web seulement).</summary>
        public static readonly IReadOnlyList<string?> SalesMethods = new string?[] { null, "lastYear", "average", "pace" };

        public static string MethodLabel(string? method) => method switch
        {
            "lastYear" => "Même période l'an dernier",
            "average" => "Moyenne des dernières périodes",
            "pace" => "Rythme des 30 derniers jours",
            "custom" => "Mon objectif",
            null or "" => "Au choix du calcul",
            _ => "Autre méthode",
        };

        private static DateTime? Date(string? iso) =>
            DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

        /// <summary>Périodes datées, dans l'ordre des dates ; une période sans dates ne peut pas s'enchaîner et est écartée.</summary>
        public static List<PrevPlannablePeriod> Usable(PrevPlannable? plannable) =>
            (plannable?.periods ?? new())
                .Where(period => period != null && period.id > 0 && Date(period.from) != null && Date(period.to) != null)
                .OrderBy(period => Date(period.from))
                .ToList();

        public static int MaxPeriods(PrevPlannable? plannable) => plannable is { maxPeriods: > 0 } ? plannable.maxPeriods : DefaultMaxPeriods;

        /// <summary>Mois du calendrier touchés par [from, to] (même calcul que le serveur).</summary>
        public static int CalendarMonths(DateTime from, DateTime to) =>
            to < from ? 0 : (to.Year - from.Year) * 12 + to.Month - from.Month + 1;

        /// <summary>Début du plan pour une première période : le plus tard d'aujourd'hui et de son début.</summary>
        public static DateTime? PlanStart(PrevPlannablePeriod? first, string? today)
        {
            var start = Date(first?.from);
            return Date(today) is { } day && start is { } begin && day > begin ? day : start;
        }

        /// <summary>
        /// Fins possibles quand le plan commence à fromId : consécutives (sans trou), au plus maxPeriods, au plus 12 mois du calendrier
        /// depuis le début du plan. Vide si fromId n'est pas dans la liste.
        /// </summary>
        public static List<PrevPlannablePeriod> ToChoices(PrevPlannable? plannable, int fromId)
        {
            var list = Usable(plannable);
            var index = list.FindIndex(period => period.id == fromId);
            if (index < 0)
                return new();

            var start = PlanStart(list[index], plannable?.today)!.Value;
            var result = new List<PrevPlannablePeriod> { list[index] };
            for (var next = index + 1; next < list.Count && result.Count < MaxPeriods(plannable); next++)
            {
                if (Date(list[next].from) != Date(list[next - 1].to)!.Value.AddDays(1))
                    break;
                if (CalendarMonths(start, Date(list[next].to)!.Value) > MaxPlanMonths)
                    break;
                result.Add(list[next]);
            }
            return result;
        }

        /// <summary>Plage par défaut : la période demandée seule, sinon la période en cours, sinon la première ; null sans période.</summary>
        public static (int FromId, int ToId)? DefaultRange(PrevPlannable? plannable, int preferredId = 0)
        {
            var list = Usable(plannable);
            var pick = list.FirstOrDefault(period => preferredId > 0 && period.id == preferredId)
                ?? list.FirstOrDefault(period => period.IsCurrent)
                ?? list.FirstOrDefault();
            return pick == null ? null : (pick.id, pick.id);
        }

        /// <summary>Périodes de la plage choisie ; vide si ce n'est pas un choix proposé.</summary>
        public static List<PrevPlannablePeriod> Range(PrevPlannable? plannable, int fromId, int toId)
        {
            var choices = ToChoices(plannable, fromId);
            var last = choices.FindIndex(period => period.id == toId);
            return last < 0 ? new() : choices.Take(last + 1).ToList();
        }

        /// <summary>« Du 13/12/2026 au 31/05/2027 · 6 mois du calendrier » (lecture seule, le serveur fait foi).</summary>
        public static string RangeText(PrevPlannable? plannable, int fromId, int toId)
        {
            var range = Range(plannable, fromId, toId);
            if (range.Count == 0)
                return string.Empty;
            var start = PlanStart(range[0], plannable?.today)!.Value;
            var end = Date(range[^1].to)!.Value;
            var months = CalendarMonths(start, end);
            return $"Du {FigureTexts.Day(start)} au {FigureTexts.Day(end)} · {months} mois du calendrier";
        }

        /// <summary>Aperçu avant le calcul : les périodes de la plage qui ont déjà un plan suivi (le calcul rend replaces, qui fait foi).</summary>
        public static string PlannedInRangeText(PrevPlannable? plannable, int fromId, int toId)
        {
            var planned = Range(plannable, fromId, toId).Where(period => period.plan is { planId: > 0 }).ToList();
            return planned.Count == 0
                ? string.Empty
                : "Déjà planifiée : " + string.Join(", ", planned.Select(period =>
                    $"{period.Label} ({(period.plan!.scope == "free" ? "ancien plan en mois" : $"plan v{period.plan.version}")})"));
        }

        /// <summary>Entrée « periods » du contrat : {"fromId": N, "toId": N}.</summary>
        public static Dictionary<string, object> PeriodsValue(int fromId, int toId) => new()
        {
            ["fromId"] = fromId,
            ["toId"] = toId,
        };

        /// <summary>« A », « A et B », « A, B et C ».</summary>
        public static string Names(IEnumerable<PrevPeriodRef>? periods)
        {
            var names = (periods ?? Enumerable.Empty<PrevPeriodRef>()).Where(period => period != null).Select(period => period.Label).ToList();
            return names.Count switch
            {
                0 => string.Empty,
                1 => names[0],
                _ => $"{string.Join(", ", names.Take(names.Count - 1))} et {names[^1]}",
            };
        }

        /// <summary>
        /// Avertissement avant « Valider ce plan », construit depuis replaces[] : « reprend Printemps 2027 de la v3 ; la v3 reste suivie
        /// pour Hiver 2026-2027 et Été 2027 », « remplace la v3 en entier », ou « remplace l'ancien plan » (plan libre). Vide si rien.
        /// </summary>
        public static string ReplacesText(IEnumerable<PrevReplace>? replaces)
        {
            var sentences = new List<string>();
            foreach (var replace in (replaces ?? Enumerable.Empty<PrevReplace>()).Where(item => item is { planId: > 0 }))
            {
                var version = replace.version > 0 ? $"la v{replace.version}" : "le plan suivi";
                var takes = Names(replace.takes);
                var keeps = Names(replace.keeps);
                if (replace.scope == "free")
                    sentences.Add($"Ce plan remplace l'ancien plan{(replace.version > 0 ? $" (v{replace.version})" : string.Empty)}.");
                else if (keeps.Length == 0)
                    sentences.Add(takes.Length == 0
                        ? $"Ce plan remplace {version} en entier."
                        : $"Ce plan reprend {takes} de {version} ; {version} ne sera plus suivie.");
                else
                    sentences.Add(takes.Length == 0
                        ? $"Ce plan touche {version} ; {version} reste suivie pour {keeps}."
                        : $"Ce plan reprend {takes} de {version} ; {version} reste suivie pour {keeps}.");
            }
            return string.Join("\n", sentences);
        }

        /// <summary>
        /// Code d'un refus lié aux périodes : un champ 422 (fields.periods, fields.months, fields.periodId, ou à la racine du corps),
        /// sinon le code de l'erreur (404, 409).
        /// </summary>
        public static (string? Field, string? Code) RefusalCode(JObject? body, string? code)
        {
            foreach (var field in new[] { "periods", "months", "periodId" })
            {
                var value = body?["fields"]?[field] ?? body?[field];
                if (value is JValue { Type: JTokenType.String } text && !string.IsNullOrWhiteSpace(text.Value<string>()))
                    return (field, text.Value<string>()!.Trim());
            }
            return (null, code);
        }

        /// <summary>Refus des périodes en clair ; null quand le code n'en est pas un (circuit habituel).</summary>
        public static string? CodeText(string? field, string? code) => (field, code) switch
        {
            ("months", "NOT_WITH_PERIODS") => "La demande mélangeait des mois et des périodes : rechoisissez les périodes, puis recommencez.",
            ("periodId", "INVALID_ID") => "Cette période n'est pas valide.",
            (_, "REQUIRED") => "Choisissez au moins une période.",
            (_, "INVALID_ID") => "Une des périodes choisies n'est pas valide : rechoisissez-les.",
            (_, "NOT_CONSECUTIVE") => "Les périodes doivent se suivre, sans trou.",
            (_, "TOO_MANY") => "Trop de périodes : un plan en couvre au plus 4 (2 en semestres).",
            (_, "TOO_LONG") => "La plage dépasse 12 mois : choisissez une période de fin plus proche.",
            (_, "PERIOD_NOT_FOUND") => "Cette période n'existe plus : rechoisissez les périodes.",
            (_, "PERIOD_CLOSED") => "Une des périodes est clôturée : elle ne se planifie plus.",
            (_, "PERIOD_ENDED") => "Cette période est terminée : choisissez une période en cours ou à venir.",
            _ => null,
        };

        public static string? RefusalText(JObject? body, string? code)
        {
            var (field, value) = RefusalCode(body, code);
            return CodeText(field, value);
        }

        /// <summary>« 13/12/2026 au 31/12/2026 » ou rien si une date manque.</summary>
        private static string Dates(PrevPeriodRef period) =>
            period.from == null || period.to == null ? string.Empty : PrevRules.Range(period.from, period.to);

        /// <summary>Libellé d'un poste prévu, accordé : « Achats de stock prévus », « Publicité prévue ».</summary>
        public static string PlannedLabel(string? category) => category switch
        {
            "purchases" => "Achats de stock prévus",
            "trip" => "Voyage d'achat prévu",
            "advertising" => "Publicité prévue",
            "other" => "Autres dépenses prévues",
            _ => $"{PrevRules.CategoryLabel(category)} (prévu)",
        };

        /// <summary>Une ligne par poste prévu (« Achats de stock prévus : 2 623,19 $ ») ; « Aucune dépense prévue » sinon.</summary>
        public static string BudgetLines(PrevPlanBudget budget)
        {
            var lines = PrevRules.Categories
                .Where(category => budget.planned.TryGetValue(category, out var value) && value > 0)
                .Select(category => $"{PlannedLabel(category)} : {SiteCurrency.FormatCents(budget.planned[category], null, budget.Currency)}")
                .ToList();
            return lines.Count > 0 ? string.Join("\n", lines) : "Aucune dépense prévue";
        }

        /// <summary>Pastille d'une période : « Suivie par ce plan », « Prévue par le plan n° 4 », ou plus suivie.</summary>
        public static string PeriodStatusText(PrevPlanPeriod period) =>
            period.followed
                ? "Suivie par ce plan"
                : period.replacedBy is { planId: > 0 } by
                    ? by.version > 0 ? $"Prévue par le {FigureTexts.PlanNumber(by.version)}" : "Prévue par un plan plus récent"
                    : "N'est plus suivie par ce plan";

        /// <summary>Périodes d'un plan servi, avec leur état et leurs budgets ; un plan libre (sans périodes) garde ses budgets par dates.</summary>
        public static List<PrevPlanPeriodRow> PeriodRows(PrevCurrentPlan plan, string? currency)
        {
            var budgets = (plan.budgets ?? new()).Where(budget => budget != null).ToList();
            foreach (var budget in budgets)
                budget.Currency = currency;

            var periods = (plan.periods ?? new()).Where(period => period is { id: > 0 }).ToList();
            if (periods.Count == 0)
            {
                return budgets.Select(budget => new PrevPlanPeriodRow
                {
                    Title = FigureTexts.GeneratedPeriodName(budget.periodKey) ?? budget.periodKey ?? budget.DatesText,
                    DatesText = budget.DatesText,
                    IsFollowed = true,
                    BudgetText = BudgetLines(budget),
                    CurrentText = budget.IsCurrent ? FigureTexts.CurrentPeriodBudget : string.Empty,
                }).ToList();
            }

            return periods.Select(period =>
            {
                var budget = budgets.FirstOrDefault(item => item.periodId == period.id);
                var notes = (period.caveats ?? new()).Where(code => !string.IsNullOrWhiteSpace(code)).Distinct().Select(PrevRules.CaveatText).ToList();
                var shown = period.followed && budget != null;
                return new PrevPlanPeriodRow
                {
                    Title = period.Label,
                    DatesText = Dates(period),
                    IsFollowed = period.followed,
                    StatusText = PeriodStatusText(period),
                    BudgetText = shown ? BudgetLines(budget!) : string.Empty,
                    CurrentText = shown && budget!.IsCurrent ? FigureTexts.CurrentPeriodBudget : string.Empty,
                    NoteText = string.Join("\n", notes),
                };
            }).ToList();
        }

        public static string MonthStateText(string? state) => state switch
        {
            "past" => "Terminé",
            "current" => "En cours",
            "future" => "À venir",
            _ => string.Empty,
        };

        /// <summary>Bleu « en cours » (même bleu que les informations de la caisse).</summary>
        public static readonly Color CurrentBlue = Color.FromArgb("#1D4ED8");

        /// <summary>Pastille neutre d'un mois à venir : texte secondaire, bord clair (UiTextSecondary, UiBorder).</summary>
        public static readonly Color NeutralText = Color.FromArgb("#475569");
        public static readonly Color NeutralStroke = Color.FromArgb("#E2E8F0");

        public static Color MonthStateColor(string? state) => state switch
        {
            "current" => CurrentBlue,
            "future" => NeutralText,
            _ => PrevRules.ColorOf(null),
        };

        /// <summary>Écart écrit avec son signe : « +120,00 € », « −80,00 € », « 0,00 € ».</summary>
        public static string Signed(long cents, string? currency)
        {
            var text = SiteCurrency.FormatCents(Math.Abs(cents), null, currency);
            return cents > 0 ? $"+{text}" : cents < 0 ? $"−{text}" : text;
        }

        /// <summary>
        /// Un chiffre d'un mois commencé : le réel en gros ; dessous, le prévu À CE JOUR (servi, sinon réel − écart : l'écart servi compare
        /// déjà au prévu à ce jour) avec le prévu du mois entre parenthèses ; puis l'écart en mots, coloré selon le poste. Sans écart servi
        /// ni prévu à ce jour, seul le prévu du mois est écrit, et aucune phrase d'écart : jamais un écart à côté d'un prévu d'une autre base.
        /// </summary>
        public static PrevMonthFigureRow? Figure(string label, long? planned, long? actual, long? delta, long? toDate, bool moreIsGood, string? currency)
        {
            if (planned == null && actual == null)
                return null;
            string Money(long cents) => SiteCurrency.FormatCents(cents, null, currency);

            var row = new PrevMonthFigureRow { Label = label, ActualText = actual is { } a ? Money(a) : "—" };
            var sofar = toDate ?? (actual is { } real && delta is { } gap ? real - gap : (long?)null);
            row.PlannedText = sofar is { } s
                ? planned is { } month ? FigureTexts.PlannedToDate(Money(s), Money(month)) : FigureTexts.PlannedToDateOnly(Money(s))
                : planned is { } whole ? FigureTexts.PlannedForMonth(Money(whole)) : string.Empty;

            if (actual != null && delta is { } d)
            {
                row.GapText = d > 0 ? FigureTexts.MoreThanPlanned(Money(d)) : d < 0 ? FigureTexts.LessThanPlanned(Money(-d)) : FigureTexts.AsPlanned;
                row.IsGood = d == 0 || (d > 0) == moreIsGood;
            }
            return row;
        }

        /// <summary>« Prévu : ventes 251,00 $ · marge 98,55 $ · achats 152,45 $ » ; vide sans prévu.</summary>
        public static string PlannedOnlyText(PrevMonthFigures? planned, string? currency)
        {
            var parts = new List<string>();
            void Add(string word, long? cents)
            {
                if (cents is { } value)
                    parts.Add($"{word} {SiteCurrency.FormatCents(value, null, currency)}");
            }
            Add("ventes", planned?.sales);
            Add("marge", planned?.grossMargin);
            Add("achats", planned?.purchases);
            return parts.Count == 0 ? string.Empty : $"Prévu : {string.Join(" · ", parts)}";
        }

        /// <summary>Mois des plans suivis, triés par date ; un mois illisible (sans dates) est écarté.</summary>
        public static List<PrevPlanMonthRow> MonthRows(PrevPlanMonths? months, PrevCurrentPlan? plan, string? currency)
        {
            var list = (months?.months ?? new())
                .Where(month => month != null && Date(month.from) != null && Date(month.to) != null)
                .OrderBy(month => Date(month.from)).ThenBy(month => month.index)
                .ToList();
            var severalPlans = (months?.plans?.Count ?? 0) > 1;
            var names = (plan?.periods ?? new()).Where(period => period != null)
                .GroupBy(period => period.id).ToDictionary(group => group.Key, group => group.First().Label);

            return list.Select(month =>
            {
                var start = Date(month.from)!.Value;
                var title = CultureInfo.GetCultureInfo("fr-FR").TextInfo.ToTitleCase(start.ToString("MMMM yyyy", CultureInfo.GetCultureInfo("fr-FR")));

                var under = new List<string>();
                if (names.TryGetValue(month.periodId, out var name))
                    under.Add(name);
                else if (!string.IsNullOrWhiteSpace(month.periodName))
                    under.Add(month.periodName.Trim());
                else if (FigureTexts.GeneratedPeriodName(month.period) is { } generated)
                    under.Add(generated);
                // Le plan du mois, seulement quand plusieurs plans se partagent les mois (comme l'ancienne note « Plan vN »).
                if (severalPlans && month.version > 0)
                    under.Add(FigureTexts.PlanNumber(month.version));

                var hasActual = month.actual != null;
                var figures = new List<PrevMonthFigureRow>();
                if (hasActual)
                {
                    var planned = month.planned ?? new PrevMonthFigures();
                    var actual = month.actual!;
                    var delta = month.delta ?? new PrevMonthFigures();
                    var toDate = month.plannedToDate ?? new PrevMonthFigures();
                    figures = new[]
                    {
                        Figure("Ventes", planned.sales, actual.sales, delta.sales, toDate.sales, moreIsGood: true, currency),
                        Figure("Marge", planned.grossMargin, actual.grossMargin, delta.grossMargin, toDate.grossMargin, moreIsGood: true, currency),
                        Figure("Achats", planned.purchases, actual.purchases, delta.purchases, toDate.purchases, moreIsGood: false, currency),
                    }.Where(row => row != null).Select(row => row!).ToList();
                }

                var notes = new List<string>();
                if (month.partial && month.days is { } days && month.fullDays is { } full)
                    notes.Add(FigureTexts.PlanCoversDays(days, full));
                if (month.clipped)
                    notes.Add(FigureTexts.MonthClipped);
                notes.AddRange((month.caveats ?? new()).Where(code => !string.IsNullOrWhiteSpace(code)).Distinct().Select(PrevRules.CaveatText));

                return new PrevPlanMonthRow
                {
                    Title = title,
                    SubTitle = string.Join(" · ", under),
                    State = month.state,
                    HasActual = hasActual,
                    Figures = figures,
                    PlannedText = hasActual ? string.Empty : PlannedOnlyText(month.planned, currency),
                    VsLastYearText = hasActual ? month.vsLastYear?.ShownText ?? string.Empty : string.Empty,
                    NoteText = string.Join("\n", notes),
                };
            }).ToList();
        }

        /// <summary>Dernier jour couvert par un plan suivi : la fin du plan montré, ou celle du dernier mois planifié si plus tard.</summary>
        public static string? LastPlannedDay(PrevCurrentPlan? plan, PrevPlanMonths? months)
        {
            var days = new[] { plan?.to }
                .Concat((months?.months ?? new()).Where(month => month != null).Select(month => month.to))
                .Select(Date)
                .Where(day => day != null)
                .Select(day => day!.Value)
                .ToList();
            return days.Count == 0 ? null : days.Max().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        /// <summary>« Plan n° 2, validé le 13/12/2026 » ; la date de validation est omise si absente, le numéro s'il manque.</summary>
        public static string PlanTitle(PrevCurrentPlan plan)
        {
            var text = plan.version > 0 ? $"Plan n°{FigureTexts.Nbsp}{plan.version}" : "Plan en cours";
            var validated = plan.validatedAt is { Length: >= 10 } at && Date(at[..10]) is { } day ? day : (DateTime?)null;
            return validated is { } date ? $"{text}, validé le {FigureTexts.Day(date)}" : text;
        }

        /// <summary>
        /// « Du 13/12/2026 au 31/05/2027 · c'est le plan que l'appli suit en ce moment », ou « … · remplacé par un plan plus récent »
        /// quand il n'est plus suivi.
        /// </summary>
        public static string PlanSubtitle(PrevCurrentPlan plan)
        {
            var state = plan.followed == false ? "remplacé par un plan plus récent" : "c'est le plan que l'appli suit en ce moment";
            return plan.from == null || plan.to == null ? char.ToUpper(state[0], CultureInfo.InvariantCulture) + state[1..] : $"Du {PrevRules.Range(plan.from, plan.to)} · {state}";
        }

        /// <summary>Ancien plan en mois : une phrase ; vide pour un plan par périodes.</summary>
        public static string PlanScopeText(PrevCurrentPlan plan) =>
            plan.scope == "free" ? "Ancien plan en mois, fait avant le choix par périodes." : string.Empty;

        /// <summary>
        /// Lignes d'impact de « Puis-je dépenser ? », dans l'ordre servi, libellé du serveur ; un genre inconnu est écarté, une valeur
        /// absente n'est pas écrite.
        /// </summary>
        public static List<PrevSpendImpactRow> ImpactRows(IEnumerable<PrevSpendImpact>? impacts, string? currency)
        {
            string Money(long cents) => SiteCurrency.FormatCents(cents, null, currency);
            var rows = new List<PrevSpendImpactRow>();
            foreach (var impact in (impacts ?? Enumerable.Empty<PrevSpendImpact>()).Where(item => item != null))
            {
                var lines = new List<string>();
                void Add(string label, long? cents)
                {
                    if (cents is { } value)
                        lines.Add($"{label} : {Money(value)}");
                }

                string fallback;
                switch (impact.kind)
                {
                    case "category":
                    case "global":
                        fallback = impact.kind == "global" ? Utilities.FigureTexts.PeriodBudget : PrevRules.CategoryLabel(impact.category);
                        Add("Budget", impact.budget);
                        Add("Déjà fait", impact.done);
                        Add("À venir saisi", impact.upcomingEntered);
                        Add("À venir du plan", impact.upcomingPlan);
                        Add("Cette dépense", impact.spend);
                        if (impact.remaining is { } remaining)
                            lines.Add(remaining < 0 || impact.over ? $"Dépassement : {Money(Math.Abs(remaining))}" : $"Reste : {Money(remaining)}");
                        break;

                    case "result":
                        fallback = "Résultat du plan";
                        if (impact.before is { } before && impact.after is { } after)
                            lines.Add($"Avant {Money(before)} → après {Money(after)}");
                        Add("Point mort", impact.breakEven ?? 0);
                        lines.Add(impact.below ? "Sous le point mort" : "Au-dessus du point mort");
                        break;

                    case "treasury":
                        fallback = "Trésorerie la plus basse";
                        if (impact.before is { } low && impact.after is { } lowAfter)
                            lines.Add($"Plus bas avant {Money(low)} → après {Money(lowAfter)}");
                        if (Date(impact.date) is { } day)
                            lines.Add($"Le {FigureTexts.Day(day)}");
                        Add("Seuil d'alerte", impact.threshold);
                        if (impact.below)
                            lines.Add("Sous le seuil d'alerte");
                        break;

                    default:
                        continue;
                }

                rows.Add(new PrevSpendImpactRow
                {
                    Title = string.IsNullOrWhiteSpace(impact.label) ? fallback : impact.label.Trim(),
                    Lines = lines,
                    Highlight = impact.highlight,
                });
            }
            return rows;
        }
    }
}
