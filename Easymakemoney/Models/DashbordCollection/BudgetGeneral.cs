using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models.DashbordCollection
{
    public class BudgetGeneral
    {
        public double generalBudget { get; set; }
         public double usedBudget { get; set; }
         public double remainingBudget { get; set; }

        /// <summary>Lot LISIBILITÉ C (serveur lisibilite-c) : faux quand aucun budget général n'est réglé ; absent avec un serveur d'avant.</summary>
        public bool? budgetSet { get; set; }

        private double? _budget;

        /// <summary>Lot LISIBILITÉ C : le budget général réglé, en cents ; null quand aucun n'est réglé. Absent avec un serveur d'avant.</summary>
        public double? budget
        {
            get => _budget;
            set
            {
                _budget = value;
                HasBudgetField = true;
            }
        }

        /// <summary>Vrai quand la réponse contient la clé « budget » (même à null).</summary>
        [JsonIgnore]
        public bool HasBudgetField { get; private set; }

        /// <summary>
        /// Aucun budget général réglé, dit par le serveur (budget null ou budgetSet faux) : le bloc se cache, il contredirait le budget
        /// du plan. Sans ces champs (serveur d'avant), faux : affichage d'avant.
        /// </summary>
        [JsonIgnore]
        public bool IsUnset => Source == BudgetSources.None || budgetSet == false || (HasBudgetField && budget == null);

        [JsonIgnore]
        public bool IsShown => !IsUnset;

        // --- Suite du lot LISIBILITÉ C : d'où vient le budget de la période (champs facultatifs, serveur pas encore en ligne) ---

        /// <summary>« manual » (réglé à la main, il prime), « plan » (un plan suivi couvre la période) ou « none » ; absent avec un serveur d'avant.</summary>
        public string? source { get; set; }

        /// <summary>Montant au-delà du budget, en cents, quand le dépensé le dépasse.</summary>
        public double? overAmount { get; set; }

        private JToken? _byCategory;
        private IReadOnlyList<BudgetPostLine>? _posts;

        /// <summary>
        /// Avec « plan » seulement : un poste par clé (purchases, trip, shipping, advertising, other). Gardé brut et lu avec
        /// tolérance : une forme inattendue n'empêche jamais d'afficher le tableau de bord.
        /// </summary>
        public JToken? byCategory
        {
            get => _byCategory;
            set
            {
                _byCategory = value;
                _posts = null;
            }
        }

        /// <summary>La source servie quand elle est connue ; null sinon (serveur d'avant : affichage d'avant).</summary>
        [JsonIgnore]
        public string? Source => source is BudgetSources.Manual or BudgetSources.Plan or BudgetSources.None ? source : null;

        [JsonIgnore]
        public bool HasSource => Source != null;

        [JsonIgnore]
        public bool IsFromPlan => Source == BudgetSources.Plan;

        [JsonIgnore]
        public bool IsManual => Source == BudgetSources.Manual;

        /// <summary>Le bloc de chiffres selon la source : budget du plan ou budget réglé par vous.</summary>
        [JsonIgnore]
        public bool HasSourceFigures => IsFromPlan || IsManual;

        [JsonIgnore]
        public string SourceTitle => IsFromPlan ? FigureTexts.PeriodBudgetFromPlan
            : IsManual ? FigureTexts.PeriodBudgetByYou
            : FigureTexts.PeriodBudget;

        /// <summary>Le budget en cents : « budget » servi, sinon generalBudget.</summary>
        [JsonIgnore]
        public double BudgetCents => budget ?? generalBudget;

        /// <summary>Le reste, déduit du budget de la source (le reste d'avant suivait seulement le budget réglé à la main).</summary>
        [JsonIgnore]
        public double RemainingCents => HasSourceFigures ? BudgetCents - usedBudget : remainingBudget;

        /// <summary>Le montant au-delà : celui servi, sinon un reste négatif ; null quand rien n'est dépassé.</summary>
        [JsonIgnore]
        public double? OverCents => overAmount is { } over
            ? (over > 0 ? over : null)
            : RemainingCents < 0 ? -RemainingCents : null;

        [JsonIgnore]
        public bool IsOver => OverCents != null;

        /// <summary>« 2 623,19 $ · dépensé 3 000,00 $ · au-delà du plan de 376,81 $ », ou « · reste X » quand rien n'est dépassé.</summary>
        [JsonIgnore]
        public string SummaryText
        {
            get
            {
                var parts = new List<string> { Money(BudgetCents), FigureTexts.BudgetSpent(Money(usedBudget)) };
                if (OverCents is { } over)
                    parts.Add(IsFromPlan ? FigureTexts.BudgetOverPlan(Money(over)) : FigureTexts.BudgetOver(Money(over)));
                else
                    parts.Add(FigureTexts.BudgetRemaining(Money(RemainingCents)));
                return string.Join(" · ", parts);
            }
        }

        /// <summary>Les postes du plan, dans l'ordre du web ; vide hors « plan » ou sans byCategory lisible.</summary>
        [JsonIgnore]
        public IReadOnlyList<BudgetPostLine> Posts => _posts ??= IsFromPlan ? BudgetPostLine.Read(_byCategory) : Array.Empty<BudgetPostLine>();

        [JsonIgnore]
        public bool HasPosts => Posts.Count > 0;

        private static string Money(double cents) => SiteCurrency.FormatCents(cents, null, SiteCurrency.CurrentCurrency);
    }

    public static class BudgetSources
    {
        public const string Manual = "manual";
        public const string Plan = "plan";
        public const string None = "none";
    }

    /// <summary>Un poste du budget du plan (achats, voyage, port, publicité, autres frais) ; montants en cents.</summary>
    public class BudgetPostLine
    {
        /// <summary>Ordre des postes, le même que la gestion web.</summary>
        public static readonly IReadOnlyList<string> Keys = new[] { "purchases", "trip", "shipping", "advertising", "other" };

        public const string OverColorHex = "#B45309";

        public string Key { get; init; } = string.Empty;
        public long Planned { get; init; }
        public long? Spent { get; init; }
        public long? Remaining { get; init; }
        public long? OverAmount { get; init; }

        /// <summary>Faux pour la publicité : montrée, mais pas comptée dans le budget.</summary>
        public bool InBudget { get; init; } = true;

        public string Title => Label(Key);

        public bool NoPlanned => Planned == 0;
        public bool IsOffBudget => !InBudget;
        public string OffBudgetText => FigureTexts.OffBudget;

        /// <summary>Le montant au-delà : celui servi, sinon un reste négatif ; jamais pour un poste sans budget prévu.</summary>
        public long? Over => NoPlanned ? null
            : OverAmount is { } over ? (over > 0 ? over : null)
            : Remaining is < 0 ? -Remaining : null;

        public bool IsOver => Over != null;

        /// <summary>« prévu X · dépensé Y », ou « pas de budget prévu · dépensé Y ».</summary>
        public string DetailText
        {
            get
            {
                var parts = new List<string> { NoPlanned ? FigureTexts.NoPlannedBudget : FigureTexts.BudgetPlanned(Money(Planned)) };
                if (Spent is { } spent)
                    parts.Add(FigureTexts.BudgetSpent(Money(spent)));
                return string.Join(" · ", parts);
            }
        }

        /// <summary>« reste X » ou « au-delà du plan de X » ; vide pour un poste sans budget prévu.</summary>
        public string StatusText => NoPlanned ? string.Empty
            : Over is { } over ? FigureTexts.BudgetOverPlan(Money(over))
            : Remaining is { } remaining ? FigureTexts.BudgetRemaining(Money(remaining))
            : string.Empty;

        public bool HasStatus => StatusText.Length > 0;

        /// <summary>Orange au-delà du plan, sinon la couleur du texte courant.</summary>
        public Color StatusColor => Color.FromArgb(IsOver ? OverColorHex : "#475569");

        /// <summary>La ligne entière, comme sur la gestion web.</summary>
        public string LineText => HasStatus ? $"{DetailText} · {StatusText}" : DetailText;

        public static string Label(string key) => key switch
        {
            "purchases" => "Achats de stock",
            "shipping" => FigureTexts.SupplierShipping,
            "trip" => "Voyages d'achat",
            "other" => "Autres frais",
            "advertising" => "Publicité",
            _ => key,
        };

        /// <summary>Lecture tolérante de byCategory : un poste illisible ou de clé inconnue est ignoré.</summary>
        public static IReadOnlyList<BudgetPostLine> Read(JToken? token)
        {
            if (token is not JObject categories)
                return Array.Empty<BudgetPostLine>();

            var lines = new List<BudgetPostLine>();
            foreach (var key in Keys)
            {
                if (categories[key] is not JObject post)
                    continue;
                lines.Add(new BudgetPostLine
                {
                    Key = key,
                    Planned = Cents(post["planned"]) ?? 0,
                    Spent = Cents(post["spent"]),
                    Remaining = Cents(post["remaining"]),
                    OverAmount = Cents(post["overAmount"]),
                    InBudget = post["inBudget"] is not { Type: JTokenType.Boolean } inBudget || inBudget.Value<bool>(),
                });
            }

            return lines;
        }

        private static long? Cents(JToken? token) => token?.Type is JTokenType.Integer or JTokenType.Float
            ? (long)Math.Round(token.Value<double>(), MidpointRounding.AwayFromZero)
            : null;

        private static string Money(long cents) => SiteCurrency.FormatCents(cents, null, SiteCurrency.CurrentCurrency);
    }
}
