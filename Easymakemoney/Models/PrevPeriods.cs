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

    /// <summary>Une période d'un plan servi, prête à l'écran « Mon plan ».</summary>
    public class PrevPlanPeriodRow
    {
        public string Title { get; set; } = string.Empty;
        public string DatesText { get; set; } = string.Empty;
        public string StatusText { get; set; } = string.Empty;
        public bool IsFollowed { get; set; }
        public Color StatusColor => PrevRules.ColorOf(IsFollowed ? "green" : null);
        public string BudgetText { get; set; } = string.Empty;
        public string NoteText { get; set; } = string.Empty;
        public bool HasNote => NoteText.Length > 0;
    }

    /// <summary>Un mois du plan, prêt à l'écran : prévu, réel, écart écrits avec leur signe.</summary>
    public class PrevPlanMonthRow
    {
        public string Title { get; set; } = string.Empty;
        public string StateText { get; set; } = string.Empty;
        public List<string> Lines { get; set; } = new();
        public string Text => string.Join("\n", Lines);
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
            return $"Du {start:dd/MM/yyyy} au {end:dd/MM/yyyy} · {months} mois du calendrier";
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
                    StatusText = budget.IsCurrent ? "En cours : réel déjà engagé + plan" : string.Empty,
                    IsFollowed = true,
                    BudgetText = budget.LinesText,
                }).ToList();
            }

            return periods.Select(period =>
            {
                var budget = budgets.FirstOrDefault(item => item.periodId == period.id);
                var notes = (period.caveats ?? new()).Where(code => !string.IsNullOrWhiteSpace(code)).Distinct().Select(PrevRules.CaveatText).ToList();
                if (budget?.IsCurrent == true)
                    notes.Insert(0, "En cours : réel déjà engagé + plan.");
                return new PrevPlanPeriodRow
                {
                    Title = period.Label,
                    DatesText = Dates(period),
                    IsFollowed = period.followed,
                    StatusText = period.followed
                        ? "Suivie par ce plan"
                        : period.replacedBy is { planId: > 0 } by
                            ? $"Reprise par {(by.version > 0 ? $"la v{by.version}" : "un plan plus récent")}"
                            : "N'est plus suivie par ce plan",
                    BudgetText = period.followed && budget != null ? budget.LinesText : string.Empty,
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

        /// <summary>Écart écrit avec son signe : « +120,00 € », « −80,00 € », « 0,00 € ».</summary>
        public static string Signed(long cents, string? currency)
        {
            var text = SiteCurrency.FormatCents(Math.Abs(cents), null, currency);
            return cents > 0 ? $"+{text}" : cents < 0 ? $"−{text}" : text;
        }

        /// <summary>
        /// « Ventes : prévu X · réel Y · écart Z ». Lot LISIBILITÉ C : l'écart compare au prévu À CE JOUR ; quand le serveur le sert
        /// (toDate), il est écrit en premier, le prévu du mois entre parenthèses (« Prévu à ce jour X (Y pour le mois) »).
        /// </summary>
        private static string? FigureLine(string label, long? planned, long? actual, long? delta, bool hasActual, string? currency, long? toDate = null)
        {
            if (planned == null && actual == null)
                return null;
            var parts = new List<string>();
            if (hasActual && toDate is { } t && planned is { } month)
                parts.Add(FigureTexts.PlannedToDate(SiteCurrency.FormatCents(t, null, currency), SiteCurrency.FormatCents(month, null, currency)));
            else if (planned is { } p)
                parts.Add($"prévu {SiteCurrency.FormatCents(p, null, currency)}");
            if (hasActual && actual is { } a)
                parts.Add($"réel {SiteCurrency.FormatCents(a, null, currency)}");
            if (hasActual && delta is { } d)
                parts.Add($"écart {Signed(d, currency)}");
            return $"{label} : {string.Join(" · ", parts)}";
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
                if (names.TryGetValue(month.periodId, out var name))
                    title += $" · {name}";
                else if (!string.IsNullOrWhiteSpace(month.periodName))
                    title += $" · {month.periodName.Trim()}";
                else if (FigureTexts.GeneratedPeriodName(month.period) is { } generated)
                    title += $" · {generated}";

                var hasActual = month.actual != null;
                var planned = month.planned ?? new PrevMonthFigures();
                var actual = month.actual ?? new PrevMonthFigures();
                var delta = month.delta ?? new PrevMonthFigures();
                var toDate = month.plannedToDate ?? new PrevMonthFigures();
                var lines = new[]
                {
                    FigureLine("Ventes", planned.sales, actual.sales, delta.sales, hasActual, currency, toDate.sales),
                    FigureLine("Marge", planned.grossMargin, actual.grossMargin, delta.grossMargin, hasActual, currency, toDate.grossMargin),
                    FigureLine("Achats", planned.purchases, actual.purchases, delta.purchases, hasActual, currency, toDate.purchases),
                }.Where(line => line != null).Select(line => line!).ToList();
                if (month.vsLastYear?.ShownText is { } vs)
                    lines.Add(vs);

                var notes = new List<string>();
                if (severalPlans && month.version > 0)
                    notes.Add($"Plan v{month.version}");
                if (month.partial && month.days is { } days && month.fullDays is { } full)
                    notes.Add($"Mois coupé : {days} jours sur {full}");
                if (month.clipped)
                    notes.Add("Mois rogné aux limites de la période (ancien plan en mois)");
                notes.AddRange((month.caveats ?? new()).Where(code => !string.IsNullOrWhiteSpace(code)).Distinct().Select(PrevRules.CaveatText));

                return new PrevPlanMonthRow
                {
                    Title = title,
                    StateText = MonthStateText(month.state),
                    Lines = lines,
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

        /// <summary>« Plan en cours du 13/12/2026 au 31/08/2027, validé le 03/12/2026 » ; la date de validation est omise si absente.</summary>
        public static string PlanSentence(PrevCurrentPlan plan)
        {
            var text = $"Plan en cours du {PrevRules.Range(plan.from, plan.to)}";
            var validated = plan.validatedAt is { Length: >= 10 } at && Date(at[..10]) is { } day ? day : (DateTime?)null;
            return validated is { } date ? $"{text}, validé le {date:dd/MM/yyyy}" : text;
        }

        /// <summary>État du plan servi : version, suivi ou non, et sa portée.</summary>
        public static string PlanStateText(PrevCurrentPlan plan)
        {
            var parts = new List<string>();
            if (plan.version > 0)
                parts.Add($"Version {plan.version}");
            parts.Add(plan.followed == false ? "n'est plus suivi" : "suivi");
            if (plan.scope == "free")
                parts.Add("ancien plan en mois, fait avant le choix par périodes");
            var text = string.Join(" · ", parts);
            return char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];
        }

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
                            lines.Add($"Le {day:dd/MM/yyyy}");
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
