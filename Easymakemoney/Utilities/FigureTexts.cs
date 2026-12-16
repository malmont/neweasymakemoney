using System.Globalization;
using System.Text.RegularExpressions;

namespace Easymakemoney.Utilities;

/// <summary>
/// Lot LISIBILITÉ C : textes des chiffres lus par quelqu'un qui n'est pas du métier (tableau de bord de la période, fiche d'une
/// commande, suivi du plan, mois du plan). Mêmes mots que la gestion web (gestion.json, branche lisib-c-w), mot pour mot.
/// </summary>
public static class FigureTexts
{
    public const string Details = "Détails";
    public const string Result = "Résultat";
    public const string ResultAfterFixed = "Résultat après frais fixes";
    public const string ResultBeforeFixed = "Résultat avant frais fixes";
    public const string PeriodPurchases = "Achats de stock de la période";
    public const string OrderPurchases = "Achats de stock de cette commande";
    public const string OtherPosts = "Autres postes (non prévus)";
    public const string SetGeneralBudget = "Régler le budget de la période";
    public const string EditBudget = "Modifier le budget";

    // Suite du lot LISIBILITÉ C : d'où vient le budget de la période, mot pour mot avec la gestion web (gestion.json, branche budget-plan-w).
    public const string PeriodBudgetFromPlan = "Budget de la période (selon votre plan)";
    public const string PeriodBudgetByYou = "Budget de la période (réglé par vous)";
    public const string ReplacePlanBudget = "Remplacer le budget du plan";
    public const string ReplacePlanBudgetHint = "Le budget que vous réglez remplace celui du plan pour cette période.";
    public const string BackToPlanBudget = "Revenir au budget du plan";
    public const string BackToPlanBudgetConfirm = "Le budget que vous avez réglé sera retiré : la période suivra le budget de votre plan, s'il y en a un.";
    public const string NoPlannedBudget = "pas de budget prévu";
    public const string OffBudget = "hors budget";

    /// <summary>« dépensé 3 000,00 $ ».</summary>
    public static string BudgetSpent(string amount) => $"dépensé {amount}";

    /// <summary>« reste 120,00 $ ».</summary>
    public static string BudgetRemaining(string amount) => $"reste {amount}";

    /// <summary>« prévu 2 623,19 $ ».</summary>
    public static string BudgetPlanned(string amount) => $"prévu {amount}";

    /// <summary>« au-delà du plan de 376,81 $ » (budget du plan et ses postes).</summary>
    public static string BudgetOverPlan(string amount) => $"au-delà du plan de {amount}";

    /// <summary>« au-delà du budget de 376,81 $ » (budget réglé par vous).</summary>
    public static string BudgetOver(string amount) => $"au-delà du budget de {amount}";

    /// <summary>Repli d'une pastille hors du plan, quand le serveur ne sert ni libellé ni montant.</summary>
    public const string OffPlan = "Hors plan";

    public const string MarginRate = "Taux de marge";
    public const string MarkupRate = "Taux de marque";
    public const string Coefficient = "Coefficient moyen";

    // Le (i) à côté d'un chiffre de métier : une phrase simple.
    public const string MarginRateHelp = "Ce que vous gagnez sur un article, comparé à ce qu'il vous a coûté.";
    public const string MarkupRateHelp = "La part du prix de vente qui vous reste une fois l'article payé.";
    public const string CoefficientHelp = "Le nombre par lequel on multiplie le coût d'achat pour obtenir le prix de vente.";

