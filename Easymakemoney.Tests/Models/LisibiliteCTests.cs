using System.Globalization;
using Easymakemoney.Models;
using Easymakemoney.Models.DashbordCollection;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Dashboard;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>
/// Lot LISIBILITÉ C (mobile) : tableau de bord de la période, fiche d'une commande, suivi du plan et mois du plan lisibles par
/// quelqu'un qui n'est pas du métier. Champs du serveur (branche lisibilite-c, pas encore en ligne) lus quand ils sont là,
/// affichage d'avant sinon ; réponses simulées d'après la forme relayée. Textes fr mot pour mot avec le web (lisib-c-w).
/// </summary>
[Collection("SiteCurrency")]
public class LisibiliteCTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public LisibiliteCTests()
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

    private static string Plain(string text) => text.Replace('\u202F', ' ').Replace('\u00A0', ' ');

    // --- Textes partagés avec le web ---

    [Fact]
    public void Texts_AreTheWebOnes_WordForWord()
    {
        Assert.Equal("Résultat après frais fixes", FigureTexts.ResultAfterFixed);
        Assert.Equal("Hors plan", FigureTexts.OffPlan);
        Assert.Equal("Détails", FigureTexts.Details);
        Assert.Equal("Ce que vous gagnez sur un article, comparé à ce qu'il vous a coûté.", FigureTexts.MarginRateHelp);
        Assert.Equal("La part du prix de vente qui vous reste une fois l'article payé.", FigureTexts.MarkupRateHelp);
        Assert.Equal("Le nombre par lequel on multiplie le coût d'achat pour obtenir le prix de vente.", FigureTexts.CoefficientHelp);
        Assert.Equal("Achats de stock de la période", FigureTexts.PeriodPurchases);
        Assert.Equal("Achats de stock de cette commande", FigureTexts.OrderPurchases);
        Assert.Equal("Autres postes (non prévus)", FigureTexts.OtherPosts);
        Assert.Equal("Régler le budget de la période", FigureTexts.SetGeneralBudget);
        Assert.Equal("Au-delà du plan de 376,81 €", FigureTexts.OverPlan("376,81 €"));
        Assert.Equal("Si tout ce stock est vendu : 5 400 € de ventes, dont 2 400 € de marge", FigureTexts.StockIfSold("5 400 €", "2 400 €"));
        Assert.Equal("Jour 3 du plan sur 78", FigureTexts.PlanDay(3, 78));
        Assert.Equal("période de 89 jours", FigureTexts.PeriodDays(89));
        Assert.Equal("Prévu à ce jour : 101,65 € (740,00 € pour le mois)", FigureTexts.PlannedToDate("101,65 €", "740,00 €"));
    }

    [Theory]
    [InlineData(0, "0 article commandé")]
    [InlineData(1, "1 article commandé")]
    [InlineData(2, "2 articles commandés")]
    [InlineData(114, "114 articles commandés")]
    [InlineData(1234, "1 234 articles commandés")]
    public void ItemsOrdered_SingularForZeroAndOne(int count, string expected)
    {
        Assert.Equal(expected, Plain(FigureTexts.ItemsOrdered(count)));
    }

    [Theory]
    [InlineData("2027-Q1", "Hiver 2026-2027")]
    [InlineData("2026-Q2", "Printemps 2026")]
    [InlineData("2026-Q3", "Été 2026")]
    [InlineData("2026-Q4", "Automne 2026")]
    [InlineData("2026-M01", "Janvier 2026")]
    [InlineData("2026-M12", "Décembre 2026")]
    [InlineData("2026-S2", "Semestre 2 2026")]
    [InlineData("2026-12", null)]
    [InlineData("prev2-1-4977", null)]
    [InlineData(null, null)]
    public void GeneratedPeriodName_FromKnownKeysOnly(string? key, string? expected)
    {
        Assert.Equal(expected, FigureTexts.GeneratedPeriodName(key));
    }

    [Fact]
    public void DaysBetween_BoundsIncluded_NullWhenMissingOrInverted()
    {
        Assert.Equal(89, FigureTexts.DaysBetween("2026-12-02", "2027-02-28"));
        Assert.Equal(1, FigureTexts.DaysBetween("2027-03-01", "2027-03-01"));
        Assert.Equal(29, FigureTexts.DaysBetween("2024-02-01", "2024-02-29"));
        Assert.Null(FigureTexts.DaysBetween("2027-03-02", "2027-03-01"));
        Assert.Null(FigureTexts.DaysBetween("2027-03-01", null));
        Assert.Null(FigureTexts.DaysBetween("pas une date", "2027-03-01"));
    }

    // --- Budget général : caché seulement quand le serveur dit qu'il n'est pas réglé ---

    private const string CollectionJson = """
    {
      "averageMultiplier": 2.25,
      "budgetGeneral": { "generalBudget": 0, "usedBudget": 300000, "remainingBudget": -300000 BUDGET },
      "collectionDuration": { "startDate": "2026-12-01", "endDate": "2027-02-28", "days": "90" },
      "totalItemCost": 300000,
      "generalExpenses": { "totalExpenseCost": 0, "totalShippingCost": 0, "totalGeneralExpenses": 0 },
      "statistics": { "orderCount": 3, "itemCount": 114, "modelCount": 12 },
      "valeurStock": { "stockValue": 540000, "marge": 240000 },
      "tauxMarge": { "tauxMarge": 80, "tauxMarque": 44.4 },
      "plan": null
    }
    """;

    private static DashBoardCollection Collection(string budget = "") =>
        JsonConvert.DeserializeObject<DashBoardCollection>(CollectionJson.Replace("BUDGET", budget))!;

    [Theory]
    [InlineData("", true)]
    [InlineData(", \"budgetSet\": false, \"budget\": null", false)]
    [InlineData(", \"budget\": null", false)]
    [InlineData(", \"budgetSet\": false", false)]
    [InlineData(", \"budgetSet\": true, \"budget\": 300000", true)]
    public void BudgetGeneral_HiddenOnlyWhenTheServerSaysItIsNotSet(string fields, bool shown)
    {
        var dashboard = Collection(fields);

        Assert.Equal(shown, dashboard.budgetGeneral.IsShown);
        Assert.Equal(shown, dashboard.IsBudgetShown);
    }

    [Fact]
    public void BudgetGeneral_FieldsRead_WhenServed()
    {
        var bg = Collection(", \"budgetSet\": true, \"budget\": 300000").budgetGeneral;

        Assert.True(bg.budgetSet);
        Assert.Equal(300000, bg.budget);
        Assert.True(bg.HasBudgetField);
        Assert.False(Collection().budgetGeneral.HasBudgetField);
        Assert.Null(Collection().budgetGeneral.budgetSet);
    }

    [Fact]
    public void CollectionDashboard_StockAndItemsInPlainWords()
    {
        var dashboard = Collection();

        Assert.Equal("Si tout ce stock est vendu : 5 400,00 € de ventes, dont 2 400,00 € de marge", Plain(dashboard.StockIfSoldText));
        Assert.Equal("114 articles commandés", dashboard.ItemsOrderedText);
    }

    [Fact]
    public void OrderDashboard_SameWords_AndBudgetHiddenWhenNotSet()
    {
        var order = JsonConvert.DeserializeObject<Easymakemoney.Models.DashboardCommand.DashboardCommand>("""
            {
              "averageMultiplier": 2.5, "totalItemCost": 12000, "totalFraisDePort": 0,
              "budgetGeneral": { "generalBudget": 0, "usedBudget": 0, "remainingBudget": 0, "budgetSet": false, "budget": null },
              "statistics": { "orderCount": 1, "itemCount": 1, "modelCount": 1 },
              "valeurStock": { "stockValue": 30000, "marge": 18000 },
              "tauxMarge": { "tauxMarge": 150, "tauxMarque": 60 },
              "transporteur": null
            }
            """)!;

        Assert.False(order.IsBudgetShown);
        Assert.Equal("1 article commandé", order.ItemsOrderedText);
        Assert.Equal("Si tout ce stock est vendu : 300,00 € de ventes, dont 180,00 € de marge", Plain(order.StockIfSoldText));
    }

    // --- Pastilles : le libellé du serveur prime, sinon « Au-delà du plan de X », sinon « Hors plan » ---

    [Fact]
    public void Badges_ServerLabelFirst_ThenOverAmount_ThenFallback()
    {
        var plan = PrevDashboardPlanTests.Plan("""
            {
              "purchases": { "state": "off_track", "label": "Au-delà du plan de 376,81 €", "overAmount": 37681 },
              "other": { "state": "off_track", "overAmount": 20000 },
              "shipping": { "state": "off_track" },
              "trip": { "state": "off_track", "overAmount": "beaucoup" },
              "sales": { "state": "on_track", "label": "Dans le plan" }
            }
            """);

        var tracking = PrevRules.ReadDashboardPlan(plan)!;

        Assert.Equal("Au-delà du plan de 376,81 €", tracking.Badge("purchases")!.Label);
        Assert.Equal(37681, tracking.Badge("purchases")!.overAmount);
        Assert.Equal("Au-delà du plan de 200,00 €", Plain(tracking.Badge("other")!.Label));
        Assert.Equal("Hors plan", tracking.Badge("shipping")!.Label);
        Assert.Null(tracking.Badge("trip")!.overAmount);
        Assert.Equal("Hors plan", tracking.Badge("trip")!.Label);
        Assert.Null(tracking.Badge("sales")!.overAmount);
        Assert.Equal("✓ Dans le plan", tracking.Badge("sales")!.Text);
    }

    [Fact]
    public void Badges_WithoutNewFields_UnchangedExceptTheFallbackWord()
    {
        var tracking = PrevRules.ReadDashboardPlan(PrevDashboardPlanTests.Plan())!;

        Assert.All(tracking.Badges.Values, badge => Assert.Null(badge.overAmount));
        Assert.Equal("En retard", tracking.Badge("sales")!.Label);
    }

    // --- Suivi : window.label du serveur, sinon nom lisible et « Jour N du plan sur M » ---

    [Fact]
    public void Header_ServerLabelIsShownAsIs()
    {
        var plan = PrevDashboardPlanTests.Plan();
        plan["window"]!["label"] = "Hiver 2026-2027 · jour 3 du plan sur 78";
        var followUp = new PlanFollowUpViewModel();

        followUp.Apply(PrevRules.ReadDashboardPlan(plan), "EUR");

        Assert.Equal("Hiver 2026-2027 · jour 3 du plan sur 78", followUp.HeaderText);
    }

    [Fact]
    public void Header_WithoutLabel_ReadableNameFromKey_PlanDay_AndPeriodLength()
    {
        var plan = PrevDashboardPlanTests.Plan();
        plan["period"] = JObject.Parse("""{ "id": 7, "periodKey": "2027-Q1", "from": "2026-12-02", "to": "2027-02-28" }""");
        plan["window"] = JObject.Parse("""{ "from": "2026-12-13", "to": "2027-02-28", "days": 78, "elapsedDays": 2, "dayIndex": 3 }""");
        var followUp = new PlanFollowUpViewModel();

        followUp.Apply(PrevRules.ReadDashboardPlan(plan), "EUR");

        Assert.Equal("Hiver 2026-2027 · Jour 3 du plan sur 78 · période de 89 jours", followUp.HeaderText);
        Assert.DoesNotContain("2027-Q1", followUp.HeaderText);
    }

    [Fact]
    public void Header_ServedNameWins_AndNoPeriodLengthWithoutDates()
    {
        var plan = PrevDashboardPlanTests.Plan();
        plan["period"] = JObject.Parse("""{ "id": 7, "periodKey": "2027-Q1", "name": "Mon hiver" }""");
        var followUp = new PlanFollowUpViewModel();

        followUp.Apply(PrevRules.ReadDashboardPlan(plan), "EUR");

        Assert.Equal("Mon hiver · Jour 10 du plan sur 31", followUp.HeaderText);
    }

    // --- Postes non prévus repliés ---

    [Fact]
    public void UnplannedPosts_AreFolded_SpentOnesKeepTheirCard()
    {
        var plan = PrevDashboardPlanTests.Plan();
        plan["lines"] = JArray.Parse("""
            [
              { "category": "purchases", "planned": 300000, "actual": 337681, "remaining": -37681, "ratio": 1.13, "status": "over", "color": "red" },
              { "category": "trip", "planned": 0, "actual": 0, "remaining": 0, "ratio": null, "status": "none", "color": "none" },
              { "category": "advertising", "planned": 0, "actual": 4500, "remaining": -4500, "ratio": null, "status": "none", "color": "none" },
              { "category": "other", "planned": 0, "actual": 0, "remaining": 0, "ratio": null, "status": "none", "color": "none" }
            ]
            """);
        var followUp = new PlanFollowUpViewModel();

        followUp.Apply(PrevRules.ReadDashboardPlan(plan), "EUR");

        var purchases = Assert.Single(followUp.Lines);
        Assert.Equal("Au-delà du plan de 376,81 €", Plain(purchases.RemainingText));
        Assert.Equal("Au-delà du plan", purchases.StateText);
        Assert.Equal("advertising", Assert.Single(followUp.OtherLines).category);
        Assert.Equal(["trip", "other"], followUp.UnspentLines.Select(line => line.category));
        Assert.Equal("Non prévus par le plan : voyage d'achat, autres dépenses (rien dépensé).", followUp.UnspentOtherText);
        Assert.True(followUp.HasOthers);
        Assert.Equal("Autres postes (non prévus)", followUp.OtherTitle);

        Assert.False(followUp.IsOtherOpen);
        Assert.Equal("▸ Autres postes (non prévus)", followUp.OtherToggleText);
        followUp.ToggleOtherCommand.Execute(null);
        Assert.True(followUp.IsOtherOpen);
        Assert.Equal("▾ Autres postes (non prévus)", followUp.OtherToggleText);

        // Un nouveau suivi referme le bloc.
        followUp.Apply(PrevRules.ReadDashboardPlan(plan), "EUR");
        Assert.False(followUp.IsOtherOpen);
    }

    [Fact]
    public void AllPostsPlanned_NoFoldedBlock()
    {
        var plan = PrevDashboardPlanTests.Plan();
        plan["lines"] = JArray.Parse("""[ { "category": "purchases", "planned": 1000, "actual": 0, "remaining": 1000, "ratio": 0, "status": "ok", "color": "green" } ]""");
        var followUp = new PlanFollowUpViewModel();

        followUp.Apply(PrevRules.ReadDashboardPlan(plan), "EUR");

        Assert.False(followUp.HasOthers);
        Assert.False(followUp.HasUnspentOthers);
        Assert.Empty(followUp.OtherLines);
    }

    // --- Mois du plan : « Prévu à ce jour » quand plannedToDate est servi ---

    private const string MonthsJson = """
    {
      "plans": [ { "id": 12, "version": 3, "scope": "periods" } ],
      "months": [
        { "planId": 12, "version": 3, "periodId": 99, "period": "2027-Q1", PERIODNAME "index": 1, "from": "2026-12-01", "to": "2026-12-31", "days": 31,
          "state": "current", "planned": { "sales": 74000, "grossMargin": 30000, "purchases": 20000 },
          "actual": { "through": "2026-12-15", "sales": 397000, "grossMargin": 150000, "purchases": 10000 },
          "delta": { "sales": 386835, "grossMargin": 135000, "purchases": 1000 } TODATE },
        { "planId": 12, "version": 3, "periodId": 99, "period": "2027-Q1", "index": 2, "from": "2027-01-01", "to": "2027-01-31", "days": 31,
          "state": "future", "planned": { "sales": 80000 }, "actual": null, "delta": null, "plannedToDate": { "sales": 1 } }
      ]
    }
    """;

    private static List<PrevPlanMonthRow> MonthRows(string toDate = "", string periodName = "") =>
        PrevPeriodRules.MonthRows(
            JsonConvert.DeserializeObject<PrevPlanMonths>(MonthsJson.Replace("TODATE", toDate).Replace("PERIODNAME", periodName))!,
            null, "EUR");

    [Fact]
    public void Months_PlannedToDateServed_IsUsedAsIs_WithTheMonthInBrackets()
    {
        var rows = MonthRows(", \"plannedToDate\": { \"sales\": 10165, \"grossMargin\": 15000, \"purchases\": 9000 }");

        var figures = rows[0].Figures;
        Assert.Equal("3 970,00 €", Plain(figures[0].ActualText));
        Assert.Equal("Prévu à ce jour : 101,65 € (740,00 € pour le mois)", Plain(figures[0].PlannedText));
        Assert.Equal("3 868,35 € de plus que prévu", Plain(figures[0].GapText));
        Assert.Equal("Prévu à ce jour : 150,00 € (300,00 € pour le mois)", Plain(figures[1].PlannedText));
        Assert.Equal("1 350,00 € de plus que prévu", Plain(figures[1].GapText));
        Assert.Equal("Prévu à ce jour : 90,00 € (200,00 € pour le mois)", Plain(figures[2].PlannedText));
        Assert.Equal("10,00 € de plus que prévu", Plain(figures[2].GapText));
        // Mois à venir : jamais de prévu à ce jour, même si le serveur en envoyait un ; une ligne compacte.
        Assert.Empty(rows[1].Figures);
        Assert.Equal("Prévu : ventes 800,00 €", Plain(rows[1].PlannedText));
    }

    [Fact]
    public void Months_WithoutPlannedToDate_ItIsTheActualMinusTheGap()
    {
        // Décembre de la capture du propriétaire : réel 3 970,00, écart +3 860,95 → prévu à ce jour 109,05 (jamais le prévu du mois seul).
        var rows = PrevPeriodRules.MonthRows(
            JsonConvert.DeserializeObject<PrevPlanMonths>(MonthsJson.Replace("386835", "386095").Replace("TODATE", "").Replace("PERIODNAME", ""))!,
            null, "EUR");

        var sales = rows[0].Figures[0];
        Assert.Equal("Ventes", sales.Label);
        Assert.Equal("3 970,00 €", Plain(sales.ActualText));
        Assert.Equal("Prévu à ce jour : 109,05 € (740,00 € pour le mois)", Plain(sales.PlannedText));
        Assert.Equal("3 860,95 € de plus que prévu", Plain(sales.GapText));
        Assert.Equal("✓", sales.GapSymbol);
        Assert.Equal(PrevRules.ColorOf("green"), sales.GapColor);
    }

    [Fact]
    public void Months_PartialPlannedToDate_TheOthersAreDeducedFromTheGap()
    {
        var rows = MonthRows(", \"plannedToDate\": { \"sales\": 10165 }");

        Assert.StartsWith("Prévu à ce jour : 101,65 €", Plain(rows[0].Figures[0].PlannedText));
        Assert.Equal("Prévu à ce jour : 150,00 € (300,00 € pour le mois)", Plain(rows[0].Figures[1].PlannedText));
    }

    [Fact]
    public void Months_NoGapServed_OnlyTheMonthPlanned_NoGapSentence()
    {
        var rows = PrevPeriodRules.MonthRows(
            JsonConvert.DeserializeObject<PrevPlanMonths>(MonthsJson.Replace("\"delta\": { \"sales\": 386835, \"grossMargin\": 135000, \"purchases\": 1000 }", "\"delta\": null")
                .Replace("TODATE", "").Replace("PERIODNAME", ""))!,
            null, "EUR");

        var sales = rows[0].Figures[0];
        Assert.Equal("Prévu pour le mois : 740,00 €", Plain(sales.PlannedText));
        Assert.False(sales.HasGap);
        Assert.Equal(string.Empty, sales.GapSymbol);
    }

    [Theory]
    // Ventes et marge : plus = vert ✓, moins = orange !
    [InlineData("Ventes", true, 500, true, "5,00 € de plus que prévu")]
    [InlineData("Ventes", true, -500, false, "5,00 € de moins que prévu")]
    [InlineData("Marge", true, 500, true, "5,00 € de plus que prévu")]
    [InlineData("Marge", true, -500, false, "5,00 € de moins que prévu")]
    // Achats : plus = on dépense plus que prévu, orange ! ; moins = vert ✓
    [InlineData("Achats", false, 500, false, "5,00 € de plus que prévu")]
    [InlineData("Achats", false, -500, true, "5,00 € de moins que prévu")]
    [InlineData("Achats", false, 0, true, "Comme prévu")]
    public void Months_GapColour_DependsOnTheFigure(string label, bool moreIsGood, long delta, bool good, string text)
    {
        var row = PrevPeriodRules.Figure(label, 10000, 5000 + delta, delta, null, moreIsGood, "EUR")!;

        Assert.Equal(text, Plain(row.GapText));
        Assert.Equal(good, row.IsGood);
        Assert.Equal(PrevRules.ColorOf(good ? "green" : "orange"), row.GapColor);
        Assert.Equal(good ? "✓" : "!", row.GapSymbol);
        Assert.Equal(Plain(SiteCurrency.FormatCents(5000 + delta, null, "EUR")), Plain(row.ActualText));
        Assert.Equal($"Prévu à ce jour : {Plain(SiteCurrency.FormatCents(5000, null, "EUR"))} (100,00 € pour le mois)", Plain(row.PlannedText));
    }

    [Fact]
    public void Months_StatePills_BlueCurrent_GreyPast_NeutralFuture()
    {
        Assert.Equal(PrevPeriodRules.CurrentBlue, new PrevPlanMonthRow { State = "current" }.StateColor);
        Assert.Equal(PrevRules.ColorOf(null), new PrevPlanMonthRow { State = "past" }.StateColor);
        Assert.Equal("Terminé", new PrevPlanMonthRow { State = "past" }.StateText);
        var future = new PrevPlanMonthRow { State = "future" };
        Assert.Equal("À venir", future.StateText);
        Assert.Equal(PrevPeriodRules.NeutralText, future.StateColor);
        Assert.Equal(PrevPeriodRules.NeutralStroke, future.StateStroke);
    }

    [Fact]
    public void Months_TitleIsTheMonth_PeriodNameUnderneath_NeverTheKey()
    {
        Assert.Equal("Décembre 2026", MonthRows()[0].Title);
        Assert.Equal("Mon hiver", MonthRows(periodName: "\"periodName\": \" Mon hiver \",")[0].SubTitle);
        Assert.Equal("Hiver 2026-2027", MonthRows()[0].SubTitle);
    }

    // --- Tableau de bord de la période : en titre, le résultat après frais fixes ---

    [Fact]
    public void Headline_IsTheResultAfterFixedCosts_WhenServed()
    {
        var result = new PeriodResult
        {
            result = new PeriodTotals { gross = 288189, net = 288189, netRate = 40, netAfterFixed = 18074, netAfterFixedRate = 2.5 },
            fixedCosts = new PeriodFixedCosts { total = 270115, days = 15 },
        };

        Assert.Equal("Résultat après frais fixes", result.HeadlineTitle);
        Assert.Equal("resultat-apres-frais-fixes", result.HeadlineTerm);
        Assert.Equal("180,74 €", Plain(result.HeadlineText));
        Assert.Equal("2,5\u00A0% des ventes", result.HeadlineRateText);
        Assert.False(result.IsHeadlineLoss);
        Assert.Equal("Résultat avant frais fixes", result.NetStepTitle);
    }

    [Fact]
    public void Headline_WithoutFixedCosts_IsTheResult()
    {
        var result = new PeriodResult { result = new PeriodTotals { net = -5000, netRate = null } };

        Assert.Equal("Résultat", result.HeadlineTitle);
        Assert.Equal("resultat", result.HeadlineTerm);
        Assert.Equal("50,00 €", Plain(result.HeadlineText).TrimStart('-', '−'));
        Assert.True(result.IsHeadlineLoss);
        Assert.False(result.HasHeadlineRate);
        Assert.Equal("Résultat", result.NetStepTitle);
    }
}
