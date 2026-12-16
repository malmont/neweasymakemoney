using System.Globalization;
using Easymakemoney.Models;
using Easymakemoney.Tests.ViewModels;
using Easymakemoney.Utilities;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>
/// PREV-CLAIR (contrat docs/prev-gestion.md § 19-20) : un plan par périodes, ce que valider reprend (replaces), le plan servi et ses
/// périodes, les mois prévu / réel / écart, « Puis-je dépenser ? » et ses impacts, aujourd'hui compris, l'an dernier, codes neufs.
/// </summary>
[Collection("SiteCurrency")]
public class PrevClairTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public PrevClairTests()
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

    private static PrevPlannable Periods(string? json = null) =>
        JsonConvert.DeserializeObject<PrevPlannable>(json ?? PrevProposalsViewModelTests.PeriodsJson)!;

    /// <summary>§ 20.3 : plan v3 par périodes ; Printemps repris par la v5, Été encore suivi mais après une période replanifiée.</summary>
    public const string PeriodsPlanJson = """
    {
      "id": 12, "version": 3, "from": "2026-12-13", "to": "2027-08-31", "followed": true, "scope": "periods",
      "validatedBy": "gerant@example.invalid", "validatedAt": "2026-12-10T09:15:00-05:00",
      "budgets": [
        { "periodId": 9, "periodKey": "2027-Q1", "from": "2026-12-01", "to": "2027-02-28", "mode": "current", "planned": { "purchases": 100000, "advertising": 50000, "trip": 0, "other": 0 } },
        { "periodId": 11, "periodKey": "2027-Q3", "from": "2027-06-01", "to": "2027-08-31", "mode": "plan", "planned": { "purchases": 80000, "advertising": 0, "trip": 0, "other": 5000 } }
      ],
      "periods": [
        { "id": 9, "periodKey": "2027-Q1", "name": "Hiver 2026-2027", "from": "2026-12-01", "to": "2027-02-28", "followed": true, "replacedBy": null, "caveats": [] },
        { "id": 10, "periodKey": "2027-Q2", "name": "Printemps 2027", "from": "2027-03-01", "to": "2027-05-31", "followed": false, "replacedBy": { "planId": 14, "version": 5 }, "caveats": [] },
        { "id": 11, "periodKey": "2027-Q3", "name": "Été 2027", "from": "2027-06-01", "to": "2027-08-31", "followed": true, "replacedBy": null, "caveats": ["EARLIER_PERIOD_REPLANNED"] }
      ]
    }
    """;

    /// <summary>§ 20.6 : les mois de chaque période, de son plan suivi, bout à bout (servis dans le désordre pour l'essai du tri).</summary>
    public const string MonthsJson = """
    {
      "notice": "ESTIMATES", "plan": { "id": 12, "version": 3, "scope": "periods", "from": "2026-12-13", "to": "2027-08-31" },
      "plans": [ { "id": 12, "version": 3, "scope": "periods" }, { "id": 14, "version": 5, "scope": "periods" } ],
      "today": "2026-12-13", "beforePlan": null,
      "months": [
        { "planId": 14, "version": 5, "scope": "periods", "periodId": 10, "index": 1, "from": "2027-03-01", "to": "2027-03-31", "days": 31, "partial": false, "fullDays": 31,
          "state": "future", "planned": { "sales": 300000, "grossMargin": 150000, "purchases": 50000 }, "actual": null, "delta": null,
          "vsLastYear": { "ratio": null, "text": null, "shown": false, "reason": "NO_LAST_YEAR" }, "caveats": [] },
        { "planId": 12, "version": 3, "scope": "periods", "periodId": 9, "index": 1, "from": "2026-12-13", "to": "2026-12-31", "days": 19, "partial": true, "fullDays": 31,
          "state": "current", "planned": { "sales": 200000, "grossMargin": 100000, "purchases": 40000 },
          "actual": { "through": "2026-12-13", "sales": 12000, "grossMargin": 6000, "purchases": 0 },
          "delta": { "sales": -3000, "grossMargin": 500, "purchases": 0 },
          "vsLastYear": { "ratio": 1.23, "text": "environ 23 % de plus que l'an dernier", "shown": true, "reason": null }, "caveats": [] },
        { "planId": 12, "version": 3, "scope": "periods", "periodId": 11, "index": 7, "from": "2027-06-01", "to": "2027-06-30", "days": 30,
          "state": "future", "planned": { "sales": 250000 }, "actual": null, "delta": null, "caveats": ["EARLIER_PERIOD_REPLANNED"] },
        { "index": 2, "from": "pas une date", "to": "2027-01-31" }
      ]
    }
    """;

    /// <summary>§ 20.9 : impacts servis, dans l'ordre (exemple du contrat).</summary>
    public const string ImpactsJson = """
    [
      {"kind":"category","category":"advertising","label":"Publicité · Hiver 2026-2027","highlight":true,"budget":50000,"done":20000,"upcomingEntered":5000,"upcomingPlan":10000,"upcoming":15000,"spend":30000,"remaining":-15000,"over":true},
      {"kind":"global","category":null,"label":"Budget global · Hiver 2026-2027","highlight":false,"budget":400000,"done":180000,"upcomingEntered":20000,"upcomingPlan":90000,"upcoming":110000,"spend":0,"remaining":110000,"over":false},
      {"kind":"inconnu","label":"Ne doit pas paraître"},
      {"kind":"result","label":"Résultat du plan","highlight":true,"before":12000,"after":-3000,"breakEven":0,"below":true},
      {"kind":"treasury","label":"Trésorerie la plus basse","highlight":false,"before":90000,"after":60000,"date":"2027-01-15","threshold":50000,"below":false}
    ]
    """;

    // --- Périodes : de [période] à [période] ---

    [Fact]
    public void Periods_ReadInDateOrder_NameAndCurrentShown()
    {
        var periods = PrevPeriodRules.Usable(Periods());

        Assert.Equal([9, 10, 11, 12, 13], periods.Select(period => period.id));
        Assert.Equal("Hiver 2026-2027 (en cours)", periods[0].ChoiceText);
        Assert.Equal("Printemps 2027", periods[1].ChoiceText);
        Assert.Equal("Du 01/03/2027 au 31/05/2027", periods[1].DatesText);
        Assert.Equal((12, 3, "periods"), (periods[0].plan!.planId, periods[0].plan!.version, periods[0].plan!.scope));
        Assert.Null(periods[1].plan);
    }

    [Fact]
    public void Periods_WithoutDates_AreLeftOut_NameFallsBackToTheKey()
    {
        var plannable = Periods("""
            { "periods": [ { "id": 3, "periodKey": "2027-Q2", "from": "2027-03-01", "to": "2027-05-31" }, { "id": 4, "name": "Sans dates" }, null ] }
            """);

        var period = Assert.Single(PrevPeriodRules.Usable(plannable));
        // LISIBILITÉ C : sans nom, le nom déduit de la clé (jamais « 2027-Q2 ») ; une clé inconnue reste telle quelle.
        Assert.Equal("Printemps 2027", period.Label);
        Assert.Equal("prev2-1-4977", new PrevPeriodRef { periodKey = "prev2-1-4977" }.Label);
        Assert.Equal(4, PrevPeriodRules.MaxPeriods(plannable));
    }

    [Fact]
    public void ToChoices_AtMostMaxPeriods_Consecutive()
    {
        Assert.Equal([9, 10, 11, 12], PrevPeriodRules.ToChoices(Periods(), 9).Select(period => period.id));
        Assert.Equal([10, 11, 12, 13], PrevPeriodRules.ToChoices(Periods(), 10).Select(period => period.id));
        Assert.Empty(PrevPeriodRules.ToChoices(Periods(), 99));
    }

    [Fact]
    public void ToChoices_StopAtAGap_AndAtTwelveCalendarMonths()
    {
        var gap = Periods("""
            { "today": "2027-01-10", "maxPeriods": 4, "periods": [
              { "id": 1, "from": "2027-01-01", "to": "2027-03-31" },
              { "id": 2, "from": "2027-05-01", "to": "2027-06-30" } ] }
            """);
        Assert.Equal([1], PrevPeriodRules.ToChoices(gap, 1).Select(period => period.id));

        var semesters = Periods("""
            { "today": "2027-01-10", "maxPeriods": 6, "periods": [
              { "id": 1, "from": "2027-01-01", "to": "2027-06-30" },
              { "id": 2, "from": "2027-07-01", "to": "2027-12-31" },
              { "id": 3, "from": "2028-01-01", "to": "2028-06-30" } ] }
            """);
        Assert.Equal([1, 2], PrevPeriodRules.ToChoices(semesters, 1).Select(period => period.id));
    }

    [Fact]
    public void DefaultRange_AskedPeriod_ElseCurrent_ElseFirst()
    {
        Assert.Equal((10, 10), PrevPeriodRules.DefaultRange(Periods(), 10));
        Assert.Equal((9, 9), PrevPeriodRules.DefaultRange(Periods(), 77));
        Assert.Equal((9, 9), PrevPeriodRules.DefaultRange(Periods()));
        Assert.Null(PrevPeriodRules.DefaultRange(new PrevPlannable()));
    }

    [Fact]
    public void RangeText_StartsToday_EndsAtTheLastPeriod_ReadOnly()
    {
        Assert.Equal("Du 13/12/2026 au 31/05/2027 · 6 mois du calendrier", PrevPeriodRules.RangeText(Periods(), 9, 10));
        Assert.Equal("Du 01/03/2027 au 31/05/2027 · 3 mois du calendrier", PrevPeriodRules.RangeText(Periods(), 10, 10));
        Assert.Equal(string.Empty, PrevPeriodRules.RangeText(Periods(), 10, 9));
    }

    [Fact]
    public void PlannedInRange_NamesThePeriodsThatAlreadyHaveAPlan()
    {
        Assert.Equal("Déjà planifiée : Hiver 2026-2027 (plan v3), Été 2027 (plan v3)", PrevPeriodRules.PlannedInRangeText(Periods(), 9, 11));
        Assert.Equal(string.Empty, PrevPeriodRules.PlannedInRangeText(Periods(), 10, 10));
    }

    [Fact]
    public void ProposeBody_SendsPeriodsAndMethod_NeverMonthsOrDates()
    {
        var body = JsonConvert.SerializeObject(PrevProposalRules.ProposeBody(new PrevPlanInputs { FromId = 9, ToId = 10, SalesMethod = "average" }));

        Assert.Equal("""{"locale":"fr","inputs":{"periods":{"fromId":9,"toId":10},"salesMethod":"average"}}""", body);
        Assert.Equal("""{"locale":"fr","inputs":{"periods":{"fromId":9,"toId":9}}}""",
            JsonConvert.SerializeObject(PrevProposalRules.ProposeBody(new PrevPlanInputs { FromId = 9, ToId = 9 })));
        Assert.Equal("""{"locale":"fr"}""", JsonConvert.SerializeObject(PrevProposalRules.ProposeBody(null)));
        Assert.DoesNotContain("months", body);
        Assert.DoesNotContain("startDate", body);
    }

    [Theory]
    [InlineData(null, "Au choix du calcul")]
    [InlineData("lastYear", "Même période l'an dernier")]
    [InlineData("average", "Moyenne des dernières périodes")]
    [InlineData("pace", "Rythme des 30 derniers jours")]
    [InlineData("custom", "Mon objectif")]
    [InlineData("autre", "Autre méthode")]
    public void SalesMethods_InClearText(string? method, string label)
    {
        Assert.Equal(label, PrevPeriodRules.MethodLabel(method));
    }

    // --- Ce que valider reprend (replaces) ---

    private static List<PrevReplace> Replaces(string json) => JsonConvert.DeserializeObject<List<PrevReplace>>(json)!;

    [Fact]
    public void Replaces_TakesAndKeeps_InClearText()
    {
        var text = PrevPeriodRules.ReplacesText(Replaces("""
            [ { "planId": 12, "version": 3, "scope": "periods",
                "takes": [ { "id": 10, "periodKey": "2027-Q2", "name": "Printemps 2027" } ],
                "keeps": [ { "id": 9, "name": "Hiver 2026-2027" }, { "id": 11, "name": "Été 2027" } ] } ]
            """));

        Assert.Equal("Ce plan reprend Printemps 2027 de la v3 ; la v3 reste suivie pour Hiver 2026-2027 et Été 2027.", text);
    }

    [Fact]
    public void Replaces_WholePlan_FreePlan_SeveralPlans_Nothing()
    {
        Assert.Equal("Ce plan reprend Hiver 2026-2027, Printemps 2027 et Été 2027 de la v3 ; la v3 ne sera plus suivie.", PrevPeriodRules.ReplacesText(Replaces("""
            [ { "planId": 12, "version": 3, "scope": "periods", "takes": [ { "id": 9, "name": "Hiver 2026-2027" }, { "id": 10, "name": "Printemps 2027" }, { "id": 11, "name": "Été 2027" } ], "keeps": [] } ]
            """)));
        Assert.Equal("Ce plan remplace l'ancien plan (v2).", PrevPeriodRules.ReplacesText(Replaces("""[ { "planId": 4, "version": 2, "scope": "free", "takes": [], "keeps": [] } ]""")));
        Assert.Equal("Ce plan remplace l'ancien plan (v2).\nCe plan reprend Printemps 2027 de la v5 ; la v5 ne sera plus suivie.", PrevPeriodRules.ReplacesText(Replaces("""
            [ { "planId": 4, "version": 2, "scope": "free" }, { "planId": 14, "version": 5, "scope": "periods", "takes": [ { "id": 10, "name": "Printemps 2027" } ], "keeps": null } ]
            """)));
        Assert.Equal(string.Empty, PrevPeriodRules.ReplacesText(Replaces("[]")));
        Assert.Equal(string.Empty, PrevPeriodRules.ReplacesText(null));
    }

    [Fact]
    public void Scenario_PeriodsVsLastYearAndReplaces_ReadFromTheSimulation_ConfirmSaysWhatIsReplaced()
    {
        var scenario = JsonConvert.DeserializeObject<PrevScenario>("""
            { "key": "medium", "inputs": { "periods": { "fromId": 9, "toId": 10 } },
              "simulation": { "from": "2026-12-13", "to": "2027-05-31", "months": [], "caveats": [], "previewHash": "h",
                "periods": [ { "id": 9, "name": "Hiver 2026-2027" }, { "id": 10, "name": "Printemps 2027" } ],
                "replaces": [ { "planId": 12, "version": 3, "scope": "periods", "takes": [ { "id": 9, "name": "Hiver 2026-2027" } ], "keeps": [ { "id": 11, "name": "Été 2027" } ] } ],
                "vsLastYear": { "ratio": 1.23, "text": "environ 23 % de plus que l'an dernier", "shown": true, "reason": null } } }
            """)!;

        Assert.Equal("Hiver 2026-2027 et Printemps 2027", scenario.PeriodsText);
        Assert.Equal("environ 23 % de plus que l'an dernier", scenario.VsLastYearText);
        Assert.True(scenario.HasReplaces);
        var confirm = PrevProposalRules.ConfirmText(scenario);
        Assert.Contains("(Hiver 2026-2027 et Printemps 2027)", confirm);
        Assert.Contains("Ce plan reprend Hiver 2026-2027 de la v3 ; la v3 reste suivie pour Été 2027.", confirm);
    }

    [Fact]
    public void Scenario_FreePlanSimulation_NoPeriodsNoReplacesNoComparison()
    {
        var scenario = JsonConvert.DeserializeObject<PrevScenario>("""
            { "key": "medium", "simulation": { "from": "2026-12-13", "to": "2027-03-12", "months": [], "periods": null,
              "vsLastYear": { "ratio": null, "text": null, "shown": false, "reason": "LAST_YEAR_TOO_SMALL" } } }
            """)!;

        Assert.False(scenario.HasPeriods);
        Assert.False(scenario.HasReplaces);
        Assert.False(scenario.HasVsLastYear);
        Assert.DoesNotContain("reprend", PrevProposalRules.ConfirmText(scenario));
    }

    [Fact]
    public void VsLastYear_TextOnlyWhenShown_NeverComputed()
    {
        Assert.Equal("environ 23 % de plus", new PrevVsLastYear { ratio = 1.23, text = " environ 23 % de plus ", shown = true }.ShownText);
        Assert.Null(new PrevVsLastYear { ratio = 3.5, text = "à ne pas montrer", shown = false }.ShownText);
        Assert.Null(new PrevVsLastYear { ratio = 3.5, text = null, shown = true }.ShownText);
    }

    // --- Refus des périodes ---

    [Theory]
    [InlineData("""{ "code": "VALIDATION_FAILED", "fields": { "periods": "NOT_CONSECUTIVE" } }""", "VALIDATION_FAILED", "Les périodes doivent se suivre, sans trou.")]
    [InlineData("""{ "code": "VALIDATION_FAILED", "fields": { "periods": "TOO_MANY" } }""", "VALIDATION_FAILED", "Trop de périodes : un plan en couvre au plus 4 (2 en semestres).")]
    [InlineData("""{ "periods": "TOO_LONG" }""", "UnprocessableEntity", "La plage dépasse 12 mois : choisissez une période de fin plus proche.")]
    [InlineData("""{ "fields": { "periods": "INVALID_ID" } }""", "VALIDATION_FAILED", "Une des périodes choisies n'est pas valide : rechoisissez-les.")]
    [InlineData("""{ "fields": { "periods": "REQUIRED" } }""", "VALIDATION_FAILED", "Choisissez au moins une période.")]
    [InlineData("""{ "fields": { "months": "NOT_WITH_PERIODS" } }""", "VALIDATION_FAILED", "La demande mélangeait des mois et des périodes : rechoisissez les périodes, puis recommencez.")]
    [InlineData("""{ "fields": { "periodId": "INVALID_ID" } }""", "VALIDATION_FAILED", "Cette période n'est pas valide.")]
    [InlineData("""{ "code": "PERIOD_NOT_FOUND" }""", "PERIOD_NOT_FOUND", "Cette période n'existe plus : rechoisissez les périodes.")]
    [InlineData("""{ "code": "PERIOD_CLOSED" }""", "PERIOD_CLOSED", "Une des périodes est clôturée : elle ne se planifie plus.")]
    [InlineData("""{ "code": "PERIOD_ENDED" }""", "PERIOD_ENDED", "Cette période est terminée : choisissez une période en cours ou à venir.")]
    public void PeriodRefusals_FieldOrCode_InClearText(string body, string code, string expected)
    {
        Assert.Equal(expected, PrevPeriodRules.RefusalText(JObject.Parse(body), code));
        Assert.Equal(expected, PrevProposalRules.RefusalText(code, JObject.Parse(body)));
    }

    [Fact]
    public void PeriodRefusals_OtherCodes_FollowTheUsualCircuit()
    {
        Assert.Null(PrevPeriodRules.RefusalText(JObject.Parse("""{ "fields": { "amount": "REQUIRED" } }"""), "VALIDATION_FAILED"));
        Assert.Null(PrevPeriodRules.RefusalText(null, "SOMETHING"));
        Assert.Contains("épuisés", PrevProposalRules.RefusalText("AI_CREDITS_EXHAUSTED", null));
    }

    // --- Plan servi : en-tête, périodes (lot LISIBILITÉ F) ---

    [Fact]
    public void PlanServed_HeaderAndPeriodCards_InClearText()
    {
        var plan = JsonConvert.DeserializeObject<PrevCurrentPlan>(PeriodsPlanJson)!;

        Assert.Equal("Plan n° 3, validé le 10/12/2026", Plain(PrevPeriodRules.PlanTitle(plan)));
        Assert.Equal("Du 13/12/2026 au 31/08/2027 · c'est le plan que l'appli suit en ce moment", PrevPeriodRules.PlanSubtitle(plan));
        Assert.Equal(string.Empty, PrevPeriodRules.PlanScopeText(plan));

        var rows = PrevPeriodRules.PeriodRows(plan, "EUR");
        Assert.Equal(["Hiver 2026-2027", "Printemps 2027", "Été 2027"], rows.Select(row => row.Title));
        Assert.Equal("01/12/2026 au 28/02/2027", rows[0].DatesText);
        Assert.Equal("Suivie par ce plan", rows[0].StatusText);
        Assert.True(rows[0].IsFollowed);
        Assert.Equal(PrevRules.ColorOf("green"), rows[0].StatusColor);
        Assert.Equal("Achats de stock prévus : 1 000,00 €\nPublicité prévue : 500,00 €", Plain(rows[0].BudgetText));
        Assert.Equal("Période en cours : ce qui est déjà dépensé, plus ce que le plan prévoit jusqu'à la fin.", rows[0].CurrentText);
        Assert.False(rows[0].HasNote);

        Assert.Equal("Prévue par le plan n° 5", Plain(rows[1].StatusText));
        Assert.False(rows[1].IsFollowed);
        Assert.Equal(PrevRules.ColorOf(null), rows[1].StatusColor);
        Assert.Equal(string.Empty, rows[1].BudgetText);
        Assert.False(rows[1].HasCurrentText);

        Assert.Equal("Autres dépenses prévues : 50,00 €", Plain(rows[2].BudgetText.Split('\n')[^1]));
        Assert.False(rows[2].HasCurrentText);
        Assert.Equal(PrevRules.CaveatText("EARLIER_PERIOD_REPLANNED"), rows[2].NoteText);
        Assert.DoesNotContain("@", string.Join(" ", rows.Select(row => row.Title + row.StatusText + row.NoteText)));
    }

    [Fact]
    public void PlanServed_FreeScope_NoValidationDate_StillReadable()
    {
        var plan = JsonConvert.DeserializeObject<PrevCurrentPlan>("""
            { "id": 4, "version": 2, "from": "2026-11-01", "to": "2027-01-31", "followed": false, "scope": "free", "periods": [] }
            """)!;

        Assert.Equal("Plan n° 2", Plain(PrevPeriodRules.PlanTitle(plan)));
        Assert.Equal("Du 01/11/2026 au 31/01/2027 · remplacé par un plan plus récent", PrevPeriodRules.PlanSubtitle(plan));
        Assert.Equal("Ancien plan en mois, fait avant le choix par périodes.", PrevPeriodRules.PlanScopeText(plan));
        Assert.Empty(PrevPeriodRules.PeriodRows(plan, "EUR"));
    }

    [Fact]
    public void PlanServed_NoVersionNoDates_NeverAnEmptyHeader()
    {
        var plan = new PrevCurrentPlan();

        Assert.Equal("Plan en cours", PrevPeriodRules.PlanTitle(plan));
        Assert.Equal("C'est le plan que l'appli suit en ce moment", PrevPeriodRules.PlanSubtitle(plan));
    }

    [Theory]
    [InlineData(14, 4, "Prévue par le plan n° 4")]
    [InlineData(14, 0, "Prévue par un plan plus récent")]
    [InlineData(0, 0, "N'est plus suivie par ce plan")]
    public void PeriodPill_ReplacedPeriod_SaysWhichPlanNowPlansIt(int planId, int version, string expected)
    {
        var period = new PrevPlanPeriod { followed = false, replacedBy = planId > 0 ? new PrevPlanVersionRef { planId = planId, version = version } : null };

        Assert.Equal(expected, Plain(PrevPeriodRules.PeriodStatusText(period)));
    }

    // --- Mois du plan : une carte par mois (lot LISIBILITÉ F) ---

    [Fact]
    public void Months_SortedByDate_CardsWithActualToDateAndGapInWords()
    {
        var months = JsonConvert.DeserializeObject<PrevPlanMonths>(MonthsJson)!;
        var plan = JsonConvert.DeserializeObject<PrevCurrentPlan>(PeriodsPlanJson)!;

        var rows = PrevPeriodRules.MonthRows(months, plan, "EUR");

        Assert.Equal(3, rows.Count);
        var december = rows[0];
        Assert.Equal("Décembre 2026", december.Title);
        Assert.Equal("Hiver 2026-2027 · plan n° 3", Plain(december.SubTitle));
        Assert.Equal("En cours", december.StateText);
        Assert.Equal(PrevPeriodRules.CurrentBlue, december.StateColor);
        Assert.True(december.HasActual);
        Assert.False(december.HasPlannedText);
        Assert.Equal(["Ventes", "Marge", "Achats"], december.Figures.Select(figure => figure.Label));

        // Prévu à ce jour déduit : réel − écart (120 − (−30) = 150).
        var sales = december.Figures[0];
        Assert.Equal("120,00 €", Plain(sales.ActualText));
        Assert.Equal("Prévu à ce jour : 150,00 € (2 000,00 € pour le mois)", Plain(sales.PlannedText));
        Assert.Equal("30,00 € de moins que prévu", Plain(sales.GapText));
        Assert.False(sales.IsGood);

        var margin = december.Figures[1];
        Assert.Equal("Prévu à ce jour : 55,00 € (1 000,00 € pour le mois)", Plain(margin.PlannedText));
        Assert.Equal("5,00 € de plus que prévu", Plain(margin.GapText));
        Assert.True(margin.IsGood);

        var purchases = december.Figures[2];
        Assert.Equal("0,00 €", Plain(purchases.ActualText));
        Assert.Equal("Comme prévu", purchases.GapText);
        Assert.True(purchases.IsGood);

        Assert.Equal("environ 23 % de plus que l'an dernier", december.VsLastYearText);
        Assert.Equal("Le plan couvre 19 jours sur 31 ce mois-ci", december.NoteText);

        Assert.Equal("Mars 2027", rows[1].Title);
        Assert.Equal("Printemps 2027 · plan n° 5", Plain(rows[1].SubTitle));
        Assert.Equal("À venir", rows[1].StateText);
        Assert.False(rows[1].HasActual);
        Assert.Empty(rows[1].Figures);
        Assert.Equal("Prévu : ventes 3 000,00 € · marge 1 500,00 € · achats 500,00 €", Plain(rows[1].PlannedText));
        Assert.False(rows[1].HasVsLastYear);
        Assert.False(rows[1].HasNote);

        Assert.Equal("Prévu : ventes 2 500,00 €", Plain(rows[2].PlannedText));
        Assert.Equal(PrevRules.CaveatText("EARLIER_PERIOD_REPLANNED"), rows[2].NoteText);
    }

    [Fact]
    public void Months_ClippedFreePlan_OnePlan_NoPlanNumber()
    {
        var months = JsonConvert.DeserializeObject<PrevPlanMonths>("""
            { "plans": [ { "id": 4, "version": 2, "scope": "free" } ],
              "months": [ { "version": 2, "scope": "free", "index": 3, "from": "2027-01-01", "to": "2027-01-31", "clipped": true, "state": "future", "planned": { "sales": 1000 } } ] }
            """)!;

        var row = Assert.Single(PrevPeriodRules.MonthRows(months, null, "EUR"));
        Assert.Equal("Mois raccourci aux dates de la période", row.NoteText);
        Assert.Equal(string.Empty, row.SubTitle);
        Assert.Empty(PrevPeriodRules.MonthRows(null, null, "EUR"));
    }

    [Fact]
    public void Months_OldWordsAreGone()
    {
        var rows = PrevPeriodRules.MonthRows(JsonConvert.DeserializeObject<PrevPlanMonths>(MonthsJson)!, null, "EUR");
        var plan = JsonConvert.DeserializeObject<PrevCurrentPlan>(PeriodsPlanJson)!;
        var all = string.Join("\n", rows.SelectMany(row => new[] { row.Title, row.SubTitle, row.PlannedText, row.NoteText, row.VsLastYearText }
                .Concat(row.Figures.SelectMany(figure => new[] { figure.PlannedText, figure.GapText }))))
            + string.Join("\n", PrevPeriodRules.PeriodRows(plan, "EUR").Select(row => row.StatusText + row.CurrentText))
            + PrevPeriodRules.PlanTitle(plan) + PrevPeriodRules.PlanSubtitle(plan);

        foreach (var word in new[] { "Plan v", "Version ", "Mois coupé", "rogné", "Reprise par", "écart", "réel déjà engagé", "· suivi" })
            Assert.DoesNotContain(word, all);
    }

    [Fact]
    public void LastPlannedDay_TheLatestOfThePlanAndItsMonths()
    {
        var months = JsonConvert.DeserializeObject<PrevPlanMonths>(MonthsJson)!;
        var plan = new PrevCurrentPlan { from = "2026-12-13", to = "2027-02-28" };

        Assert.Equal("2027-06-30", PrevPeriodRules.LastPlannedDay(plan, months));
        Assert.Equal("2027-02-28", PrevPeriodRules.LastPlannedDay(plan, null));
        Assert.Null(PrevPeriodRules.LastPlannedDay(null, null));
    }

    [Theory]
    [InlineData(12000L, "+120,00 €")]
    [InlineData(-8000L, "−80,00 €")]
    [InlineData(0L, "0,00 €")]
    public void Signed_WritesTheSign(long cents, string expected)
    {
        Assert.Equal(expected, Plain(PrevPeriodRules.Signed(cents, "EUR")));
    }

    // --- Puis-je dépenser ? : impacts tels quels, verdict neuf ---

    [Fact]
    public void Impacts_ShownAsServed_InOrder_UnknownKindLeftOut()
    {
        var impacts = JsonConvert.DeserializeObject<List<PrevSpendImpact>>(ImpactsJson)!;

        var rows = PrevPeriodRules.ImpactRows(impacts, "EUR");

        Assert.Equal(["Publicité · Hiver 2026-2027", "Budget global · Hiver 2026-2027", "Résultat du plan", "Trésorerie la plus basse"], rows.Select(row => row.Title));
        Assert.Equal([true, false, true, false], rows.Select(row => row.Highlight));
        Assert.Equal("! À regarder", rows[0].HighlightText);
        Assert.Equal(string.Empty, rows[1].HighlightText);
        Assert.Equal(
            ["Budget : 500,00 €", "Déjà fait : 200,00 €", "À venir saisi : 50,00 €", "À venir du plan : 100,00 €", "Cette dépense : 300,00 €", "Dépassement : 150,00 €"],
            rows[0].Lines.Select(Plain));
        Assert.Equal("Reste : 1 100,00 €", Plain(rows[1].Lines[^1]));
        Assert.Equal(["Avant 120,00 € → après -30,00 €", "Point mort : 0,00 €", "Sous le point mort"], rows[2].Lines.Select(Plain));
        Assert.Equal(["Plus bas avant 900,00 € → après 600,00 €", "Le 15/01/2027", "Seuil d'alerte : 500,00 €"], rows[3].Lines.Select(Plain));
    }

    [Fact]
    public void Impacts_AbsentValuesAreNotWritten_LabelFallsBackToTheKind()
    {
        var rows = PrevPeriodRules.ImpactRows(new[]
        {
            new PrevSpendImpact { kind = "category", category = "trip", budget = 1000 },
            new PrevSpendImpact { kind = "treasury", before = 500, after = 200, below = true },
        }, "EUR");

        Assert.Equal("Voyage d'achat", rows[0].Title);
        Assert.Equal(["Budget : 10,00 €"], rows[0].Lines.Select(Plain));
        Assert.Equal("Trésorerie la plus basse", rows[1].Title);
        Assert.Equal(["Plus bas avant 5,00 € → après 2,00 €", "Sous le seuil d'alerte"], rows[1].Lines.Select(Plain));
        Assert.Empty(PrevPeriodRules.ImpactRows(null, "EUR"));
    }

    [Fact]
    public void Spend_NewVerdict_PossibleButBelowBreakEven_Warned()
    {
        var result = JsonConvert.DeserializeObject<PrevSpendResult>("""
            { "verdict": "affordable_unprofitable", "before": { "treasuryLowest": 90000, "treasuryLowestDate": "2027-01-15" }, "impacts": [] }
            """)!;

        Assert.Equal("affordable_unprofitable", result.Verdict);
        Assert.Equal("Possible, mais vous passez sous le point mort.", PrevRules.VerdictText(result.Verdict));
        Assert.Equal("!", PrevRules.VerdictSymbol(result.Verdict));
        Assert.Equal(PrevRules.ColorOf("orange"), PrevRules.VerdictColor(result.Verdict));
        Assert.Equal("2027-01-15", result.before!.treasuryLowestDate);
    }

    // --- Aujourd'hui compris ---

    [Fact]
    public void Window_DayIndexGivesTheLabel_NotElapsedDays()
    {
        var window = JsonConvert.DeserializeObject<PrevWindow>("""{ "from": "2026-12-01", "to": "2027-02-28", "days": 90, "elapsedDays": 12, "dayIndex": 13, "todayShare": 0.5 }""")!;

        Assert.Equal("Jour 13 du plan sur 90", window.DayText);
        Assert.Equal(0.5, window.todayShare);
        Assert.Equal(string.Empty, JsonConvert.DeserializeObject<PrevWindow>("""{ "days": 90, "elapsedDays": 12 }""")!.DayText);
        Assert.Equal("Jour 0 du plan sur 90", JsonConvert.DeserializeObject<PrevWindow>("""{ "days": 90, "dayIndex": 0, "todayShare": null }""")!.DayText);
    }

    // --- Codes neufs ---

    [Theory]
    [InlineData("EARLIER_PERIOD_REPLANNED")]
    [InlineData("ITEMS_AFTER_END")]
    [InlineData("PERIOD_HAS_OWN_PLAN")]
    [InlineData("NO_LAST_YEAR")]
    [InlineData("LAST_YEAR_TOO_SMALL")]
    public void NewCaveats_AreTranslated_NeverShownRaw(string code)
    {
        var text = PrevRules.CaveatText(code);

        Assert.NotEqual(PrevRules.CaveatText("INCONNU"), text);
        Assert.DoesNotContain(code, text);
    }

    [Fact]
    public void NotStarted_IsAReason_InClearText()
    {
        Assert.Contains("pas encore commencé", PrevRules.ReasonText("NOT_STARTED"));
        Assert.NotEqual(PrevRules.ReasonText("INCONNU"), PrevRules.ReasonText("NOT_STARTED"));
    }

    [Fact]
    public void ItemsAfterEnd_IsShownOnTheScenarios()
    {
        var response = JsonConvert.DeserializeObject<PrevProposalResponse>("""
            { "scenarios": [ { "key": "strong", "simulation": { "months": [], "caveats": ["ITEMS_AFTER_END", "ESTIMATES"] } } ] }
            """)!;

        Assert.Equal([PrevRules.CaveatText("ITEMS_AFTER_END")], PrevProposalRules.Caveats(response));
    }

    [Fact]
    public void Skipped_ClosedAndOwnPlan_AreToldApart()
    {
        var skipped = new List<PrevSkippedPeriod>
        {
            new() { periodId = 9, reason = "PERIOD_CLOSED" },
            new() { periodId = 11, reason = "PERIOD_HAS_OWN_PLAN" },
            new() { periodId = 12, reason = "PERIOD_HAS_OWN_PLAN" },
        };

        Assert.Equal("1 période déjà clôturée n'a pas été touchée. 2 périodes gardent leur propre plan.", PrevProposalRules.SkippedText(skipped));
        Assert.Equal("1 période garde son propre plan.", PrevProposalRules.SkippedText(skipped.Skip(2).ToList()));
        Assert.Equal(string.Empty, PrevProposalRules.SkippedText(new List<PrevSkippedPeriod>()));
    }

    [Fact]
    public void Glossary_HasThePeriodTerm_UsedByTheChoice()
    {
        Assert.NotNull(Glossaire.Find("periode"));
    }
}
