using System.Globalization;
using Easymakemoney.Utilities;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>Résultat d'une période, calculé par le backend. Montants en centimes, taux en %.</summary>
    public sealed class PeriodResult
    {
        public bool frozen { get; set; }
        public PeriodSales sales { get; set; } = new();
        public PeriodOtherRevenue otherRevenue { get; set; } = new();
        public PeriodCogs cogs { get; set; } = new();
        public PeriodExpenses expenses { get; set; } = new();
        public PeriodTotals result { get; set; } = new();
        public PeriodInvestment investment { get; set; } = new();

        /// <summary>Lot FF1 : part de frais fixes de la période, au prorata ; absent pour une période fermée avant le lot.</summary>
        public PeriodFixedCosts? fixedCosts { get; set; }

        public bool HasFixedCosts => fixedCosts is { total: > 0 } && result.netAfterFixed.HasValue;
        public string FixedCostsText => Minus(fixedCosts?.total ?? 0);

        // --- Lot TABLEAU-PERIODE (serveur RESULTAT-OUVERT) : période en cours, frais fixes comptés jusqu'à aujourd'hui ---

        /// <summary>Frais fixes comptés jusqu'à aujourd'hui (toDate vrai) ; absent ou illisible = l'affichage d'avant.</summary>
        public bool IsFixedCostsToDate => fixedCosts?.IsToDate == true;

        /// <summary>« Frais fixes à ce jour (15,4 jours sur 90) », sinon « Frais fixes (part de la période) ».</summary>
        public string FixedCostsTitle
        {
            get
            {
                if (!IsFixedCostsToDate)
                    return FixedCostsPartTitle;
                var counted = fixedCosts!.DaysCounted is { } days
                    ? Math.Round(days, 1, MidpointRounding.AwayFromZero).ToString("0.#", CultureInfo.GetCultureInfo("fr-FR"))
                    : null;
                return counted != null && fixedCosts.days > 0
                    ? $"Frais fixes à ce jour ({counted} jours sur {fixedCosts.days})"
                    : "Frais fixes à ce jour";
            }
        }

        public const string FixedCostsPartTitle = "Frais fixes (part de la période)";

        /// <summary>« 2 701,15 $ sur la période », sous les frais fixes comptés à ce jour.</summary>
        public string FixedCostsPeriodTotalText => IsFixedCostsToDate && fixedCosts!.PeriodTotal is { } total
            ? $"{Money(total)} sur la période"
            : string.Empty;

        public bool HasFixedCostsPeriodTotal => HasFixedCosts && FixedCostsPeriodTotalText.Length > 0;
        public string NetAfterFixedText => Money(result.netAfterFixed ?? result.net);
        public bool IsLossAfterFixed => (result.netAfterFixed ?? result.net) < 0;

        public string NetAfterFixedRateText => result.netAfterFixedRate.HasValue
            ? $"{Utilities.FigureTexts.Percent(result.netAfterFixedRate.Value)} des ventes"
            : string.Empty;

        public bool HasNetAfterFixedRate => HasFixedCosts && result.netAfterFixedRate.HasValue;

        /// <summary>Période figée avant les frais fixes : l'instantané ne les contient pas.</summary>
        public bool FixedCostsNotComputed => frozen && fixedCosts == null;

        /// <summary>Remarque du backend : une note de frais de la période ressemble à un frais fixe (risque de le compter deux fois).</summary>
        public string FixedCostsOverlapText => fixedCosts?.caveats.FirstOrDefault(c => c.code == "FIXED_COSTS_MAY_OVERLAP_NOTES") is { } caveat
            ? (caveat.notes is { Count: > 0 } notes
                ? $"Ces notes de frais ressemblent à des frais fixes : {string.Join(", ", notes)}. S'ils sont déjà dans Frais fixes, ils comptent deux fois."
                : caveat.text ?? string.Empty)
            : string.Empty;

        public bool HasFixedCostsOverlap => HasFixedCosts && FixedCostsOverlapText.Length > 0;

        /// <summary>
        /// Lot FIS-1 : charges financières des prêts (intérêts, assurance, frais) au prorata des jours. Le capital remboursé n'en fait
        /// jamais partie. null pour une période figée avant le lot, avec chargesNote = CLOSED_BEFORE_LOANS.
        /// </summary>
        public PeriodCharges? charges { get; set; }

        public string? chargesNote { get; set; }

        public const string ClosedBeforeLoans = "CLOSED_BEFORE_LOANS";
        public const string ChargesNotComputedText = "Période close avant les prêts : charges non calculées.";

        public bool HasCharges => charges is { total: > 0 } && result.netAfterCharges.HasValue;

        // --- Lot TABLEAU-PERIODE (serveur RESULTAT-OUVERT) : locations et abonnements comptés dans le résultat ---

        /// <summary>
        /// Le serveur compte les locations, abonnements et ventes-projets dans netAfterCharges (otherRevenue.inNetAfterCharges vrai).
        /// Faux pour un résultat figé avant le lot, ou une forme illisible : l'affichage d'avant.
        /// </summary>
        public bool IncludesOtherRevenue => otherRevenue.InNetAfterCharges && result.netAfterCharges.HasValue;

        /// <summary>Locations et abonnements, ajoutés dans la cascade du résultat.</summary>
        public long RentalsAndSubscriptions => otherRevenue.RentalsAndSubscriptions;

        public bool HasRentalsStep => IncludesOtherRevenue && RentalsAndSubscriptions != 0;
        public string RentalsStepText => Plus(RentalsAndSubscriptions);

        public bool HasSaleProjectsStep => IncludesOtherRevenue && otherRevenue.SaleProjectsAmount != 0;
        public string SaleProjectsStepText => Plus(otherRevenue.SaleProjectsAmount);

        /// <summary>
        /// Aides d'exploitation de la période (serveur FIS-2 : charges.operatingAids.total), déjà comptées par le serveur dans
        /// netAfterCharges : la ligne « + Aides » fait tomber la cascade juste. Absentes ou illisibles = 0, aucune ligne.
        /// </summary>
        public long OperatingAidsAmount => charges?.OperatingAidsTotal ?? 0;

        public bool HasAidsStep => result.netAfterCharges.HasValue && OperatingAidsAmount != 0;
        public string AidsStepText => Plus(OperatingAidsAmount);
        public const string AidsStepTitle = "Aides";

        /// <summary>Mention « sans coût d'amortissement » (code OTHER_REVENUE_NO_COST) sous les locations.</summary>
        public bool HasOtherRevenueNoCost => HasRentalsStep && otherRevenue.HasCaveat("OTHER_REVENUE_NO_COST");

        public const string OtherRevenueNoCostText = "sans coût d'amortissement";
        public const string RentalsStepTitle = "Locations et abonnements";
        public const string SaleProjectsStepTitle = "Ventes-projets";
        public const string TotalResultTitle = "Résultat total";

        /// <summary>Dernière ligne de la cascade : avec les charges des prêts, ou avec les locations et abonnements.</summary>
        public bool HasFinalResult => HasCharges || IncludesOtherRevenue || HasAidsStep;

        public string FinalResultTitle => IncludesOtherRevenue ? TotalResultTitle : "Résultat après charges";
        public string FinalResultTerm => IncludesOtherRevenue ? "resultat-total" : "resultat-apres-charges";

        /// <summary>Ancienne ligne « Autres revenus » en bas : seulement quand ils ne sont pas déjà dans le résultat.</summary>
        public bool HasOtherRevenueAside => HasOtherRevenue && !IncludesOtherRevenue;
        public string ChargesText => Minus(charges?.financial.total ?? 0);

        public string ChargesDetailText
        {
            get
            {
                if (charges?.financial is not { } financial)
                    return string.Empty;
                var parts = new List<string> { $"intérêts {Money(financial.interest)}" };
                if (financial.insurance > 0)
                    parts.Add($"assurance {Money(financial.insurance)}");
                if (financial.fees > 0)
                    parts.Add($"frais {Money(financial.fees)}");
                return $"dont {string.Join(" · ", parts)}";
            }
        }

        public string NetAfterChargesText => Money(result.netAfterCharges ?? result.netAfterFixed ?? result.net);
        public bool IsLossAfterCharges => (result.netAfterCharges ?? result.netAfterFixed ?? result.net) < 0;

        public string NetAfterChargesRateText => result.netAfterChargesRate.HasValue
            ? $"{Utilities.FigureTexts.Percent(result.netAfterChargesRate.Value)} des ventes"
            : string.Empty;

        public bool HasNetAfterChargesRate => HasFinalResult && result.netAfterChargesRate.HasValue;

        /// <summary>Période figée avant le lot des prêts : les charges ne sont pas calculées.</summary>
        public bool ChargesNotComputed => chargesNote == ClosedBeforeLoans;

        // --- Lot LISIBILITÉ C : en titre, le résultat après frais fixes (le résultat seul sans frais fixes), comme le web ---

        public bool HeadlineIsAfterFixed => result.netAfterFixed.HasValue;

        /// <summary>Lot TABLEAU-PERIODE : avec les locations et abonnements comptés, le titre est le résultat total (netAfterCharges).</summary>
        public string HeadlineTitle => IncludesOtherRevenue ? TotalResultTitle : HeadlineIsAfterFixed ? FigureTexts.ResultAfterFixed : FigureTexts.Result;
        public string HeadlineTerm => IncludesOtherRevenue ? "resultat-total" : HeadlineIsAfterFixed ? "resultat-apres-frais-fixes" : "resultat";
        private long HeadlineAmount => IncludesOtherRevenue ? result.netAfterCharges!.Value : result.netAfterFixed ?? result.net;
        public string HeadlineText => Money(HeadlineAmount);
        public bool IsHeadlineLoss => HeadlineAmount < 0;
        public string HeadlineRateText => IncludesOtherRevenue ? NetAfterChargesRateText : HeadlineIsAfterFixed ? NetAfterFixedRateText : NetRateText;
        public bool HasHeadlineRate => HeadlineRateText.Length > 0;

        /// <summary>Étape « Résultat » de la liste : « avant frais fixes » quand les frais fixes suivent, pour ne pas le prendre pour le titre.</summary>
        public string NetStepTitle => HasFixedCosts ? FigureTexts.ResultBeforeFixed : FigureTexts.Result;

        public string NetText => Money(result.net);
        public string GrossText => Money(result.gross);
        public string RevenueText => Money(sales.revenue);
        public string UnknownRevenueText => Minus(sales.unknownCostRevenue);
        public string CogsText => Minus(cogs.amount);
        public string EstimatedCogsText => $"dont {Money(cogs.estimatedAmount)} estimés";
        public bool HasEstimatedCogs => cogs.estimatedItems > 0;
        public string ShippingText => Minus(expenses.shipping);
        public string NotesText => Minus(expenses.notes);
        public string OtherExpensesText => Minus(OtherExpensesAmount);

        /// <summary>Libellé reçu (« Publicité ») quand il n'y a qu'une catégorie d'autres frais ; sinon « Autres frais ».</summary>
        public string OtherExpensesTitle
        {
            get
            {
                var labels = expenses.other?
                    .Select(item => string.IsNullOrWhiteSpace(item.label) ? null : item.label.Trim())
                    .Distinct()
                    .ToList();
                return labels is { Count: 1 } && labels[0] != null ? labels[0]! : "Autres frais";
            }
        }

        /// <summary>Achats de marchandises seulement : les frais de port sont déjà comptés dans les frais du résultat.</summary>
        public string InvestmentText => Money(investment.purchases);
        public string OtherRevenueText => Money(otherRevenue.total);

        public bool IsLoss => result.net < 0;
        public bool HasUnknownCost => cogs.unknownCostItems > 0;
        public bool HasUnknownRevenue => sales.unknownCostRevenue > 0;
        public bool HasOtherExpenses => OtherExpensesAmount > 0;
        public bool HasOtherRevenue => otherRevenue.total > 0;
        public bool HasNetRate => result.netRate.HasValue;

        public string NetRateText => result.netRate.HasValue
            ? $"{Utilities.FigureTexts.Percent(result.netRate.Value)} des ventes"
            : string.Empty;

        public string UnknownCostTitle => cogs.unknownCostItems > 1
            ? $"{cogs.unknownCostItems} articles sans coût"
            : "1 article sans coût";

        public string UnknownCostDetail => $"{Money(sales.unknownCostRevenue)} de ventes hors marge. Associez-les à une commande pour les compter.";

        private long OtherExpensesAmount => expenses.other?.Sum(item => item.amount) ?? 0;

        private static string Money(long cents) => SiteCurrency.FormatCents(cents, CultureInfo.CurrentCulture);

        private static string Minus(long cents) => $"− {Money(cents)}";

        private static string Plus(long cents) => cents < 0 ? Minus(-cents) : $"+ {Money(cents)}";
    }

    public sealed class PeriodSales
    {
        public long revenue { get; set; }
        public long unknownCostRevenue { get; set; }
    }

    /// <summary>
    /// Autres revenus de la période. Lot TABLEAU-PERIODE (serveur RESULTAT-OUVERT) : détail lu en option et avec tolérance (JToken) ;
    /// une forme inattendue est ignorée sans emporter le résultat.
    /// </summary>
    public sealed class PeriodOtherRevenue
    {
        public long total { get; set; }
        public JToken? rentals { get; set; }
        public JToken? subscriptions { get; set; }
        public JToken? saleProjects { get; set; }
        public JToken? inNetAfterCharges { get; set; }
        public JToken? caveats { get; set; }

        public bool InNetAfterCharges => inNetAfterCharges is JValue { Type: JTokenType.Boolean } flag && flag.Value<bool>();

        public long RentalsAndSubscriptions => (PeriodJson.Cents(rentals) ?? 0) + (PeriodJson.Cents(subscriptions) ?? 0);

        public long SaleProjectsAmount => PeriodJson.Cents(saleProjects) ?? 0;

        public bool HasCaveat(string code) => caveats is JArray items && items.Any(item =>
            (item is JValue { Type: JTokenType.String } text && text.Value<string>() == code)
            || (item is JObject value && value["code"] is JValue { Type: JTokenType.String } inner && inner.Value<string>() == code));
    }

    /// <summary>Lecture tolérante des nombres du résultat : un entier (cents) ou un nombre ; toute autre forme = null.</summary>
    public static class PeriodJson
    {
        public static long? Cents(JToken? token) => token switch
        {
            JValue { Type: JTokenType.Integer } value => value.Value<long>(),
            JValue { Type: JTokenType.Float } value => (long)Math.Round(value.Value<double>(), MidpointRounding.AwayFromZero),
            _ => null,
        };

        public static double? Number(JToken? token) => token is JValue { Type: JTokenType.Integer or JTokenType.Float } value
            ? value.Value<double>()
            : null;
    }

    public sealed class PeriodCogs
    {
        public long amount { get; set; }
        public int unknownCostItems { get; set; }
        public int estimatedItems { get; set; }
        public long estimatedAmount { get; set; }
    }

    public sealed class PeriodExpenses
    {
        public long shipping { get; set; }
        public long notes { get; set; }
        public List<PeriodExpenseItem>? other { get; set; }
    }

    public sealed class PeriodExpenseItem
    {
        /// <summary>Catégorie, par exemple « advertising ».</summary>
        public string? kind { get; set; }

        /// <summary>Libellé à afficher, par exemple « Publicité ».</summary>
        public string? label { get; set; }

        public long amount { get; set; }
    }

    public sealed class PeriodTotals
    {
        public long gross { get; set; }
        public long net { get; set; }
        public double? netRate { get; set; }
        public long? netAfterFixed { get; set; }
        public double? netAfterFixedRate { get; set; }

        /// <summary>netAfterFixed − charges (FIS-1) ; null pour une période figée avant le lot.</summary>
        public long? netAfterCharges { get; set; }
        public double? netAfterChargesRate { get; set; }
    }

    /// <summary>charges { financial, total, caveats } (FIS-1).</summary>
    public sealed class PeriodCharges
    {
        public PeriodFinancialCharges financial { get; set; } = new();
        public long total { get; set; }

        /// <summary>Remarques du backend : des objets { code, text } ou de simples codes.</summary>
        public JToken? caveats { get; set; }

        /// <summary>Aides d'exploitation (serveur FIS-2) : { received, pending, repaid, total, aids, estimated } ; lues avec tolérance.</summary>
        public JToken? operatingAids { get; set; }

        public long? OperatingAidsTotal => operatingAids is JObject aids ? PeriodJson.Cents(aids["total"]) : null;

        public List<PeriodFixedCostCaveat> Caveats() => caveats is JArray items
            ? items.Select(item => item.Type == JTokenType.String
                    ? new PeriodFixedCostCaveat { code = item.Value<string>() }
                    : item.ToObject<PeriodFixedCostCaveat>() ?? new PeriodFixedCostCaveat())
                .ToList()
            : new List<PeriodFixedCostCaveat>();
    }

    /// <summary>financial { interest, insurance, fees, total, loans } : la part de la période, au prorata des jours.</summary>
    public sealed class PeriodFinancialCharges
    {
        public long interest { get; set; }
        public long insurance { get; set; }
        public long fees { get; set; }
        public long total { get; set; }

        /// <summary>Détail par prêt (une liste) ou leur nombre, selon le backend.</summary>
        public JToken? loans { get; set; }

        public int LoanCount => loans switch
        {
            JArray items => items.Count,
            { Type: JTokenType.Integer } count => count.Value<int>(),
            _ => 0,
        };
    }

    public sealed class PeriodFixedCosts
    {
        public long total { get; set; }
        public List<PeriodFixedCostCategory> byCategory { get; set; } = new();
        public int days { get; set; }
        public List<PeriodFixedCostCaveat> caveats { get; set; } = new();

        // Lot TABLEAU-PERIODE (serveur RESULTAT-OUVERT) : lus en option et avec tolérance.
        public JToken? periodTotal { get; set; }
        public JToken? daysCounted { get; set; }
        public JToken? toDate { get; set; }
        public JToken? asOf { get; set; }

        public bool IsToDate => toDate is JValue { Type: JTokenType.Boolean } flag && flag.Value<bool>();
        public long? PeriodTotal => PeriodJson.Cents(periodTotal);
        public double? DaysCounted => PeriodJson.Number(daysCounted);
    }

    public sealed class PeriodFixedCostCategory
    {
        public string? category { get; set; }
        public string? label { get; set; }
        public long amount { get; set; }
    }

    public sealed class PeriodFixedCostCaveat
    {
        public string? code { get; set; }
        public string? text { get; set; }
        public List<string>? notes { get; set; }
    }

    public sealed class PeriodInvestment
    {
        public long purchases { get; set; }
        public long shipping { get; set; }
        public long total { get; set; }
    }
}
