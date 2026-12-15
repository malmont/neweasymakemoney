using System.Globalization;
using Easymakemoney.Utilities;

namespace Easymakemoney.Models
{
    /// <summary>
    /// Budget du plan des Prévisions pour une dépense (GET gestion/prev/budget?date=AAAA-MM-JJ&amp;type=…[&amp;orderId=N]) :
    /// prévu, déjà pris et reste du poste pour la période de la date. Sans plan (NO_PERIOD, NO_PLAN, NO_LINE), plan vaut null
    /// et rien n'est affiché.
    /// </summary>
    public class PrevBudgetLookup
    {
        public PrevBudgetLine? plan { get; set; }
        public string? reason { get; set; }
    }

    /// <summary>Postes du plan demandés à la route du budget.</summary>
    public static class PrevBudgetTypes
    {
        public const string Purchases = "purchases";
        public const string Other = "other";
        public const string Trip = "trip";
        public const string Shipping = "shipping";
        public const string Advertising = "advertising";

        /// <summary>Nom du poste en clair, en minuscules (« Budget achats prévu pour… »).</summary>
        public static string PostLabel(string? type) => type switch
        {
            Purchases => "des achats de stock",
            Other => "des autres frais",
            Trip => "des voyages d’achat",
            Shipping => "du port payé aux fournisseurs",
            Advertising => "de publicité",
            _ => string.Empty,
        };

        /// <summary>Date d'une commande (« 2027-01-15T00:00:00Z », « 2027-01-15 ») lue telle qu'elle est écrite, sans fuseau ; null si illisible.</summary>
        public static DateTime? ParseDate(string? date)
        {
            if (string.IsNullOrWhiteSpace(date) || date.Trim().Length < 10)
                return null;
            return DateTime.TryParseExact(date.Trim()[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                ? parsed
                : null;
        }

        public static string ToApi(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Ligne du plan pour un poste et une période. Montants en cents dans la devise du site (<see cref="currency"/>) ;
    /// remaining peut être négatif ; status : ok, warning (80 % ou plus) ou over.
    /// </summary>
    public class PrevBudgetLine
    {
        public const string WarningColor = "#B45309";

        public int periodId { get; set; }
        public string? periodKey { get; set; }
        public string? periodLabel { get; set; }
        public string? from { get; set; }
        public string? to { get; set; }
        public int planVersion { get; set; }
        public string? type { get; set; }
        public string? currency { get; set; }
        public long planned { get; set; }
        public long taken { get; set; }
        public long remaining { get; set; }
        public long over { get; set; }
        public string? status { get; set; }

        /// <summary>La commande demandée (orderId) : seulement quand orderId est passé.</summary>
        public PrevBudgetSelf? self { get; set; }

        public bool HasOver => over > 0;

        /// <summary>Orange quand le poste approche du prévu (warning) ou le dépasse (over).</summary>
        public bool IsWarning => status is "warning" or "over" || HasOver;

        public string Text
        {
            get
            {
                var period = string.IsNullOrWhiteSpace(periodLabel) ? periodKey : periodLabel;
                var text = $"Budget {PrevBudgetTypes.PostLabel(type)} prévu pour {period} : {Money(planned)} · déjà pris : {Money(taken)} · reste : {Money(remaining)}";
                return HasOver ? $"{text} · au-delà du plan de {Money(over)}" : text;
            }
        }

        /// <summary>
        /// Montant de « Utiliser le reste », en cents de la devise du budget saisi. Avec la commande (self) : son disponible
        /// dans sa devise. À la création : le reste, divisé par le taux saisi si la devise est étrangère.
        /// Jamais négatif ; null quand une devise étrangère n'a pas encore de taux.
        /// </summary>
        public long? UseRemainingCents(bool foreign, double? exchangeRate)
        {
            if (self != null)
            {
                if (self.availableInOrderCurrency is { } inOrder)
                    return Math.Max(0, inOrder);
                return self.IsForeign(currency) && IsValidRate(self.exchangeRate)
                    ? Math.Max(0, Divide(self.available, self.exchangeRate!.Value))
                    : Math.Max(0, self.available);
            }

            var rest = Math.Max(0, remaining);
            if (!foreign)
                return rest;
            return IsValidRate(exchangeRate) ? Divide(rest, exchangeRate!.Value) : null;
        }

        /// <summary>
        /// Dépassement d'un budget saisi (cents de sa devise) par rapport au disponible (self.available, ou le reste à la création),
        /// en cents de la devise du site ; null quand rien ne dépasse ou qu'une devise étrangère n'a pas de taux.
        /// </summary>
        public long? EnteredOverCents(long? enteredCents, bool foreign, double? exchangeRate)
        {
            if (enteredCents is not > 0)
                return null;

            long entered;
            if (!foreign)
                entered = enteredCents.Value;
            else if (IsValidRate(exchangeRate))
                entered = Multiply(enteredCents.Value, exchangeRate!.Value);
            else
                return null;

            var over = entered - (self?.available ?? remaining);
            return over > 0 ? over : null;
        }

        /// <summary>Avertissement sous le budget saisi ; vide sans dépassement. L'enregistrement n'est jamais bloqué.</summary>
        public string EnteredOverText(long? enteredCents, bool foreign, double? exchangeRate) =>
            EnteredOverCents(enteredCents, foreign, exchangeRate) is { } over
                ? $"Ce montant va au-delà du plan de {Money(over)}."
                : string.Empty;

        /// <summary>Taux utilisable : positif et fini (un taux absurde ne fait pas planter le calcul).</summary>
        private static bool IsValidRate(double? rate) => rate is > 0 and < 1_000_000;

        private string Money(long cents) => SiteCurrency.FormatCents(cents, null, currency);

        private static long Divide(long cents, double rate) =>
            (long)Math.Round(cents / (decimal)rate, MidpointRounding.AwayFromZero);

        private static long Multiply(long cents, double rate) =>
            (long)Math.Round(cents * (decimal)rate, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// La commande demandée : ce qu'elle prend déjà et ce qui lui reste (devise du site), et ce reste dans la devise
    /// de la commande (availableInOrderCurrency, en cents de cette devise).
    /// </summary>
    public class PrevBudgetSelf
    {
        public int orderId { get; set; }
        public long taken { get; set; }
        public long available { get; set; }
        public string? orderCurrency { get; set; }
        public double? exchangeRate { get; set; }
        public long? availableInOrderCurrency { get; set; }

        public bool IsForeign(string? siteCurrency) =>
            !string.IsNullOrWhiteSpace(orderCurrency) && !string.IsNullOrWhiteSpace(siteCurrency)
            && !string.Equals(orderCurrency.Trim(), siteCurrency.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
