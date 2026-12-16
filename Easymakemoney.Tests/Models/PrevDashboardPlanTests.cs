using System.Globalization;
using Easymakemoney.Models;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Dashboard;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>
/// Suivi du plan dans le tableau de bord de la période : clé « plan » de GET dashboard/collection/{id} (réponse de
/// gestion/prev/suivi + « badges »), pastilles et correspondance clé → compteur.
/// </summary>
[Collection("SiteCurrency")]
public class PrevDashboardPlanTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public PrevDashboardPlanTests()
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

    private const string FullBadges = """
    {
      "sales": { "state": "off_track", "label": "En retard", "reason": "Ventes à 0 % de l'attendu." },
      "profitability": { "state": "watch", "label": "Sous le point mort" },
      "purchases": { "state": "on_track", "label": "Dans le plan" },
      "trip": { "state": "none", "label": "Non prévu" },
      "advertising": { "state": "watch", "label": "85 %" },
      "other": { "state": "off_track", "label": "Dépassé", "reason": "BUDGET_CHANGED_SINCE_PLAN" },
      "shipping": { "state": "on_track", "label": "Port tenu" }
    }
    """;

    /// <summary>Réponse du suivi (exemple du contrat) + mises en garde + pastilles données.</summary>
    public static JObject Plan(string? badges = FullBadges, params string[] caveats)
    {
        var plan = JObject.Parse(PrevTests.TrackingJson);
        plan["caveats"] = new JArray(caveats.Length > 0 ? caveats : new[] { "ESTIMATES", "BUDGET_CHANGED_SINCE_PLAN" });
        if (badges != null)
            plan["badges"] = JObject.Parse(badges);
        return plan;
    }

    [Fact]
    public void Read_NullOrAbsent_GivesNothing()
    {
        Assert.Null(PrevRules.ReadDashboardPlan(null));
        Assert.Null(PrevRules.ReadDashboardPlan(JValue.CreateNull()));
        Assert.Null(PrevRules.ReadDashboardPlan(new JArray()));
        Assert.Null(PrevRules.ReadDashboardPlan(new JValue("plan")));
    }

    [Fact]
    public void Read_InsideTheDashboardResponse_NullPlanKeepsTheDashboard()
    {
        var json = """{ "averageMultiplier": 2, "budgetGeneral": {}, "collectionDuration": {}, "generalExpenses": {}, "statistics": {}, "valeurStock": {}, "tauxMarge": {}, "plan": null }""";

        var dashboard = JsonConvert.DeserializeObject<Easymakemoney.Models.DashbordCollection.DashBoardCollection>(json)!;

        Assert.Equal(2, dashboard.averageMultiplier);
        Assert.Null(PrevRules.ReadDashboardPlan(dashboard.plan));
    }

    [Fact]
    public void Read_Complete_TrackingCaveatsAndAllBadges()
    {
        var tracking = PrevRules.ReadDashboardPlan(Plan())!;

        Assert.True(tracking.HasTracking);
        Assert.Equal(["ESTIMATES", "BUDGET_CHANGED_SINCE_PLAN"], tracking.caveats);
        Assert.Equal(PrevRules.BadgeKeys.OrderBy(key => key), tracking.Badges.Keys.OrderBy(key => key));
        Assert.All(tracking.Badges, pair => Assert.Equal(pair.Key, pair.Value.Key));
        var sales = tracking.Badge("sales")!;
        Assert.Equal(("off_track", "En retard", "Ventes à 0 % de l'attendu."), (sales.State, sales.Label, sales.ReasonText));
        Assert.Null(tracking.Badge("purchases")!.ReasonText);
        Assert.Equal(["purchases", "trip", "advertising", "other", "shipping"], tracking.FollowUpLines().Select(line => line.category));
    }

    [Fact]
    public void Read_PartialBadges_AbsentKeyMeansNoBadge_UnknownAndMalformedAreIgnored()
    {
        var plan = Plan("""
        {
          "sales": { "state": "on_track", "label": "Dans le rythme" },
          "purchases": { "state": "bizarre", "label": 12 },
          "trip": "rouge",
          "loyer": { "state": "off_track", "label": "Dépassé" }
        }
        """);
        plan["nouvelleCle"] = new JObject { ["x"] = 1 };

        var tracking = PrevRules.ReadDashboardPlan(plan)!;

        Assert.Equal(["purchases", "sales"], tracking.Badges.Keys.OrderBy(key => key));
        Assert.Null(tracking.Badge("loyer"));
        Assert.Null(tracking.Badge("trip"));
        Assert.Null(tracking.Badge("shipping"));
        var purchases = tracking.Badge("purchases")!;
        Assert.Equal(("none", "–", "Non suivi"), (purchases.State, purchases.Symbol, purchases.Label));
        // Sans pastille de port, le port reste hors du suivi.
        Assert.Equal(["purchases", "trip", "advertising", "other"], tracking.FollowUpLines().Select(line => line.category));
    }

    [Fact]
    public void Read_WithoutBadges_StillReadsTheTracking()
    {
        var tracking = PrevRules.ReadDashboardPlan(Plan(badges: null))!;

        Assert.True(tracking.HasTracking);
        Assert.Empty(tracking.Badges);
    }

    [Fact]
    public void Read_Malformed_GivesNothing_NeverThrows()
    {
        var plan = Plan();
        plan["lines"] = "pas une liste";

        Assert.Null(PrevRules.ReadDashboardPlan(plan));
    }

    [Fact]
    public void Read_NullListsAreEmptied()
    {
        var plan = Plan();
        plan["lines"] = JValue.CreateNull();
        plan["caveats"] = JValue.CreateNull();

        var tracking = PrevRules.ReadDashboardPlan(plan)!;

        Assert.Empty(tracking.lines);
        Assert.Empty(tracking.caveats);
    }

    [Fact]
    public void Read_PeriodNotInPlan_NothingToFollow()
    {
        var plan = JObject.Parse("""{ "plan": { "id": 1, "version": 1 }, "period": { "id": 3 }, "reason": "PERIOD_NOT_IN_PLAN", "color": "none", "lines": [], "badges": {} }""");

        var tracking = PrevRules.ReadDashboardPlan(plan)!;

        Assert.False(tracking.HasTracking);
    }

    [Theory]
    [InlineData("on_track", "✓", "#15803D")]
    [InlineData("watch", "!", "#B45309")]
    [InlineData("off_track", "✕", "#B91C1C")]
    [InlineData("none", "–", "#6B7280")]
    [InlineData("inconnu", "–", "#6B7280")]
    [InlineData(null, "–", "#6B7280")]
    public void Badge_SymbolAlwaysWithTheColor(string? state, string symbol, string color)
    {
        var badge = new PrevBadge { state = state, label = "Libellé" };

        Assert.Equal(symbol, badge.Symbol);
        Assert.Equal(Color.FromArgb(color), badge.StateColor);
        Assert.Equal($"{symbol} Libellé", badge.Text);
    }

    [Fact]
    public void Badge_Reason_CodeIsTranslated_TextIsShownAsIs_EmptyIsNone()
    {
        Assert.Equal("Un budget a été modifié depuis le plan.", new PrevBadge { reason = "BUDGET_CHANGED_SINCE_PLAN" }.ReasonText);
        Assert.Equal("Vous êtes en avance.", new PrevBadge { reason = " Vous êtes en avance. " }.ReasonText);
        Assert.Null(new PrevBadge { reason = "  " }.ReasonText);
        Assert.Null(new PrevBadge().ReasonText);
    }

    [Theory]
    [InlineData("sales", false, "Ventes d'articles")]
    [InlineData("sales", true, "Ventes d'articles")]
    [InlineData("profitability", false, "Résultat de la période")]
    [InlineData("profitability", true, "Résultat après frais fixes")]
    [InlineData("purchases", false, "Investi en stock pendant la période")]
    [InlineData("other", false, "Notes de frais")]
    [InlineData("shipping", false, "Port payé aux fournisseurs")]
    [InlineData("trip", false, null)]
    [InlineData("advertising", true, null)]
    [InlineData("inconnu", false, null)]
    [InlineData(null, false, null)]
    public void DashboardCounter_MapsEachKeyToItsCounter(string? key, bool hasFixedCosts, string? counter)
    {
        Assert.Equal(counter, PrevRules.DashboardCounter(key, hasFixedCosts));
    }

    [Fact]
    public void FollowUp_Complete_FillsLinesSalesProfitabilityAndCaveats()
    {
        var followUp = new PlanFollowUpViewModel();

        followUp.Apply(PrevRules.ReadDashboardPlan(Plan()), "EUR");

        Assert.True(followUp.HasTracking);
        Assert.Equal("2026-12 · Jour 10 du plan sur 31 · période de 31 jours", followUp.HeaderText);
        Assert.Equal(("✕", "Au-delà du plan"), (followUp.OverallSymbol, followUp.OverallText));
        // LISIBILITÉ C : le voyage, non prévu et sans dépense, est replié sous « Autres postes (non prévus) ».
        Assert.Equal(["purchases", "advertising", "other", "shipping"], followUp.Lines.Select(line => line.category));
        Assert.All(followUp.Lines, line => Assert.Equal("EUR", line.Currency));
        Assert.Empty(followUp.OtherLines);
        Assert.True(followUp.HasOthers);
        Assert.Equal("Non prévus par le plan : voyage d'achat (rien dépensé).", followUp.UnspentOtherText);
        // Lot TABLEAU-PERIODE : le mot de la pastille des ventes (« En retard »), le même qu'en haut du tableau de bord.
        Assert.Equal("Ventes : En retard", followUp.SalesTitle);
        Assert.Contains("-100\u00A0%", followUp.SalesText);
        Assert.Equal("Sous le point mort : pas encore rentable à ce rythme", followUp.ProfitabilityTitle);
        Assert.True(followUp.IsEarly);
        Assert.True(followUp.HasCaveats);
        Assert.Equal(["Ce sont des estimations.", "Un budget a été modifié depuis le plan."], followUp.Caveats);
    }

    [Fact]
    public void FollowUp_EarlyCaveat_IsNotWrittenTwice()
    {
        var followUp = new PlanFollowUpViewModel();

        followUp.Apply(PrevRules.ReadDashboardPlan(Plan(FullBadges, "EARLY_IN_PERIOD", "EARLY_IN_PERIOD")), "EUR");

        Assert.True(followUp.IsEarly);
        Assert.False(followUp.HasCaveats);
    }

    [Fact]
    public void FollowUp_BreakEvenNull_AndSalesGapNull()
    {
        var tracking = PrevRules.ReadDashboardPlan(Plan())!;
        tracking.profitability!.breakEvenSales = null;
        tracking.sales!.gap = null;
        var followUp = new PlanFollowUpViewModel();

        followUp.Apply(tracking, "EUR");

        Assert.Contains("point mort non calculable", followUp.ProfitabilityText);
        Assert.DoesNotContain("écart", followUp.SalesText);
    }

    [Fact]
    public void FollowUp_NothingToFollow_IsEmptied()
    {
        var followUp = new PlanFollowUpViewModel();
        followUp.Apply(PrevRules.ReadDashboardPlan(Plan()), "EUR");

        followUp.Apply(null, "EUR");

        Assert.False(followUp.HasTracking);
        Assert.Empty(followUp.Lines);
        Assert.Empty(followUp.Caveats);
        Assert.Equal(string.Empty, followUp.HeaderText);
    }

    // --- PREV-CLAIR : aujourd'hui compris, période finie ---

    [Fact]
    public void FollowUp_Header_ReadsDayIndex_NotElapsedDays()
    {
        var plan = Plan();
        plan["window"] = JObject.Parse("""{ "from": "2026-12-01", "to": "2027-02-28", "days": 90, "elapsedDays": 12, "dayIndex": 13, "todayShare": 0.5 }""");
        plan["period"]!["name"] = "Hiver 2026-2027";
        var followUp = new PlanFollowUpViewModel();

        followUp.Apply(PrevRules.ReadDashboardPlan(plan), "EUR");

        Assert.Equal("Hiver 2026-2027 · Jour 13 du plan sur 90 · période de 31 jours", followUp.HeaderText);
    }

    [Fact]
    public void FollowUp_Header_WithoutDayIndex_NameOnly()
    {
        var plan = Plan();
        plan["window"] = JObject.Parse("""{ "from": "2026-12-01", "to": "2026-12-31", "days": 31, "elapsedDays": 10 }""");
        var followUp = new PlanFollowUpViewModel();

        followUp.Apply(PrevRules.ReadDashboardPlan(plan), "EUR");

        Assert.Equal("2026-12", followUp.HeaderText);
    }

    [Fact]
    public void FollowUp_FinishedPeriod_HasItsBlock_WithItsBadges()
    {
        var plan = Plan();
        plan["period"] = JObject.Parse("""{ "id": 5, "periodKey": "2026-Q3", "name": "Automne 2026", "from": "2026-09-01", "to": "2026-11-30" }""");
        plan["window"] = JObject.Parse("""{ "from": "2026-09-01", "to": "2026-11-30", "days": 91, "elapsedDays": 91, "dayIndex": 91, "todayShare": null }""");
        var tracking = PrevRules.ReadDashboardPlan(plan);
        var followUp = new PlanFollowUpViewModel();

        followUp.Apply(tracking, "EUR");

        Assert.True(followUp.HasTracking);
        Assert.Equal("Automne 2026 · Jour 91 du plan sur 91 · période de 91 jours", followUp.HeaderText);
        Assert.Equal("✓", tracking!.Badge("shipping")!.Symbol);
    }

    [Fact]
    public void FollowUp_PeriodToCome_IsNull_SectionHidden()
    {
        var followUp = new PlanFollowUpViewModel();

        followUp.Apply(PrevRules.ReadDashboardPlan(JValue.CreateNull()), "EUR");

        Assert.False(followUp.HasTracking);
        Assert.Equal(string.Empty, followUp.HeaderText);
    }
}