    // Lot LISIBILITÉ-D : un seul mot pour une même chose, mot pour mot avec la gestion web (gestion.json, branche lisib-d-w).
    public const string PeriodBudget = "Budget de la période";
    public const string OrderBudget = "Budget de la commande";
    public const string ProductPrices = "Prix et coefficient";
    public const string Sales = "Ventes (hors taxes)";
    public const string Received = "Encaissé (taxes comprises)";
    public const string Margin = "Marge";
    public const string SupplierShipping = "Port payé aux fournisseurs";
    public const string CustomerShipping = "Port facturé aux clients";
    public const string SupplierOrders = "Achats (commandes fournisseurs)";
    public const string NewSupplierOrder = "Nouvelle commande fournisseur";
    public const string CustomerOrders = "Commandes clients";
    public const string VariableCosts = "Frais variables (hors loyer, salaires et autres frais fixes)";
    public const string StockCostTitle = "Stock au prix d'achat (argent immobilisé)";
    public const string BreakEven = "Ventes nécessaires pour ne pas perdre d'argent";
    public const string Levers = "Ce qui peut améliorer le résultat";
    public const string Dismiss = "Masquer";
    public const string NetGainLabel = "Gain net";
    public const string NetGainHint = "marge en plus − coût";
    public const string Tolerance = "Petit écart accepté entre votre banque et l'appli";

    /// <summary>« Si tout est vendu : 5 400,00 $ de ventes » (statistiques, sous le stock au prix d'achat).</summary>
    public static string IfAllSold(string amount) => $"Si tout est vendu : {amount} de ventes";

    /// <summary>« Sur 100,00 $ vendus, il vous reste 44,40 $ » : le taux de marque dit en argent.</summary>
    public static string KeptPer100(string hundred, string amount) => $"Sur {hundred} vendus, il vous reste {amount}";

    /// <summary>« Gain net : +120,00 $ » (publicité, quand le serveur sert netGain).</summary>
    public static string NetGain(string amount) => $"Gain net : {amount}";

    /// <summary>« Solde le plus bas prévu (14 prochains jours) ».</summary>
    public static string LowestBalance(int days) => $"Solde le plus bas prévu ({days} prochains jours)";

    /// <summary>« 1 crédit IA », « 2 crédits IA ».</summary>
    public static string AiCredits(int count) => count is 0 or 1 ? $"{count} crédit IA" : $"{count} crédits IA";

    /// <summary>Espace insécable (U+00A0) posée devant « % ».</summary>
    public const char Nbsp = '\u00A0';

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-CA");

    /// <summary>
    /// Pourcentage au format français, le seul de l'application : « 44,4 % » (virgule décimale, espace insécable avant %),
    /// jamais « 44.4% ». <paramref name="format"/> règle les décimales (« 0.# » par défaut, « 0 » pour un entier).
    /// </summary>
    public static string Percent(double value, string format = "0.#") => value.ToString(format, French) + Nbsp + "%";

    /// <summary>« +12 % », « −8 % », « 0 % » : variation signée (signe moins typographique).</summary>
    public static string SignedPercent(double value, string format = "0.#") =>
        value > 0 ? "+" + Percent(value, format) : value < 0 ? "−" + Percent(Math.Abs(value), format) : Percent(0, format);

    /// <summary>« Au-delà du plan de 376,81 $ ».</summary>
    public static string OverPlan(string amount) => $"Au-delà du plan de {amount}";

    /// <summary>« Si tout ce stock est vendu : 5 400,00 $ de ventes, dont 2 400,00 $ de marge ».</summary>
    public static string StockIfSold(string sales, string margin) => $"Si tout ce stock est vendu : {sales} de ventes, dont {margin} de marge";

    /// <summary>« 114 articles commandés » ; 0 et 1 au singulier, comme le web.</summary>
    public static string ItemsOrdered(int count) =>
        count is 0 or 1
            ?$"{count} article commandé"
            : $"{count.ToString("N0", CultureInfo.CurrentCulture)} articles commandés";

    /// <summary>« Jour 3 du plan sur 78 ».</summary>
    public static string PlanDay(int n, int total) => $"Jour {n} du plan sur {total}";

    /// <summary>« période de 89 jours ».</summary>
    public static string PeriodDays(int days) => $"période de {days} jours";

