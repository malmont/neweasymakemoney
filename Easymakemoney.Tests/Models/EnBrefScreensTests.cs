using System.Globalization;
using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Services;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Lists;
using Easymakemoney.ViewModels.Statistiques;
using Microsoft.Maui.Controls.Shapes;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;
using static Easymakemoney.Tests.Models.TileScreensTests;

namespace Easymakemoney.Tests.Models;

/// <summary>
/// « En bref » sur les autres écrans (lot E) : clé « summary » au premier niveau des réponses de la trésorerie, de l'année, des
/// statistiques, de la rentabilité d'une campagne, des impôts et taxes et des feuilles d'heures. Lue avec tolérance (présente, null,
/// absente, cassée), sans toucher au reste de la réponse ; exposée par chaque écran ; paramètre locale sur les deux routes qui
/// ne l'envoyaient pas.
/// </summary>
[Collection("SiteCurrency")]
public class EnBrefScreensTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public EnBrefScreensTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-CA");
        SiteCurrency.Reset();
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    public const string SummaryJson = """
    {
      "tone": "bad",
      "sentences": [
        { "key": "balance", "tone": "good", "text": "Solde saisi : 8 200 $ au 14 déc." },
        { "key": "low_point", "tone": "bad", "text": "Point bas prévu : -350 $ le 28 déc." },
        { "key": "reconciliation", "tone": "watch", "text": "2 écarts non justifiés." }
      ]
    }
    """;

    /// <summary>Chaque réponse typée : son corps sans « summary », sa lecture comme HttpService, et un champ témoin du reste.</summary>
    private static readonly Dictionary<string, (string Body, Func<string, object> Read, Func<object, PrevSummary?> Summary, Func<object, bool> RestKept)> Responses = new()
    {
        ["tresorerie"] = ("""
            "status": "warning", "currency": "CAD"
            """,
            json => JsonConvert.DeserializeObject<TreasuryOverview>(json)!,
            value => ((TreasuryOverview)value).summary,
            value => ((TreasuryOverview)value).status == "warning"),
        ["annee"] = ("""
            "year": 2026, "status": "in_progress"
            """,
            json => JsonConvert.DeserializeObject<YearStatistics>(json)!,
            value => ((YearStatistics)value).summary,
            value => ((YearStatistics)value).year == 2026),
        ["statistiques"] = ("""
            "source": "pos", "currency": "CAD"
            """,
            json => JsonConvert.DeserializeObject<UnifiedStatistics>(json)!,
            value => ((UnifiedStatistics)value).summary,
            value => ((UnifiedStatistics)value).source == "pos"),
        ["rentabilite"] = ("""
            "campaign": { "id": 7, "name": "Hiver" }, "netGain": 1200
            """,
            json => JsonConvert.DeserializeObject<CampaignProfitability>(json)!,
            value => ((CampaignProfitability)value).summary,
            value => ((CampaignProfitability)value).netGain == 1200),
        ["impots"] = ("""
            "notice": "Estimations.", "currency": "CAD"
            """,
            json => TaxesBoardTests.Read(json),
            value => ((TaxesBoard)value).summary,
            value => ((TaxesBoard)value).notice == "Estimations."),
        ["feuilles"] = ("""
            "from": "2026-12-07", "to": "2026-12-13", "members": [ { "memberId": 3, "firstName": "Léa" } ]
            """,
            json => TeamTimesheets.Read(TeamJson.Parse(json).Root),
            value => ((TeamTimesheets)value).Summary,
            value => ((TeamTimesheets)value).Members.Count == 1 && ((TeamTimesheets)value).From == new DateTime(2026, 12, 7)),
    };

    public static TheoryData<string> Screens => new(Responses.Keys);

    public static readonly string[] BrokenForms =
    {
        "\"En bref\"",
        "12",
        "[1, 2]",
        "true",
        """{ "tone": "good" }""",
        """{ "tone": "good", "sentences": null }""",
        """{ "tone": "good", "sentences": "Solde : ok." }""",
        """{ "tone": "good", "sentences": { "key": "balance", "text": "Solde : ok." } }""",
    };

    public static TheoryData<string, string> ScreensAndBrokenForms()
    {
        var data = new TheoryData<string, string>();
        foreach (var screen in Responses.Keys)
            foreach (var form in BrokenForms)
                data.Add(screen, form);
        return data;
    }

    private static object Read(string screen, string? summary)
    {
        var response = Responses[screen];
        var json = summary == null ? $"{{ {response.Body} }}" : $"{{ {response.Body}, \"summary\": {summary} }}";
        return response.Read(json);
    }

    // --- Lecture de chaque réponse ---

    [Theory]
    [MemberData(nameof(Screens))]
    public void Response_SummaryPresent_IsRead_AsServed(string screen)
    {
        var value = Read(screen, SummaryJson);
        var summary = Responses[screen].Summary(value)!;

        Assert.Equal("bad", summary.Tone);
        Assert.Equal(["balance", "low_point", "reconciliation"], summary.Sentences.Select(sentence => sentence.Key));
        Assert.Equal(["good", "bad", "watch"], summary.Sentences.Select(sentence => sentence.Tone));
        Assert.Equal("Point bas prévu : -350 $ le 28 déc.", summary.Sentences[1].Text);
        Assert.True(SummaryRules.IsShown(summary));
        Assert.True(Responses[screen].RestKept(value));
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void Response_SummaryNull_GivesNull_RestKept(string screen)
    {
        var value = Read(screen, "null");

        Assert.Null(Responses[screen].Summary(value));
        Assert.True(Responses[screen].RestKept(value));
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void Response_SummaryAbsent_GivesNull_RestKept(string screen)
    {
        var value = Read(screen, null);

        Assert.Null(Responses[screen].Summary(value));
        Assert.True(Responses[screen].RestKept(value));
    }

    [Theory]
    [MemberData(nameof(ScreensAndBrokenForms))]
    public void Response_SummaryBroken_NothingShown_RestKept(string screen, string summary)
    {
        var value = Read(screen, summary);

        Assert.False(SummaryRules.IsShown(Responses[screen].Summary(value)));
        Assert.True(Responses[screen].RestKept(value));
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void Response_EmptySentences_NothingShown(string screen)
    {
        var value = Read(screen, """{ "tone": "good", "sentences": [] }""");

        Assert.False(SummaryRules.IsShown(Responses[screen].Summary(value)));
    }

    [Fact]
    public void Timesheets_NotAnObject_NoSummary()
    {
        Assert.Null(TeamTimesheets.Read(null).Summary);
        Assert.Null(TeamTimesheets.Read(new JArray()).Summary);
    }

    // --- Icônes ajoutées ---

    [Theory]
    [InlineData("revenue")]
    [InlineData("result")]
    [InlineData("margin")]
    [InlineData("gain")]
    [InlineData("balance")]
    [InlineData("low_point")]
    [InlineData("hours")]
    [InlineData("late")]
    [InlineData("tax")]
    [InlineData("due")]
    public void Icon_NewSimpleKeys_HaveAReadableIcon(string key)
    {
        Assert.True(SummaryRules.IsKnownKey(key));
        Assert.NotEqual(SummaryRules.NeutralIcon, SummaryRules.Icon(key));
        Assert.NotNull(new PathGeometryConverter().ConvertFromInvariantString(SummaryRules.Icon(key)));
    }

    [Theory]
    [InlineData("reconciliation")]
    [InlineData("blocking")]
    [InlineData("warnings")]
    [InlineData("projection")]
    [InlineData("break_even")]
    [InlineData("returns")]
    [InlineData("window")]
    [InlineData("absences")]
    [InlineData("gross")]
    [InlineData("employer_cost")]
    public void Icon_OtherNewKeys_KeepTheNeutralIcon(string key)
    {
        Assert.Equal(SummaryRules.NeutralIcon, SummaryRules.Icon(key));
    }

    // --- Paramètre locale ---

    [Fact]
    public async Task Locale_CampaignProfitability_AsksForFrench()
    {
        var http = new FakeHttpService();

        await new CampaignService(http).GetProfitabilityAsync(7);

        Assert.Equal("gestion/campagnes/7/rentabilite?locale=fr", Assert.Single(http.RequestedUrls));
    }

    [Fact]
    public async Task Locale_Timesheets_AsksForFrench()
    {
        var http = new FakeHttpService { ResultToReturn = TeamJson.Parse("{}") };

        await new TeamScheduleService(http).GetTimesheetsAsync(new DateTime(2026, 12, 7));

        Assert.Equal("site/equipe/feuilles?du=2026-12-07&au=2026-12-13&locale=fr", Assert.Single(http.RequestedUrls));
    }

    [Fact]
    public async Task Locale_OtherScreens_AlreadyAskForFrench()
    {
        var http = new FakeHttpService();
        await new TreasuryService(http).GetOverviewAsync(90);
        await new TaxService(http).GetTaxesBoardAsync();

        Assert.Equal(new[] { "gestion/tresorerie?days=90&locale=fr", "gestion/taux/impots-et-taxes?locale=fr" }, http.RequestedUrls);
        Assert.Equal("gestion/statistiques/annee?locale=fr", YearStatisticsService.YearUrl(null, null));
        Assert.Contains("locale=fr", new StatsQuery("month").Url("fr"));
    }

    // --- Écrans : la clé est lue dans la réponse déjà chargée, sans appel de plus ---

    private static T Typed<T>(string body, string? summary) =>
        JsonConvert.DeserializeObject<T>(summary == null ? $"{{ {body} }}" : $"{{ {body}, \"summary\": {summary} }}")!;

    [Fact]
    public async Task Treasury_ShowsTheSummaryOfTheOverview()
    {
        var treasury = new FakeTreasuryService { Overview = Typed<TreasuryOverview>("\"currency\": \"CAD\"", SummaryJson) };
        var vm = new TreasuryViewModel(treasury, new FakeDialogService());

        await vm.LoadAsync();

        Assert.Equal(3, vm.Overview!.summary!.Sentences.Count);
    }

    [Fact]
    public async Task Treasury_WithoutSummary_NothingShown()
    {
        var vm = new TreasuryViewModel(new FakeTreasuryService(), new FakeDialogService());

        await vm.LoadAsync();

        Assert.True(vm.HasOverview);
        Assert.Null(vm.Overview!.summary);
    }

    [Fact]
    public async Task Year_ShowsTheSummary_OneRequest()
    {
        var service = new FakeYearStatisticsService { ResultToReturn = Typed<YearStatistics>("\"year\": 2026, \"currency\": \"CAD\"", SummaryJson) };
        var vm = new YearStatisticsViewModel(service, new FakeDialogService());

        await vm.InitializeAsync();

        Assert.Equal("bad", vm.Data!.summary!.Tone);
        Assert.Single(service.RequestedUrls);
    }

    [Fact]
    public async Task Statistics_ShowsTheSummary_ThenNothingWhenTheNextResponseHasNone()
    {
        var service = new FakeUnifiedStatisticsService { ResultToReturn = Typed<UnifiedStatistics>("\"currency\": \"CAD\"", SummaryJson) };
        var vm = new StatistiquesViewModel(service, new FakeListCollectionService(), new FakeDialogService());

        await vm.LoadAsync();
        Assert.Equal(3, vm.Summary!.Sentences.Count);
        Assert.Single(service.RequestedUrls);

        service.ResultToReturn = Typed<UnifiedStatistics>("\"currency\": \"CAD\"", "null");
        await vm.LoadAsync();
        Assert.Null(vm.Summary);
    }

    [Fact]
    public async Task Campaign_ShowsTheSummaryOfTheProfitability()
    {
        var service = new FakeCampaignService
        {
            CampaignResult = new Campaign { id = 7, name = "Hiver" },
            ProfitabilityResult = Typed<CampaignProfitability>("\"campaign\": { \"id\": 7 }, \"currency\": \"CAD\"", SummaryJson),
        };
        var vm = new CampaignProfitabilityViewModel(service);

        await vm.InitAsync(7);

        Assert.True(vm.IsLoaded);
        Assert.Equal(3, vm.Summary!.Sentences.Count);
        Assert.Equal(new[] { 7 }, service.GetProfitabilityCalls);
    }

    [Fact]
    public async Task Campaign_WithoutSummary_NothingShown()
    {
        var service = new FakeCampaignService
        {
            CampaignResult = new Campaign { id = 7, name = "Hiver" },
            ProfitabilityResult = Typed<CampaignProfitability>("\"campaign\": { \"id\": 7 }, \"currency\": \"CAD\"", null),
        };
        var vm = new CampaignProfitabilityViewModel(service);

        await vm.InitAsync(7);

        Assert.True(vm.IsLoaded);
        Assert.Null(vm.Summary);
    }

    [Fact]
    public async Task Taxes_ShowsTheSummaryOfTheBoard_HiddenOnRefusal()
    {
        var service = new FakeTaxService();
        service.Boards.Enqueue(TaxesBoardTests.Read($$"""{ "currency": "CAD", "summary": {{SummaryJson}} }"""));
        var vm = new TaxesViewModel(service, new FakeDialogService());

        await vm.LoadAsync();
        Assert.Equal(3, vm.Board!.summary!.Sentences.Count);

        service.Error = Api(HttpStatusCode.Forbidden, """{ "code": "MODE_FORBIDDEN" }""");
        await vm.LoadAsync();
        Assert.Null(vm.Board);
    }

    [Fact]
    public async Task Timesheets_ShowsTheSummary_ThenNothingWhenTheNextWeekHasNone()
    {
        var http = new FakeHttpService
        {
            ResultToReturn = TeamJson.Parse($$"""{ "from": "2026-12-07", "to": "2026-12-13", "members": [], "summary": {{SummaryJson}} }"""),
        };
        var vm = new TeamTimesheetsViewModel(new TeamScheduleService(http), new FakeDialogService())
        {
            Today = () => new DateTime(2026, 12, 16),
        };
        vm.SetWeek("2026-12-07");

        await vm.LoadAsync();
        Assert.Equal(3, vm.Summary!.Sentences.Count);
        Assert.Single(http.RequestedUrls);

        http.ResultToReturn = TeamJson.Parse("""{ "from": "2026-11-30", "to": "2026-12-06", "members": [] }""");
        await vm.PreviousWeekCommand.ExecuteAsync(null);
        Assert.Null(vm.Summary);
    }
}
