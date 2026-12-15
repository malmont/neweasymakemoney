using System.Globalization;
using Easymakemoney.Models;
using Easymakemoney.Utilities;
using Newtonsoft.Json;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>
/// Prévisions (lot PREV-M) : lecture des réponses du serveur telles quelles (exemples du contrat docs/prev-gestion.md, § 8 r2,
/// § 5 et § 9.1, repris des essais de la gestion web) et règles d'affichage.
/// </summary>
[Collection("SiteCurrency")]
public class PrevTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public PrevTests()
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

    private static string Digits(string text) => new(text.Where(char.IsDigit).ToArray());

    /// <summary>§ 8 r2 : fenêtre de 31 jours, 10 écoulés (valeurs de PrevTrackingTest du backend).</summary>
    public const string TrackingJson = """
    {
      "plan": { "id": 1, "version": 2, "from": "2026-12-01", "to": "2027-02-28" },
      "period": { "id": 7, "periodKey": "2026-12", "from": "2026-12-01", "to": "2026-12-31" },
      "window": { "from": "2026-12-01", "to": "2026-12-31", "days": 31, "elapsedDays": 10, "dayIndex": 10, "todayShare": 0.5 },
      "color": "red",
      "lines": [
        { "category": "trip", "label": "Voyage", "planned": 0, "actual": 0, "remaining": 0, "ratio": null, "status": "none", "color": "none" },
        { "category": "purchases", "label": "Achats", "planned": 1000, "actual": 0, "remaining": 1000, "ratio": 0, "status": "ok", "color": "green" },
        { "category": "advertising", "label": "Pub", "planned": 1000, "actual": 850, "remaining": 150, "ratio": 0.85, "status": "warning", "color": "orange" },
        { "category": "other", "label": "Autres", "planned": 1000, "actual": 1200, "remaining": -200, "ratio": 1.2, "status": "over", "color": "red" },
        { "category": "shipping", "label": "Port", "planned": 1, "actual": 1, "remaining": 0, "ratio": 1, "status": "ok", "color": "green" }
      ],
      "sales": { "expected": 10000, "actual": 0, "gap": -1.0, "status": "far_behind", "color": "red", "early": true, "notice": "EARLY_IN_PERIOD", "planned": 31000 },
      "profitability": { "resultToDate": -500, "grossMarginToDate": 0, "fixedCostsToDate": 0, "projectedResult": -1500, "projectedSales": 0, "breakEvenSales": 5000, "status": "below_break_even", "color": "red", "early": true }
    }
    """;

    /// <summary>§ 5 (exemple « current » de prev2-exemples, sans la simulation).</summary>
    public const string CurrentPlanJson = """
    {
      "id": 2, "version": 2, "from": "2051-07-25", "to": "2051-09-22", "followed": true,
      "pending": { "from": "2051-09-13", "to": "2051-09-22" }, "tripId": 1,
      "validatedBy": "gerant@example.invalid", "validatedAt": "2026-12-03T08:38:12+00:00", "replacedAt": null,
      "budgets": [
        { "to": "2051-08-13", "from": "2051-07-25", "mode": "current", "planned": { "trip": 0, "other": 0, "purchases": 100000, "advertising": 57000 }, "periodId": 1, "periodKey": "prev2-1-4977" },
        { "to": "2051-09-12", "from": "2051-08-29", "mode": "plan", "planned": { "trip": 35000, "other": 5000, "purchases": 240000, "advertising": 0 }, "periodId": 3, "periodKey": "prev2-3-64f4" }
      ]
    }
    """;

    /// <summary>§ 9.1 : 250,00 en « autres » le 8 décembre 2026 ; 100,00 tiennent dans le budget, 150,00 au-delà.</summary>
    public const string SpendJson = """
    {
      "notice": "ESTIMATES", "spend": { "amount": 25000, "category": "other", "date": "2026-12-08" },
      "plan": { "version": 1, "from": "2026-12-03", "to": "2027-02-21" }, "period": { "id": 1, "name": "Hiver 2026-2027" },
      "budget": { "planned": 10000, "actual": 0, "remaining": 10000, "plan": 10000 }, "beyondPlan": 15000, "threshold": 0,
      "verdict": "affordable",
      "before": { "treasuryLowest": 99945500, "treasuryEnd": 99945500, "result": -4500, "sales": 0, "breakEven": null },
      "after": { "treasuryLowest": 99930500, "treasuryEnd": 99930500, "result": -19500, "sales": 0, "breakEven": null },
      "caveats": ["ESTIMATES", "NO_MARGIN_HISTORY", "ADS_EFFECT_ASSUMED_ZERO", "SHORT_HISTORY"],
      "commentary": { "conversationId": 2, "messageId": 4, "state": "pending" }, "cost": 1,
      "credits": { "monthly": 100, "used": 2, "remaining": 98, "resetAt": "2027-01-01T00:00:00-05:00", "base": 100, "fromForfaits": 0 }
    }
    """;

    [Fact]
    public void Tracking_ReadAsServed_FourPlanLinesInWebOrder_ShippingAndUnknownDropped()
    {
        var tracking = JsonConvert.DeserializeObject<PrevTracking>(TrackingJson)!;

        Assert.True(tracking.HasTracking);
        Assert.Equal("red", tracking.color);
        Assert.Equal(new[] { "purchases", "trip", "advertising", "other" }, tracking.PlanLines().Select(line => line.category));
        Assert.Equal((31, 10), (tracking.window!.days, tracking.window.elapsedDays));
        Assert.Equal(("far_behind", -1.0, true), (tracking.sales!.status, tracking.sales.gap, tracking.sales.early));
        Assert.Equal(("below_break_even", 5000L), (tracking.profitability!.status, tracking.profitability.breakEvenSales));
    }

    [Theory]
    [InlineData("""{ "plan": null, "reason": "NO_PLAN", "color": "none" }""", "NO_PLAN")]
    [InlineData("""{ "plan": { "id": 1, "version": 1 }, "reason": "NO_PERIOD", "color": "none" }""", "NO_PERIOD")]
    [InlineData("""{ "plan": { "id": 1, "version": 1 }, "period": { "id": 3 }, "reason": "PERIOD_NOT_IN_PLAN", "color": "none" }""", "PERIOD_NOT_IN_PLAN")]
    public void Tracking_WithoutAnythingToFollow_IsAReasonNotAnError(string json, string reason)
    {
        var tracking = JsonConvert.DeserializeObject<PrevTracking>(json)!;

        Assert.False(tracking.HasTracking);
        Assert.Equal(reason, tracking.reason);
        Assert.Empty(tracking.PlanLines());
        Assert.NotEqual(PrevRules.ReasonText("UNKNOWN"), PrevRules.ReasonText(reason));
    }

    [Fact]
    public void TrackingLine_Texts_RemainingOverAndNotPlanned_NeverColorAlone()
    {
        var lines = JsonConvert.DeserializeObject<PrevTracking>(TrackingJson)!.PlanLines();
        var purchases = lines[0];
        var trip = lines[1];
        var ads = lines[2];
        var other = lines[3];

        Assert.StartsWith("Il vous reste", purchases.RemainingText);
        Assert.Equal("1000", Digits(purchases.RemainingText));
        Assert.Equal("Non prévu dans le plan", trip.RemainingText);
        Assert.StartsWith("Au-delà du plan de", other.RemainingText);
        Assert.Equal("200", Digits(other.RemainingText));

        Assert.Equal(("✓", "Dans le plan"), (purchases.Symbol, purchases.StateText));
        Assert.Equal(("!", "À surveiller"), (ads.Symbol, ads.StateText));
        Assert.Equal(("✕", "Au-delà du plan"), (other.Symbol, other.StateText));
        Assert.Equal(("–", "Non suivi"), (trip.Symbol, trip.StateText));
    }

    [Fact]
    public void TrackingLine_ProgressIsCappedAtOne_ButTheTruePercentIsWritten()
    {
        var lines = JsonConvert.DeserializeObject<PrevTracking>(TrackingJson)!.PlanLines();

        Assert.Equal(1.0, lines[3].Progress);
        Assert.Equal("120\u00A0%", lines[3].PercentText);
        Assert.Equal(0.85, lines[2].Progress, 3);
        Assert.Equal("85\u00A0%", lines[2].PercentText);
        Assert.Equal(0, lines[1].Progress);
        Assert.Equal(string.Empty, lines[1].PercentText);
    }

    [Theory]
    [InlineData("green")]
    [InlineData("orange")]
    [InlineData("red")]
    [InlineData("none")]
    [InlineData("purple")]
    [InlineData(null)]
    public void Colors_KnownOrUnknown_AlwaysGiveAWordAndASymbol(string? color)
    {
        Assert.False(string.IsNullOrEmpty(PrevRules.ColorWord(color)));
        Assert.False(string.IsNullOrEmpty(PrevRules.ColorSymbol(color)));
        Assert.NotNull(PrevRules.ColorOf(color));
    }

    [Fact]
    public void CurrentPlan_BudgetsReadAsServed_EmailNeverRead()
    {
        var plan = JsonConvert.DeserializeObject<PrevCurrentPlan>(CurrentPlanJson)!;

        Assert.Equal((2, "2051-07-25", "2051-09-22"), (plan.version, plan.from, plan.to));
        Assert.Equal(2, plan.budgets.Count);
        Assert.True(plan.budgets[0].IsCurrent);
        Assert.False(plan.budgets[1].IsCurrent);
        Assert.Equal("25/07/2051 au 13/08/2051", plan.budgets[0].DatesText);
        Assert.StartsWith("Achats de stock", plan.budgets[0].LinesText);
        Assert.DoesNotContain("Voyage", plan.budgets[0].LinesText);
        Assert.Contains("Voyage d'achat", plan.budgets[1].LinesText);
        Assert.DoesNotContain(typeof(PrevCurrentPlan).GetProperties(), property => property.Name == "validatedBy");
    }

    [Fact]
    public void CurrentPlan_BudgetWithNothingPlanned_SaysSo()
    {
        var budget = new PrevPlanBudget { planned = new() { ["trip"] = 0, ["other"] = 0 } };

        Assert.Equal("Aucune dépense prévue", budget.LinesText);
    }

    [Fact]
    public void Spend_ResponseReadAsServed_VerdictIsTheServers()
    {
        var result = JsonConvert.DeserializeObject<PrevSpendResult>(SpendJson)!;

        Assert.Equal("affordable", result.Verdict);
        Assert.Equal((15000L, 10000L), (result.beyondPlan, result.budget!.remaining));
        Assert.Equal(4, result.caveats.Count);

        var rows = PrevRules.SpendRows(result, "EUR");
        Assert.Equal(5, rows.Count);
        Assert.Equal("Trésorerie la plus basse", rows[0].Label);
        Assert.Equal("99945500", Digits(rows[0].BeforeText));
        Assert.Equal("99930500", Digits(rows[0].AfterText));
        Assert.Equal(("non calculable", "non calculable"), (rows[4].BeforeText, rows[4].AfterText));
    }

    [Theory]
    [InlineData("within_plan", "within_plan")]
    [InlineData("affordable", "affordable")]
    [InlineData("not_affordable", "not_affordable")]
    [InlineData("unknown", "unknown")]
    [InlineData("great", "unknown")]
    [InlineData(null, "unknown")]
    public void Spend_UnknownVerdict_IsNeverGuessed(string? served, string expected)
    {
        var result = new PrevSpendResult { verdict = served };

        Assert.Equal(expected, result.Verdict);
        Assert.False(string.IsNullOrEmpty(PrevRules.VerdictText(result.Verdict)));
    }

    [Fact]
    public void Spend_VerdictSymbols_OkErrorWarn()
    {
        Assert.Equal(new[] { "✓", "✓", "!", "✕", "!" }, PrevRules.Verdicts.Select(PrevRules.VerdictSymbol));
    }

    [Fact]
    public void SpendBody_ReproducesTheContractRequest()
    {
        var (body, problems) = PrevRules.SpendBody(25000, "other", new DateTime(2026, 12, 8), new DateTime(2026, 12, 3), "2027-02-21");

        Assert.Empty(problems);
        Assert.NotNull(body);
        Assert.Equal(25000L, body!["amount"]);
        Assert.Equal("other", body["category"]);
        Assert.Equal("2026-12-08", body["date"]);
        Assert.Equal("fr", body["locale"]);
    }

    [Fact]
    public void SpendBody_ChecksBeforeSending_UnderTheServerNames()
    {
        var today = new DateTime(2026, 12, 3);

        var (body, problems) = PrevRules.SpendBody(null, "shipping", today, today, "2027-02-21");
        Assert.Null(body);
        Assert.Equal(new[] { "amount", "category" }, problems.Keys.OrderBy(key => key));

        (_, problems) = PrevRules.SpendBody(0, "trip", new DateTime(2027, 3, 1), today, "2027-02-21");
        Assert.Equal(new[] { "amount", "date" }, problems.Keys.OrderBy(key => key));

        (_, problems) = PrevRules.SpendBody(1000, "trip", new DateTime(2026, 12, 2), today, "2027-02-21");
        Assert.Equal(new[] { "date" }, problems.Keys);

        (_, problems) = PrevRules.SpendBody(1000, "trip", new DateTime(2027, 2, 21), today, "2027-02-21");
        Assert.Empty(problems);
    }

    [Fact]
    public void SpendCategories_AreTheFourOfTheServer()
    {
        Assert.Equal(new[] { "purchases", "advertising", "trip", "other" }, PrevRules.SpendCategories);
    }

    [Theory]
    [InlineData("ESTIMATES")]
    [InlineData("NO_MARGIN_HISTORY")]
    [InlineData("ADS_EFFECT_ASSUMED_ZERO")]
    [InlineData("SHORT_HISTORY")]
    [InlineData("NO_CASH_BALANCE")]
    [InlineData("CASH_BALANCE_DATED")]
    [InlineData("LAST_YEAR_MISSING_USED_PACE")]
    [InlineData("STOCK_RUNS_OUT")]
    [InlineData("BUDGET_NOT_FROM_PLAN")]
    [InlineData("EARLY_IN_PERIOD")]
    public void Caveats_AllKnownCodesAreTranslated_NeverShownRaw(string code)
    {
        var text = PrevRules.CaveatText(code);

        Assert.NotEqual(PrevRules.CaveatText("SOMETHING_NEW"), text);
        Assert.DoesNotContain(code, text);
    }

    [Fact]
    public void Caveats_UnknownCode_GivesANeutralText()
    {
        Assert.Equal("Remarque de l'application sur ce calcul.", PrevRules.CaveatText("SOMETHING_NEW"));
    }
}
