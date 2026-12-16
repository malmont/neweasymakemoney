using System.Globalization;
using Easymakemoney.Models;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Dashboard;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>
/// Lot TABLEAU-PERIODE (mobile), pendant du lot web : un seul mot pour les ventes (pastille), projection prudente (serveur
/// PROJ-PRUDENTE), frais fixes à ce jour et locations / abonnements dans le résultat (serveur RESULTAT-OUVERT), premier jour du
/// résultat à date. Champs lus en option et avec tolérance : absent, null ou cassé = l'affichage d'avant. Réponses simulées
/// d'après les contrats relayés le 16/12/2026.
/// </summary>
[Collection("SiteCurrency")]
public class TableauPeriodeTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public TableauPeriodeTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
        SiteCurrency.Reset();
        SiteCurrency.SetCurrency("EUR");
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    private static string Plain(string text) => text.Replace(' ', ' ').Replace(' ', ' ');

    // --- 1) Ventes : un seul mot ---

    private static JObject PlanWithSalesBadge(JToken? label)
    {
        var plan = PrevDashboardPlanTests.Plan(badges: null);
        var badge = new JObject { ["state"] = "on_track" };
        if (label != null)
            badge["label"] = label;
        plan["badges"] = new JObject { ["sales"] = badge };
        return plan;
    }

    [Fact]
    public void Sales_BadgeLabel_IsTheWordOfTheCard()
    {
        var followUp = new PlanFollowUpViewModel();
        followUp.Apply(PrevRules.ReadDashboardPlan(PlanWithSalesBadge("En avance")), "EUR");

        Assert.Equal("Ventes : En avance", followUp.SalesTitle);
        Assert.Equal(PrevRules.BadgeColor("on_track"), followUp.SalesColor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Sales_WithoutBadgeLabel_TranslatesTheStatusAsBefore(string? label)
    {
        var followUp = new PlanFollowUpViewModel();
        followUp.Apply(PrevRules.ReadDashboardPlan(PlanWithSalesBadge(label)), "EUR");

        Assert.Equal("Ventes très en retard sur le plan", followUp.SalesTitle);
        Assert.Equal(PrevRules.ColorOf("red"), followUp.SalesColor);
    }

    [Fact]
    public void Sales_BrokenBadgeLabel_TranslatesTheStatusAsBefore()
    {
        var followUp = new PlanFollowUpViewModel();
        followUp.Apply(PrevRules.ReadDashboardPlan(PlanWithSalesBadge(new JObject { ["fr"] = "En avance" })), "EUR");

        Assert.Equal("Ventes très en retard sur le plan", followUp.SalesTitle);
    }

    [Fact]
    public void Sales_NoBadges_TranslatesTheStatusAsBefore()
    {
        var followUp = new PlanFollowUpViewModel();
        followUp.Apply(PrevRules.ReadDashboardPlan(PrevDashboardPlanTests.Plan(badges: null)), "EUR");

        Assert.Equal("Ventes très en retard sur le plan", followUp.SalesTitle);
    }

    // --- 3) Projection prudente et premier jour compté ---

    private static JObject PlanWithProfitability(JToken? basis, JToken? since, params string[] caveats)
    {
        var plan = PrevDashboardPlanTests.Plan(badges: null, caveats.Length > 0 ? caveats : new[] { "ESTIMATES" });
        var profitability = (JObject)plan["profitability"]!;
        if (basis != null)
            profitability["projectionBasis"] = basis;
        if (since != null)
            profitability["since"] = since;
        return plan;
    }

    [Fact]
    public void Projection_FromPlan_ShowsThePrudentLineOnceAndNotAsACaveat()
    {
        var followUp = new PlanFollowUpViewModel();
        followUp.Apply(PrevRules.ReadDashboardPlan(PlanWithProfitability("plan", null, "ESTIMATES", "PROJECTION_FROM_PLAN")), "EUR");

        Assert.True(followUp.HasProjectionNote);
        Assert.Equal("Projection prudente : le réel à ce jour plus ce que le plan prévoit pour la suite.", followUp.ProjectionNoteText);
        Assert.Equal(["Ce sont des estimations."], followUp.Caveats);
    }

    [Fact]
    public void Projection_CaveatAlone_IsEnoughForThePrudentLine()
    {
        var followUp = new PlanFollowUpViewModel();
        followUp.Apply(PrevRules.ReadDashboardPlan(PlanWithProfitability(null, null, "PROJECTION_FROM_PLAN")), "EUR");

        Assert.True(followUp.HasProjectionNote);
        Assert.Empty(followUp.Caveats);
    }

    [Theory]
    [InlineData("pace")]
    [InlineData(null)]
    public void Projection_FromPace_OrAbsent_NoPrudentLine(string? basis)
    {
        var followUp = new PlanFollowUpViewModel();
        followUp.Apply(PrevRules.ReadDashboardPlan(PlanWithProfitability(basis, null)), "EUR");

        Assert.False(followUp.HasProjectionNote);
    }

    [Fact]
    public void Projection_BrokenBasis_IsIgnoredAndKeepsTheTracking()
    {
        var plan = PlanWithProfitability(new JArray("plan"), new JObject());

        var tracking = PrevRules.ReadDashboardPlan(plan);

        Assert.NotNull(tracking);
        Assert.Null(tracking!.profitability!.ProjectionBasis);
        Assert.Null(tracking.profitability.Since);
        var followUp = new PlanFollowUpViewModel();
        followUp.Apply(tracking, "EUR");
        Assert.False(followUp.HasProjectionNote);
        Assert.StartsWith("Résultat à ce jour ", followUp.ProfitabilityText);
    }

    [Fact]
    public void Since_GivesTheFirstDayOfThePlan()
    {
        var followUp = new PlanFollowUpViewModel();
        followUp.Apply(PrevRules.ReadDashboardPlan(PlanWithProfitability("pace", "2026-12-13")), "EUR");

        Assert.StartsWith("Résultat depuis le début du plan (13/12/2026) ", followUp.ProfitabilityText);
    }

    [Theory]
    [InlineData("13 déc.")]
    [InlineData("2026-13-45")]
    public void Since_Unreadable_KeepsResultToDate(string since)
    {
        var followUp = new PlanFollowUpViewModel();
        followUp.Apply(PrevRules.ReadDashboardPlan(PlanWithProfitability("pace", since)), "EUR");

        Assert.StartsWith("Résultat à ce jour ", followUp.ProfitabilityText);
    }

    [Fact]
    public void Absent_ClearsThePrudentLine()
    {
        var followUp = new PlanFollowUpViewModel();
        followUp.Apply(PrevRules.ReadDashboardPlan(PlanWithProfitability("plan", null)), "EUR");
        followUp.Apply(null, "EUR");

        Assert.False(followUp.HasProjectionNote);
    }

    [Fact]
    public void CaveatText_ProjectionFromPlan()
    {
        Assert.Equal("Projection prudente : le réel à ce jour plus ce que le plan prévoit pour la suite.", PrevRules.CaveatText("PROJECTION_FROM_PLAN"));
    }

    // --- 4) Frais fixes à ce jour ---

    private static PeriodResult Result(string fixedCosts, string otherRevenue = """{ "total": 0 }""", string netAfterCharges = "null") =>
        JsonConvert.DeserializeObject<PeriodResult>($$"""
        {
          "frozen": false,
          "sales": { "revenue": 692700, "unknownCostRevenue": 0 },
          "otherRevenue": {{otherRevenue}},
          "cogs": { "amount": 378157 },
          "expenses": { "shipping": 0, "notes": 0 },
          "result": { "gross": 314543, "net": 314543, "netRate": 45.4, "netAfterFixed": 44428, "netAfterFixedRate": 6.4, "netAfterCharges": {{netAfterCharges}}, "netAfterChargesRate": null },
          "investment": { "purchases": 0 },
          "fixedCosts": {{fixedCosts}}
        }
        """)!;

    [Fact]
    public void FixedCosts_ToDate_SaysHowManyDaysAndThePeriodTotal()
    {
        var result = Result("""
            { "total": 46289, "byCategory": [], "days": 90, "caveats": [{ "code": "FIXED_COSTS_TO_DATE", "text": "Frais fixes comptés jusqu'à aujourd'hui." }],
              "periodTotal": 270115, "daysCounted": 15.42, "toDate": true, "asOf": "2026-12-16" }
            """);

        Assert.True(result.IsFixedCostsToDate);
        Assert.Equal("Frais fixes à ce jour (15,4 jours sur 90)", result.FixedCostsTitle);
        Assert.Equal("− 462,89 €", Plain(result.FixedCostsText));
        Assert.True(result.HasFixedCostsPeriodTotal);
        Assert.Equal("2 701,15 € sur la période", Plain(result.FixedCostsPeriodTotalText));
    }

    [Fact]
    public void FixedCosts_WholeDays_WithoutDecimal()
    {
        var result = Result("""{ "total": 46289, "days": 90, "periodTotal": 270115, "daysCounted": 15, "toDate": true }""");

        Assert.Equal("Frais fixes à ce jour (15 jours sur 90)", result.FixedCostsTitle);
    }

    [Fact]
    public void FixedCosts_NotToDate_AsBefore()
    {
        var result = Result("""{ "total": 270115, "days": 90, "periodTotal": 270115, "daysCounted": 90, "toDate": false, "asOf": null }""");

        Assert.False(result.IsFixedCostsToDate);
        Assert.Equal("Frais fixes (part de la période)", result.FixedCostsTitle);
        Assert.False(result.HasFixedCostsPeriodTotal);
    }

    [Theory]
    [InlineData("""{ "total": 270115, "days": 90 }""")]
    [InlineData("""{ "total": 270115, "days": 90, "toDate": null, "periodTotal": null, "daysCounted": null }""")]
    [InlineData("""{ "total": 270115, "days": 90, "toDate": "yes", "periodTotal": "beaucoup", "daysCounted": [] }""")]
    public void FixedCosts_AbsentNullOrBroken_AsBefore(string fixedCosts)
    {
        var result = Result(fixedCosts);

        Assert.False(result.IsFixedCostsToDate);
        Assert.Equal("Frais fixes (part de la période)", result.FixedCostsTitle);
        Assert.False(result.HasFixedCostsPeriodTotal);
        Assert.Equal("Résultat après frais fixes", result.HeadlineTitle);
    }

    [Fact]
    public void FixedCosts_ToDate_WithBrokenFigures_KeepsAShortTitle()
    {
        var result = Result("""{ "total": 46289, "days": 90, "toDate": true, "periodTotal": "x", "daysCounted": {} }""");

        Assert.Equal("Frais fixes à ce jour", result.FixedCostsTitle);
        Assert.False(result.HasFixedCostsPeriodTotal);
    }

    // --- 4) Locations et abonnements dans le résultat ---

    private const string FixedToDate = """{ "total": 46289, "days": 90, "periodTotal": 270115, "daysCounted": 15.42, "toDate": true }""";

    private const string OtherRevenueIn = """
        { "rentals": 335500, "subscriptions": 3900, "saleProjects": 0, "saleProjectInvoices": 0, "total": 339400, "inNetAfterCharges": true,
          "caveats": [{ "code": "OTHER_REVENUE_NO_COST" }] }
        """;

    [Fact]
    public void OtherRevenue_InResult_HeadlineIsTheTotalResult()
    {
        var result = Result(FixedToDate, OtherRevenueIn, "607682");

        Assert.True(result.IncludesOtherRevenue);
        Assert.Equal("Résultat après charges", result.HeadlineTitle);
        Assert.Equal("resultat-apres-charges", result.HeadlineTerm);
        Assert.Equal("6 076,82 €", Plain(result.HeadlineText));
        Assert.False(result.IsHeadlineLoss);
        Assert.True(result.HasRentalsStep);
        Assert.Equal("+ 3 394,00 €", Plain(result.RentalsStepText));
        Assert.True(result.HasOtherRevenueNoCost);
        Assert.Equal("sans coût d'amortissement", PeriodResult.OtherRevenueNoCostText);
        Assert.False(result.HasSaleProjectsStep);
        Assert.True(result.HasFinalResult);
        Assert.Equal("Résultat après charges", result.FinalResultTitle);
        Assert.Equal("6 076,82 €", Plain(result.NetAfterChargesText));
        Assert.False(result.HasOtherRevenueAside);
        Assert.Null(Glossaire.Find("resultat-total"));
        Assert.Contains("locations", Glossaire.Find("resultat-apres-charges")!.Definition);
    }

    [Fact]
    public void OtherRevenue_InResult_CaveatAsAPlainCode()
    {
        var result = Result(FixedToDate, """{ "rentals": 335500, "subscriptions": 3900, "total": 339400, "inNetAfterCharges": true, "caveats": ["OTHER_REVENUE_NO_COST"] }""", "607682");

        Assert.True(result.HasOtherRevenueNoCost);
    }

    [Fact]
    public void OtherRevenue_InResult_NoCaveat_NoMention()
    {
        var result = Result(FixedToDate, """{ "rentals": 335500, "subscriptions": 3900, "total": 339400, "inNetAfterCharges": true }""", "607682");

        Assert.True(result.HasRentalsStep);
        Assert.False(result.HasOtherRevenueNoCost);
    }

    [Fact]
    public void OtherRevenue_SaleProjects_HaveTheirOwnStep()
    {
        var result = Result(FixedToDate, """{ "rentals": 0, "subscriptions": 0, "saleProjects": 50000, "total": 50000, "inNetAfterCharges": true }""", "94428");

        Assert.False(result.HasRentalsStep);
        Assert.True(result.HasSaleProjectsStep);
        Assert.Equal("+ 500,00 €", Plain(result.SaleProjectsStepText));
        Assert.Equal("Résultat après charges", result.HeadlineTitle);
    }

    [Theory]
    [InlineData("""{ "total": 339400 }""")]
    [InlineData("""{ "rentals": 335500, "subscriptions": 3900, "total": 339400, "inNetAfterCharges": null }""")]
    [InlineData("""{ "rentals": 335500, "subscriptions": 3900, "total": 339400, "inNetAfterCharges": false }""")]
    [InlineData("""{ "rentals": "x", "subscriptions": {}, "total": 339400, "inNetAfterCharges": "true", "caveats": "OTHER_REVENUE_NO_COST" }""")]
    public void OtherRevenue_NotInResult_AsBefore(string otherRevenue)
    {
        var result = Result(FixedToDate, otherRevenue, "44428");

        Assert.False(result.IncludesOtherRevenue);
        Assert.Equal("Résultat après frais fixes", result.HeadlineTitle);
        Assert.Equal("444,28 €", Plain(result.HeadlineText));
        Assert.False(result.HasRentalsStep);
        Assert.False(result.HasOtherRevenueNoCost);
        Assert.False(result.HasFinalResult);
        Assert.True(result.HasOtherRevenueAside);
    }

    [Fact]
    public void OtherRevenue_InResult_ButNoNetAfterCharges_AsBefore()
    {
        var result = Result(FixedToDate, OtherRevenueIn);

        Assert.False(result.IncludesOtherRevenue);
        Assert.Equal("Résultat après frais fixes", result.HeadlineTitle);
        Assert.True(result.HasOtherRevenueAside);
    }

    [Fact]
    public void OtherRevenue_InResult_WithLoanCharges_KeepsTheChargesRow()
    {
        var result = JsonConvert.DeserializeObject<PeriodResult>("""
        {
          "otherRevenue": { "rentals": 10000, "subscriptions": 0, "total": 10000, "inNetAfterCharges": true },
          "result": { "gross": 50000, "net": 50000, "netAfterFixed": 20000, "netAfterCharges": 25000, "netAfterChargesRate": 12.5 },
          "fixedCosts": { "total": 30000, "days": 30 },
          "charges": { "financial": { "interest": 5000, "total": 5000 }, "total": 5000 }
        }
        """)!;

        Assert.True(result.HasCharges);
        Assert.True(result.HasRentalsStep);
        Assert.Equal("Résultat après charges", result.FinalResultTitle);
        Assert.Equal("250,00 €", Plain(result.HeadlineText));
        Assert.True(result.HasNetAfterChargesRate);
        Assert.Equal(result.NetAfterChargesRateText, result.HeadlineRateText);
    }

    [Fact]
    public void OtherRevenue_InResult_Loss_IsRed()
    {
        var result = Result(FixedToDate, OtherRevenueIn, "-1200");

        Assert.True(result.IsHeadlineLoss);
    }

    [Fact]
    public void FrozenBeforeTheLot_WithoutNewKeys_AsBefore()
    {
        var result = JsonConvert.DeserializeObject<PeriodResult>("""
        { "frozen": true, "otherRevenue": { "rentals": 335500, "subscriptions": 3900, "total": 339400 },
          "result": { "gross": 314543, "net": 314543, "netAfterFixed": 44428, "netAfterCharges": 44428 },
          "fixedCosts": { "total": 270115, "days": 90 } }
        """)!;

        Assert.Equal("Résultat après frais fixes", result.HeadlineTitle);
        Assert.Equal("Frais fixes (part de la période)", result.FixedCostsTitle);
        Assert.False(result.HasFinalResult);
        Assert.True(result.HasOtherRevenueAside);
    }
}

/// <summary>Lot TABLEAU-PERIODE, suite : les aides d'exploitation (charges.operatingAids.total, FIS-2) dans la cascade du résultat.</summary>
[Collection("SiteCurrency")]
public class TableauPeriodeAidsTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public TableauPeriodeAidsTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
        SiteCurrency.Reset();
        SiteCurrency.SetCurrency("EUR");
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    private static string Plain(string text) => text.Replace(' ', ' ').Replace(' ', ' ');

    private static long Cents(string text) =>
        (text.StartsWith('−') ? -1 : 1) * long.Parse(new string(Plain(text).Where(char.IsDigit).ToArray()));

    [Fact]
    public void Aids_TheCascadeAddsUpExactlyToTheTotalResult()
    {
        var result = JsonConvert.DeserializeObject<PeriodResult>("""
        {
          "sales": { "revenue": 692700 },
          "otherRevenue": { "rentals": 335500, "subscriptions": 3900, "saleProjects": 50000, "total": 389400, "inNetAfterCharges": true },
          "cogs": { "amount": 378157 },
          "expenses": { "shipping": 0, "notes": 0 },
          "result": { "gross": 314543, "net": 314543, "netAfterFixed": 268254, "netAfterCharges": 697654 },
          "fixedCosts": { "total": 46289, "days": 90, "periodTotal": 270115, "daysCounted": 15.42, "toDate": true },
          "charges": { "financial": { "interest": 4000, "insurance": 0, "fees": 0, "total": 4000 }, "total": 4000, "net": -40000,
                       "operatingAids": { "received": 30000, "pending": 14000, "repaid": 0, "total": 44000, "aids": 1, "estimated": true } }
        }
        """)!;

        Assert.True(result.HasAidsStep);
        Assert.Equal("+ 440,00 €", Plain(result.AidsStepText));
        Assert.Equal("Aides", PeriodResult.AidsStepTitle);
        Assert.NotNull(Glossaire.Find("aide-exploitation"));

        // Les lignes affichées, de « Résultat avant frais fixes » à « Résultat après charges ».
        var steps = new[] { result.NetText, result.FixedCostsText, result.ChargesText, result.RentalsStepText, result.SaleProjectsStepText, result.AidsStepText };
        Assert.Equal(Cents(result.NetAfterChargesText), steps.Sum(Cents));
        Assert.Equal(Cents(result.HeadlineText), steps.Sum(Cents));
        Assert.Equal("6 976,54 €", Plain(result.HeadlineText));
    }

    [Fact]
    public void Aids_WithoutOtherRevenue_StillShowTheFinalResult()
    {
        var result = JsonConvert.DeserializeObject<PeriodResult>("""
        { "result": { "gross": 50000, "net": 50000, "netAfterFixed": 20000, "netAfterCharges": 25000 },
          "fixedCosts": { "total": 30000, "days": 30 },
          "charges": { "financial": { "total": 0 }, "total": 0, "operatingAids": { "total": 5000 } } }
        """)!;

        Assert.True(result.HasAidsStep);
        Assert.True(result.HasFinalResult);
        Assert.Equal("Résultat après charges", result.FinalResultTitle);
        Assert.Equal("Résultat après frais fixes", result.HeadlineTitle);
        Assert.Equal(Cents(result.NetAfterFixedText) + Cents(result.AidsStepText), Cents(result.NetAfterChargesText));
    }

    [Theory]
    [InlineData("""{ "financial": { "total": 0 }, "total": 0 }""")]
    [InlineData("""{ "financial": { "total": 0 }, "total": 0, "operatingAids": null }""")]
    [InlineData("""{ "financial": { "total": 0 }, "total": 0, "operatingAids": { "total": 0 } }""")]
    [InlineData("""{ "financial": { "total": 0 }, "total": 0, "operatingAids": { "total": "beaucoup" } }""")]
    [InlineData("""{ "financial": { "total": 0 }, "total": 0, "operatingAids": [5000] }""")]
    public void Aids_AbsentZeroOrBroken_NoLine(string charges)
    {
        var result = JsonConvert.DeserializeObject<PeriodResult>($$"""
        { "result": { "gross": 50000, "net": 50000, "netAfterFixed": 20000, "netAfterCharges": 20000 },
          "fixedCosts": { "total": 30000, "days": 30 }, "charges": {{charges}} }
        """)!;

        Assert.False(result.HasAidsStep);
        Assert.False(result.HasFinalResult);
    }

    [Fact]
    public void Aids_Repaid_AreSubtracted()
    {
        var result = JsonConvert.DeserializeObject<PeriodResult>("""
        { "result": { "gross": 50000, "net": 50000, "netAfterFixed": 20000, "netAfterCharges": 18000 },
          "fixedCosts": { "total": 30000, "days": 30 },
          "charges": { "financial": { "total": 0 }, "total": 0, "operatingAids": { "received": 0, "pending": 0, "repaid": 2000, "total": -2000 } } }
        """)!;

        Assert.Equal("− 20,00 €", Plain(result.AidsStepText));
    }
}
