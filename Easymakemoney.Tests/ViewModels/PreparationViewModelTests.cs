using System.Globalization;
using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Api;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Lists;
using Newtonsoft.Json;
using Xunit;

namespace Easymakemoney.Tests.ViewModels;

/// <summary>« Préparer une période » : raccourci vers les budgets proposés (GET gestion/preparation/raccourci).</summary>
[Collection("SiteCurrency")]
public class PreparationViewModelTests : IDisposable
{
    public const string ShortcutJson = """
    {
      "period": { "id": 12, "periodKey": "2027-T1", "from": "2027-01-01", "to": "2027-03-31" },
      "inputs": { "startDate": "2027-01-01", "months": 3, "salesMethod": "average" },
      "recommended": { "method": "average", "reason": "Trois périodes complètes sont connues." },
      "nouveau": true
    }
    """;

    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private readonly FakePreparationService _service = new();
    private readonly FakePeriodService _periods = new();
    private readonly FakeDialogService _dialog = new();
    private readonly List<(string Route, IDictionary<string, object> Parameters)> _navigations = new();

    public PreparationViewModelTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
        SiteCurrency.Reset();
        _service.ShortcutResult = JsonConvert.DeserializeObject<PreparationShortcut>(ShortcutJson)!;
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    private PreparationViewModel Create(int periodId = 0) => new(_service, _periods, _dialog)
    {
        PeriodId = periodId,
        NavigateWithAsync = (route, parameters) =>
        {
            _navigations.Add((route, parameters));
            return Task.CompletedTask;
        },
    };

    [Fact]
    public void Shortcut_IsReadAsSent_AndBecomesTheProposalInputs()
    {
        var inputs = PreparationRules.ToInputs(_service.ShortcutResult)!;

        Assert.Equal("2027-01-01", inputs.StartDate);
        Assert.Equal(3, inputs.Months);
        Assert.Equal("average", inputs.SalesMethod);
        Assert.Equal("2027-T1 : du 01/01/2027 au 31/03/2027", inputs.PeriodText);
        Assert.Equal("À partir du 01/01/2027 · sur 3 mois · ventes : moyenne des dernières périodes", inputs.SummaryText);
        Assert.Equal("Méthode conseillée : Moyenne des dernières périodes. Trois périodes complètes sont connues.", inputs.RecommendationText);
        Assert.True(inputs.HasRecommendation);
    }

    [Fact]
    public void Shortcut_WithoutStartDateNorRecommendation_StaysReadable()
    {
        var shortcut = JsonConvert.DeserializeObject<PreparationShortcut>("""{ "inputs": { "months": 0, "salesMethod": "pace" } }""")!;

        var inputs = PreparationRules.ToInputs(shortcut)!;

        Assert.Null(inputs.StartDate);
        Assert.Null(inputs.Months);
        Assert.Null(inputs.PeriodText);
        Assert.Equal("ventes : rythme des 30 derniers jours", inputs.SummaryText);
        Assert.False(inputs.HasRecommendation);
        Assert.Null(PreparationRules.ToInputs(new PreparationShortcut()));
    }

    [Theory]
    [InlineData("lastYear", "Même période l'an dernier")]
    [InlineData("average", "Moyenne des dernières périodes")]
    [InlineData("pace", "Rythme des 30 derniers jours")]
    [InlineData("custom", "Mon objectif")]
    [InlineData("demain", "Autre méthode")]
    [InlineData(null, "Non précisée")]
    public void MethodLabel_IsInFrench(string? method, string label)
    {
        Assert.Equal(label, PreparationRules.MethodLabel(method));
    }

    [Theory]
    [InlineData("REQUIRED")]
    [InlineData("INVALID_ID")]
    [InlineData("PERIOD_NOT_FOUND")]
    [InlineData("PERIOD_CLOSED")]
    [InlineData("PERIOD_ENDED")]
    public void Refusals_AreTranslated(string code)
    {
        var text = PreparationRules.RefusalText(code);

        Assert.False(string.IsNullOrWhiteSpace(text));
        Assert.DoesNotContain(code, text);
    }