    /// <summary>
    /// Une date « 13/12/2026 », la seule écriture d'un jour dans l'application. Jamais « {date:dd/MM/yyyy} » : « / » y est le
    /// séparateur de la langue du téléphone, et un téléphone en fr-CA écrirait « 13-12-2026 ».
    /// </summary>
    public static string Day(DateTime date) => date.ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture);

    /// <summary>« 14:05 », quelle que soit la langue du téléphone.</summary>
    public static string Time(DateTime date) => date.ToString("HH':'mm", CultureInfo.InvariantCulture);

    /// <summary>« Prévu à ce jour : 109,05 $ (740,00 $ pour le mois) ».</summary>
    public static string PlannedToDate(string toDate, string month) => $"Prévu à ce jour : {toDate} ({month} pour le mois)";

    /// <summary>« Prévu à ce jour : 109,05 $ », quand le prévu du mois manque.</summary>
    public static string PlannedToDateOnly(string toDate) => $"Prévu à ce jour : {toDate}";

    /// <summary>« Prévu pour le mois : 740,00 $ », quand on ne sait pas ce qui était prévu à ce jour.</summary>
    public static string PlannedForMonth(string month) => $"Prévu pour le mois : {month}";

    /// <summary>« 3 860,95 $ de plus que prévu ».</summary>
    public static string MoreThanPlanned(string amount) => $"{amount} de plus que prévu";

    /// <summary>« 80,00 $ de moins que prévu ».</summary>
    public static string LessThanPlanned(string amount) => $"{amount} de moins que prévu";

    public const string AsPlanned = "Comme prévu";

    /// <summary>« plan n° 2 » (espace insécable : le numéro ne passe jamais seul à la ligne).</summary>
    public static string PlanNumber(int version) => $"plan n°{Nbsp}{version}";

    /// <summary>« Le plan couvre 19 jours sur 31 ce mois-ci ».</summary>
    public static string PlanCoversDays(int days, int fullDays) => $"Le plan couvre {days} jours sur {fullDays} ce mois-ci";

    public const string MonthClipped = "Mois raccourci aux dates de la période";

    /// <summary>Phrase sous une période en cours de « Mon plan ».</summary>
    public const string CurrentPeriodBudget = "Période en cours : ce qui est déjà dépensé, plus ce que le plan prévoit jusqu'à la fin.";

    /// <summary>
    /// Nom généré par le serveur pour une clé de période (« 2027-Q1 » → « Hiver 2026-2027 », « 2026-Q3 » → « Été 2026 »,
    /// « 2026-M01 » → « Janvier 2026 », « 2026-S1 » → « Semestre 1 2026 ») ; null pour une clé inconnue. Même règle que le web
    /// (periodNames.js) : le code de la période n'est jamais montré quand son nom se déduit.
    /// </summary>
    public static string? GeneratedPeriodName(string? periodKey)
    {
        var match = periodKey == null ? null : Regex.Match(periodKey.Trim(), @"^(\d{4})-(Q[1-4]|M(0[1-9]|1[0-2])|S[12])$");
        if (match is not { Success: true })
            return null;

        var year = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var part = match.Groups[2].Value;
        return part switch
        {
            "Q1" => $"Hiver {year - 1}-{year}",
            "Q2" => $"Printemps {year}",
            "Q3" => $"Été {year}",
            "Q4" => $"Automne {year}",
            _ when part[0] == 'M' => $"{Months[int.Parse(part[1..], CultureInfo.InvariantCulture) - 1]} {year}",
            _ => $"Semestre {part[1]} {year}",
        };
    }

    private static readonly string[] Months =
        { "Janvier", "Février", "Mars", "Avril", "Mai", "Juin", "Juillet", "Août", "Septembre", "Octobre", "Novembre", "Décembre" };

    /// <summary>Nombre de jours d'une période, bornes comprises (AAAA-MM-JJ) ; null si une borne manque, est illisible ou inversée.</summary>
    public static int? DaysBetween(string? from, string? to)
    {
        if (!DateTime.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)
            || !DateTime.TryParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end)
            || end < start)
            return null;
        return (int)(end - start).TotalDays + 1;
    }
}
