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
    public const string SetGeneralBudget = "Régler un budget général";
    public const string EditBudget = "Modifier le budget";

    /// <summary>Repli d'une pastille hors du plan, quand le serveur ne sert ni libellé ni montant.</summary>
    public const string OffPlan = "Hors plan";

    public const string MarginRate = "Taux de marge";
    public const string MarkupRate = "Taux de marque";
    public const string Coefficient = "Coefficient moyen";

    // Le (i) à côté d'un chiffre de métier : une phrase simple.
    public const string MarginRateHelp = "Ce que vous gagnez sur un article, comparé à ce qu'il vous a coûté.";
    public const string MarkupRateHelp = "La part du prix de vente qui vous reste une fois l'article payé.";
    public const string CoefficientHelp = "Le nombre par lequel on multiplie le coût d'achat pour obtenir le prix de vente.";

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

    /// <summary>« Prévu à ce jour 101,65 $ (740,00 $ pour le mois) ».</summary>
    public static string PlannedToDate(string toDate, string month) => $"Prévu à ce jour {toDate} ({month} pour le mois)";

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