    [Fact]
    public void ProposeBody_CarriesTheInputs_OnlyWhenThereAreSome()
    {
        Assert.Equal(new Dictionary<string, object> { ["locale"] = "fr" }, PrevProposalRules.ProposeBody(null));

        var body = PrevProposalRules.ProposeBody(PreparationRules.ToInputs(_service.ShortcutResult));

        Assert.Equal("""{"locale":"fr","inputs":{"startDate":"2027-01-01","months":3,"salesMethod":"average"}}""", JsonConvert.SerializeObject(body));
        Assert.Equal("""{"locale":"fr","inputs":{"months":2}}""", JsonConvert.SerializeObject(PrevProposalRules.ProposeBody(new PrevProposalInputs { Months = 2 })));
        Assert.Equal("""{"locale":"fr"}""", JsonConvert.SerializeObject(PrevProposalRules.ProposeBody(new PrevProposalInputs { RecommendedMethod = "pace" })));
    }

    [Fact]
    public async Task Start_WithAPeriod_ReadsTheShortcut_ThenOpensTheProposalsOnce()
    {
        var vm = Create(periodId: 12);

        await vm.StartAsync();
        await vm.StartAsync();

        Assert.Equal([12], _service.ShortcutCalls);
        var (route, parameters) = Assert.Single(_navigations);
        Assert.Equal("PrevProposalsPage", route);
        var inputs = Assert.IsType<PrevProposalInputs>(parameters["Inputs"]);
        Assert.Equal(("2027-01-01", 3, "average"), (inputs.StartDate, inputs.Months, inputs.SalesMethod));
        Assert.True(vm.HasInputs);
        Assert.False(vm.HasRefusal);

        await vm.OpenProposalsCommand.ExecuteAsync(null);
        Assert.Equal(2, _navigations.Count);
    }

    [Fact]
    public async Task Start_WithoutAPeriod_UsesTheCurrentPeriod()
    {
        _periods.CurrentPeriodResult = new ListCollection
        {
            id = 7,
            kind = "period",
            nomCollection = "Hiver",
            photoCollection = "period.png",
            startDateCollection = "2027-01-01T00:00:00Z",
            endDateCollection = "2027-03-31T23:59:59Z"
        };
        var vm = Create();

        await vm.StartAsync();

        Assert.Equal([7], _service.ShortcutCalls);
        Assert.Single(_navigations);
    }

    [Fact]
    public async Task Start_NoCurrentPeriod_ExplainsWithoutCallingTheServer()
    {
        var vm = Create();

        await vm.StartAsync();

        Assert.Empty(_service.ShortcutCalls);
        Assert.Empty(_navigations);
        Assert.True(vm.HasRefusal);
        Assert.Equal(PrevRules.ReasonText("NO_PERIOD"), vm.RefusalText);
    }

    [Theory]
    [InlineData("PERIOD_CLOSED", HttpStatusCode.Conflict)]
    [InlineData("PERIOD_ENDED", HttpStatusCode.Conflict)]
    [InlineData("PERIOD_NOT_FOUND", HttpStatusCode.NotFound)]
    [InlineData("INVALID_ID", HttpStatusCode.UnprocessableEntity)]
    public async Task Start_Refused_ShowsTheFrenchText_AndOpensNothing(string code, HttpStatusCode status)
    {
        _service.ShortcutException = new ApiException(new ApiError { Code = code, Message = code }, status);
        var vm = Create(periodId: 12);

        await vm.StartAsync();

        Assert.Empty(_navigations);
        Assert.Equal(PreparationRules.RefusalText(code), vm.RefusalText);
        Assert.Empty(_dialog.ShownErrors);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Start_OtherError_FollowsTheUsualCircuit()
    {
        _service.ShortcutException = new InvalidOperationException("réseau");
        var vm = Create(periodId: 12);

        await vm.StartAsync();

        Assert.Single(_dialog.ShownErrors);
        Assert.Empty(_navigations);
    }
}
