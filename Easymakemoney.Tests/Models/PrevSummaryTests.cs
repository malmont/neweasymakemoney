using System.Globalization;
using Easymakemoney.Components;
using Easymakemoney.Models;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.UseCase.CollectionCloseUseCase;
using Easymakemoney.UseCase.DashBoardCollectionUseCase;
using Easymakemoney.UseCase.ListCollectionUsecase;
using Easymakemoney.UseCase.PeriodResultUseCase;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Dashboard;
using Easymakemoney.ViewModels.Lists;
using Microsoft.Maui.Controls.Shapes;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>
/// « En bref » : clé « summary » du suivi du plan et du bloc « plan » du tableau de bord ({ tone, sentences: [{ key, tone, text }] }
/// ou null), lue avec tolérance ; couleurs et icônes ; encadré caché sans phrase ; placement dans les deux écrans.
/// </summary>
[Collection("SiteCurrency")]
public class PrevSummaryTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public PrevSummaryTests()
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

    public const string SummaryJson = """
    {
      "tone": "watch",
      "sentences": [
        { "key": "sales", "tone": "good", "text": "Ventes : 12 450 $ à ce jour, 8 % de plus que prévu (11 530 $)." },
        { "key": "purchases", "tone": "watch", "text": "Achats : 376,81 $ au-delà du plan." },
        { "key": "profit", "tone": "none", "text": "Bénéfice après frais fixes attendu en fin de période : 2 300 $ (prévu : 3 000 $)." }
      ]
    }
    """;

    private static PrevSummary? Read(string json) => SummaryRules.Read(JToken.Parse(json));

    // --- Lecture ---

    [Fact]
    public void Read_Complete_KeepsToneKeysAndTextsAsServed()
    {
        var summary = Read(SummaryJson)!;

        Assert.Equal("watch", summary.Tone);
        Assert.Equal(["sales", "purchases", "profit"], summary.Sentences.Select(sentence => sentence.Key));
        Assert.Equal(["good", "watch", "none"], summary.Sentences.Select(sentence => sentence.Tone));
        Assert.Equal("Ventes : 12 450 $ à ce jour, 8 % de plus que prévu (11 530 $).", summary.Sentences[0].Text);
        Assert.Equal("Achats : 376,81 $ au-delà du plan.", summary.Sentences[1].Text);
        Assert.True(SummaryRules.IsShown(summary));
    }

    [Fact]
    public void Read_NullAbsentOrNotAnObject_GivesNull()
    {
        Assert.Null(SummaryRules.Read(null));
        Assert.Null(SummaryRules.Read(JValue.CreateNull()));
        Assert.Null(SummaryRules.Read(new JValue("En bref")));
        Assert.Null(SummaryRules.Read(new JArray()));
        Assert.Null(SummaryRules.Read(JObject.Parse("""{ "plan": { "id": 1 } }""")["summary"]));
    }

    [Theory]
    [InlineData("""{ "tone": "good" }""")]
    [InlineData("""{ "tone": "good", "sentences": null }""")]
    [InlineData("""{ "tone": "good", "sentences": "Ventes : ok." }""")]
    [InlineData("""{ "tone": "good", "sentences": { "key": "sales", "text": "Ventes : ok." } }""")]
    public void Read_BrokenShape_GivesNull(string json)
    {
        Assert.Null(Read(json));
    }

    [Fact]
    public void Read_BadSentences_AreSkipped_UnknownToneBecomesNone()
    {
        var summary = Read("""
        {
          "tone": "excellent",
          "sentences": [
            "Ventes : ok.",
            { "key": "sales", "tone": "good" },
            { "key": "sales", "tone": "good", "text": "   " },
            { "key": "sales", "tone": "good", "text": 12 },
            { "key": 5, "tone": "superb", "text": "Trop tôt pour juger les ventes (jour 3 du plan)." }
          ]
        }
        """)!;

        var sentence = Assert.Single(summary.Sentences);
        Assert.Equal(string.Empty, sentence.Key);
        Assert.Equal("none", sentence.Tone);
        Assert.Equal("Trop tôt pour juger les ventes (jour 3 du plan).", sentence.Text);
        Assert.Equal("none", summary.Tone);
    }

    [Fact]
    public void Read_BlockToneMissing_TakesTheWorstSentence()
    {
        var summary = Read("""
        { "sentences": [
            { "key": "sales", "tone": "good", "text": "a" },
            { "key": "purchases", "tone": "bad", "text": "b" },
            { "key": "profit", "tone": "watch", "text": "c" } ] }
        """)!;

        Assert.Equal("bad", summary.Tone);
        Assert.Equal("watch", SummaryRules.Worst(["good", "watch", "none"]));
        Assert.Equal("good", SummaryRules.Worst(["none", "good"]));
        Assert.Equal("none", SummaryRules.Worst([]));
    }

    [Fact]
    public void Read_BlockToneServed_IsKeptAsIs()
    {
        var summary = Read("""{ "tone": "good", "sentences": [ { "key": "sales", "tone": "bad", "text": "a" } ] }""")!;

        Assert.Equal("good", summary.Tone);
    }

    [Fact]
    public void Read_MoreThanThreeSentences_KeepsTheFirstThree()
    {
        var summary = Read("""
        { "tone": "good", "sentences": [
            { "key": "sales", "tone": "good", "text": "1" },
            { "key": "purchases", "tone": "good", "text": "2" },
            { "key": "profit", "tone": "good", "text": "3" },
            { "key": "trip", "tone": "good", "text": "4" } ] }
        """)!;

        Assert.Equal(["1", "2", "3"], summary.Sentences.Select(sentence => sentence.Text));
    }

    [Fact]
    public void Read_UnknownKey_KeepsTheSentence_WithTheNeutralIcon()
    {
        var summary = Read("""{ "tone": "watch", "sentences": [ { "key": "weather", "tone": "watch", "text": "Météo : pluie." } ] }""")!;

        var sentence = Assert.Single(summary.Sentences);
        Assert.Equal("weather", sentence.Key);
        Assert.Equal("Météo : pluie.", sentence.Text);
        Assert.Equal(SummaryRules.NeutralIcon, sentence.Icon);
        Assert.False(SummaryRules.IsKnownKey("weather"));
    }

    // --- Lecture dans les réponses déjà lues ---

    [Fact]
    public void Typed_Responses_ReadTheSummary_OrNullWhenAbsent()
    {
        var months = JsonConvert.DeserializeObject<PrevPlanMonths>($$"""{ "today": "2026-12-16", "months": [], "summary": {{SummaryJson}} }""")!;
        var plan = JsonConvert.DeserializeObject<PrevCurrentPlan>("""{ "id": 2, "version": 1 }""")!;
        var nullPlan = JsonConvert.DeserializeObject<PrevCurrentPlan>("""{ "id": 2, "version": 1, "summary": null }""")!;

        Assert.Equal(3, months.summary!.Sentences.Count);
        Assert.Null(plan.summary);
        Assert.Null(nullPlan.summary);
    }

    [Theory]
    [InlineData("\"Ventes : ok.\"")]
    [InlineData("12")]
    [InlineData("[1, 2]")]
    [InlineData("""{ "tone": "good", "sentences": 5 }""")]
    public void Typed_Responses_BrokenSummary_GivesNull_WithoutLosingTheRest(string summary)
    {
        var months = JsonConvert.DeserializeObject<PrevPlanMonths>($$"""{ "today": "2026-12-16", "months": [], "summary": {{summary}} }""")!;
        var plan = JsonConvert.DeserializeObject<PrevCurrentPlan>($$"""{ "id": 2, "version": 3, "summary": {{summary}} }""")!;

        Assert.Equal("2026-12-16", months.today);
        Assert.Null(months.summary);
        Assert.Equal(3, plan.version);
        Assert.Null(plan.summary);
    }

    [Fact]
    public void DashboardPlan_BrokenSummary_KeepsTheTracking()
    {
        var plan = PrevDashboardPlanTests.Plan();
        plan["summary"] = new JArray(1, 2);

        var tracking = PrevRules.ReadDashboardPlan(plan);

        Assert.NotNull(tracking);
        Assert.True(tracking!.HasTracking);
        Assert.Null(SummaryRules.Read(plan["summary"]));
    }

    // --- Couleurs et icônes ---

    [Theory]
    [InlineData("good", "#15803D", "#DCFCE7")]
    [InlineData("watch", "#B45309", "#FEF3C7")]
    [InlineData("bad", "#B91C1C", "#FEE2E2")]
    [InlineData("none", "#6B7280", "#F1F5F9")]
    [InlineData("inconnu", "#6B7280", "#F1F5F9")]
    [InlineData(null, "#6B7280", "#F1F5F9")]
    public void Tone_GivesTheColorsOfThePlanBadges(string? tone, string color, string background)
    {
        Assert.Equal(Color.FromArgb(color), SummaryRules.ToneColor(tone));
        Assert.Equal(Color.FromArgb(background), SummaryRules.ToneBackground(tone));
    }

    [Fact]
    public void Tone_SameColorsAsThePlanBadges()
    {
        Assert.Equal(PrevRules.BadgeColor("on_track"), SummaryRules.ToneColor("good"));
        Assert.Equal(PrevRules.BadgeColor("watch"), SummaryRules.ToneColor("watch"));
        Assert.Equal(PrevRules.BadgeColor("off_track"), SummaryRules.ToneColor("bad"));
        Assert.Equal(PrevRules.BadgeColor("none"), SummaryRules.ToneColor("none"));
    }

    [Fact]
    public void Sentence_IconFollowsTheKey_ColorFollowsItsTone_BackgroundFollowsTheBlock()
    {
        var summary = Read(SummaryJson)!;

        Assert.Equal(SummaryRules.Icon("sales"), summary.Sentences[0].Icon);
        Assert.Equal(SummaryRules.ToneColor("good"), summary.Sentences[0].ToneColor);
        Assert.Equal(SummaryRules.ToneColor("watch"), summary.Sentences[1].ToneColor);
        Assert.Equal(SummaryRules.ToneColor("none"), summary.Sentences[2].ToneColor);
        Assert.Equal(SummaryRules.ToneBackground("watch"), summary.Background);
    }

    [Theory]
    [InlineData("sales")]
    [InlineData("purchases")]
    [InlineData("profit")]
    [InlineData("profitability")]
    [InlineData("trip")]
    [InlineData("advertising")]
    [InlineData("other")]
    [InlineData("shipping")]
    public void Icon_KnownKeys_HaveTheirOwnIcon(string key)
    {
        Assert.True(SummaryRules.IsKnownKey(key));
        Assert.NotEqual(SummaryRules.NeutralIcon, SummaryRules.Icon(key));
        Assert.Equal(SummaryRules.Icon(key), SummaryRules.Icon($" {key.ToUpperInvariant()} "));
    }

    [Fact]
    public void Icon_UnknownMissingOrEmptyKey_IsNeutral()
    {
        Assert.Equal(SummaryRules.NeutralIcon, SummaryRules.Icon("weather"));
        Assert.Equal(SummaryRules.NeutralIcon, SummaryRules.Icon(null));
        Assert.Equal(SummaryRules.NeutralIcon, SummaryRules.Icon(string.Empty));
    }

    [Fact]
    public void Icon_AllPathsAreReadable()
    {
        var converter = new PathGeometryConverter();
        foreach (var key in new[] { "sales", "purchases", "profit", "trip", "advertising", "other", "shipping", "weather" })
            Assert.NotNull(converter.ConvertFromInvariantString(SummaryRules.Icon(key)));
    }

    // --- Encadré ---

    [Fact]
    public void Block_HiddenWithoutSummaryOrWithoutSentence()
    {
        Assert.False(SummaryRules.IsShown(null));
        Assert.False(SummaryRules.IsShown(Read("""{ "tone": "good", "sentences": [] }""")));
        Assert.False(SummaryRules.IsShown(Read("""{ "tone": "good", "sentences": [ { "key": "sales", "tone": "good" } ] }""")));
    }

    [Fact]
    public void View_HiddenWithoutSentence_OneLinePerSentence_BackgroundOfTheBlock()
    {
        var view = new EnBrefView();
        Assert.False(view.IsVisible);
        Assert.Equal(0, view.LineCount);

        view.Summary = Read(SummaryJson);
        Assert.True(view.IsVisible);
        Assert.Equal(3, view.LineCount);
        Assert.Equal(SummaryRules.ToneBackground("watch"), view.BackgroundColor);

        view.Summary = Read("""{ "tone": "good", "sentences": [] }""");
        Assert.False(view.IsVisible);
        Assert.Equal(0, view.LineCount);

        view.Summary = null;
        Assert.False(view.IsVisible);
    }

    // --- Placement : tableau de bord de la période et « Mon plan » ---

    private static (DashBoardCollectionViewModel ViewModel, FakeDashBoardCollectionService DashService) Dashboard()
    {
        var dashService = new FakeDashBoardCollectionService();
        var vm = new DashBoardCollectionViewModel(
            new GetDashBoardCollectionUseCase(dashService),
            new GetListCollectionsUseCase(new FakeListCollectionService()),
            null!,
            null!,
            null!,
            new GetCollectionCloseUseCase(new FakeCollectionCloseService()),
            new GetPeriodResultUseCase(new FakePeriodResultService()),
            new PeriodUseCase(new FakePeriodService()),
            new FakeDialogService())
        {
            NavigateAsync = _ => Task.CompletedTask,
        };
        return (vm, dashService);
    }

    private static ListCollection Period() => new()
    {
        id = 8,
        nomCollection = "Novembre 2026",
        photoCollection = "period.png",
        startDateCollection = "2026-11-01T00:00:00Z",
        endDateCollection = "2026-11-30T23:59:59Z",
        kind = "period",
    };

    private static Easymakemoney.Models.DashbordCollection.DashBoardCollection DashboardWithPlan(JToken? plan)
    {
        var dashboard = FakeDashBoardCollectionService.CreateSample();
        dashboard.plan = plan;
        return dashboard;
    }

    [Fact]
    public async Task Dashboard_SummaryOfThePlanBlock_IsShown_TrackingUnchanged()
    {
        var (vm, dashService) = Dashboard();
        var plan = PrevDashboardPlanTests.Plan();
        plan["summary"] = JObject.Parse(SummaryJson);
        dashService.ResultToReturn = DashboardWithPlan(plan);

        await vm.SelectCollectionAsync(Period());

        Assert.Equal(3, vm.PlanSummary!.Sentences.Count);
        Assert.Equal("watch", vm.PlanSummary.Tone);
        Assert.True(vm.PlanFollowUp.HasTracking);
        Assert.Equal("sales", vm.SalesBadge?.Key);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("\"texte\"")]
    [InlineData("""{ "tone": "good", "sentences": [] }""")]
    public async Task Dashboard_SummaryNullAbsentBrokenOrEmpty_NothingShown_TrackingKept(string? summary)
    {
        var (vm, dashService) = Dashboard();
        var plan = PrevDashboardPlanTests.Plan();
        if (summary != null)
            plan["summary"] = JToken.Parse(summary);
        dashService.ResultToReturn = DashboardWithPlan(plan);

        await vm.SelectCollectionAsync(Period());

        Assert.False(SummaryRules.IsShown(vm.PlanSummary));
        Assert.True(vm.PlanFollowUp.HasTracking);
    }

    [Fact]
    public async Task Dashboard_NoPlanBlock_NoSummary()
    {
        var (vm, _) = Dashboard();

        await vm.SelectCollectionAsync(Period());

        Assert.Null(vm.PlanSummary);
    }

    [Fact]
    public async Task MyPlan_SummaryOfTheMonths_IsShown()
    {
        var service = new FakePrevService
        {
            CurrentPlan = new PrevCurrentPlan { id = 1, version = 1, from = "2026-12-03", to = "2027-02-21" },
            PlanMonths = JsonConvert.DeserializeObject<PrevPlanMonths>($$"""{ "today": "2026-12-16", "months": [], "summary": {{SummaryJson}} }"""),
        };
        var vm = new PrevPlanViewModel(service, new FakeDialogService());

        await vm.LoadAsync();

        Assert.Equal(3, vm.Summary!.Sentences.Count);
        Assert.Equal(1, service.MonthsCalls);
    }

    [Fact]
    public async Task MyPlan_SummaryOfTheCurrentPlan_WhenTheMonthsHaveNone()
    {
        var service = new FakePrevService
        {
            CurrentPlan = JsonConvert.DeserializeObject<PrevCurrentPlan>($$"""{ "id": 1, "version": 1, "from": "2026-12-03", "to": "2027-02-21", "summary": {{SummaryJson}} }"""),
            PlanMonths = JsonConvert.DeserializeObject<PrevPlanMonths>("""{ "today": "2026-12-16", "months": [] }"""),
        };
        var vm = new PrevPlanViewModel(service, new FakeDialogService());

        await vm.LoadAsync();

        Assert.Equal("watch", vm.Summary!.Tone);
    }

    [Fact]
    public async Task MyPlan_NoPlanOrNoSummary_NothingShown()
    {
        var withoutPlan = new PrevPlanViewModel(new FakePrevService(), new FakeDialogService());
        await withoutPlan.LoadAsync();
        Assert.Null(withoutPlan.Summary);

        var withoutSummary = new PrevPlanViewModel(
            new FakePrevService { CurrentPlan = new PrevCurrentPlan { id = 1, version = 1 } },
            new FakeDialogService());
        await withoutSummary.LoadAsync();
        Assert.True(withoutSummary.HasPlan);
        Assert.Null(withoutSummary.Summary);
    }
}
