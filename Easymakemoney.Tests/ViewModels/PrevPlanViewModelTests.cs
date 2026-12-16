using System.Globalization;
using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Api;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Tests.Models;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Lists;
using Newtonsoft.Json;
using Xunit;

namespace Easymakemoney.Tests.ViewModels;

/// <summary>« Mon plan » (lot PREV-M, essentiel) : plan suivi en lecture, « Est-ce que je peux dépenser… ? » ; le suivi est dans le tableau de bord.</summary>
[Collection("SiteCurrency")]
public class PrevPlanViewModelTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private readonly FakePrevService _service = new();
    private readonly FakeDialogService _dialog = new();

    public PrevPlanViewModelTests()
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

    private static ApiException Refusal(string code, HttpStatusCode status) =>
        new(new ApiError { Code = code, Message = code }, status);

    private PrevPlanViewModel Create() => new(_service, _dialog) { Today = () => new DateTime(2026, 12, 3) };

    private async Task<PrevPlanViewModel> LoadedWithPlanAsync()
    {
        _service.CurrentPlan = new PrevCurrentPlan { id = 1, version = 1, from = "2026-12-03", to = "2027-02-21" };
        _service.SpendResult = JsonConvert.DeserializeObject<PrevSpendResult>(PrevTests.SpendJson)!;
        var vm = Create();
        await vm.LoadAsync();
        return vm;
    }

    private static void FillSpend(PrevPlanViewModel vm, string amount = "250", int category = 3, DateTime? date = null)
    {
        vm.SpendAmountText = amount;
        vm.SpendCategoryIndex = category;
        vm.SpendDate = date ?? new DateTime(2026, 12, 8);
    }

    [Fact]
    public async Task Load_WithoutPlan_ShowsTheReason_NoSpendForm_NoError()
    {
        var vm = Create();

        await vm.LoadAsync();

        Assert.True(vm.IsLoaded);
        Assert.True(vm.HasNoPlan);
        Assert.Contains("Nouveau plan", vm.NoPlanText);
        Assert.True(vm.SpendNeedsPlan);
        Assert.False(vm.HasPlan);
        Assert.False(vm.ShowSpendForm);
        Assert.Empty(_dialog.ShownErrors);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Load_OldFreePlan_KeepsItsBudgetsByDates_WithoutReadingTheFollowUp()
    {
        _service.CurrentPlan = JsonConvert.DeserializeObject<PrevCurrentPlan>(PrevTests.CurrentPlanJson);
        var vm = Create();

        await vm.LoadAsync();

        Assert.True(vm.HasPlan);
        Assert.False(vm.HasNoPlan);
        Assert.Equal("Plan n°\u00A02, validé le 03/12/2026", vm.PlanText);
        Assert.Equal("Du 25/07/2051 au 22/09/2051 · c'est le plan que l'appli suit en ce moment", vm.PlanSubtitleText);
        Assert.False(vm.HasPlanScope);
        Assert.Equal(2, vm.PlanPeriods.Count);
        Assert.StartsWith("Achats de stock prévus : ", vm.PlanPeriods[0].BudgetText);
        Assert.True(vm.PlanPeriods[0].HasCurrentText);
        Assert.False(vm.PlanPeriods[1].HasCurrentText);
        Assert.True(vm.HasPending);
        Assert.False(vm.SpendNeedsPlan);
        Assert.Contains("13/09/2051", vm.PendingText);
        Assert.True(vm.ShowSpendForm);
        Assert.Equal(1, _service.PlanCalls);
    }

    [Fact]
    public async Task OpenCurrentPeriod_OpensThePeriodDashboard()
    {
        var routes = new List<string>();
        var vm = Create();
        vm.NavigateAsync = route =>
        {
            routes.Add(route);
            return Task.CompletedTask;
        };

        await vm.OpenCurrentPeriodCommand.ExecuteAsync(null);

        Assert.Equal(["DashBoardCollectionPage"], routes);
    }

    [Fact]
    public async Task Load_Failure_ShowsTheError_AndReleasesBusy()
    {
        _service.PlanException = new InvalidOperationException("réseau");
        var vm = Create();

        await vm.LoadAsync();

        Assert.Single(_dialog.ShownErrors);
        Assert.False(vm.IsBusy);
        Assert.False(vm.IsLoaded);
    }

    [Fact]
    public async Task Refresh_ReadsAgain()
    {
        var vm = Create();
        await vm.LoadAsync();

        await vm.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(2, _service.PlanCalls);
    }

    [Fact]
    public async Task CheckSpend_SendsTheContractBody_AndShowsTheServerVerdict()
    {
        var vm = await LoadedWithPlanAsync();
        FillSpend(vm);

        await vm.CheckSpendCommand.ExecuteAsync(null);

        var body = Assert.Single(_service.SpendBodies);
        Assert.Equal(25000L, body["amount"]);
        Assert.Equal("other", body["category"]);
        Assert.Equal("2026-12-08", body["date"]);
        Assert.True(vm.HasSpendResult);
        Assert.Equal(PrevRules.VerdictText("affordable"), vm.VerdictText);
        Assert.Equal("✓", vm.VerdictSymbol);
        Assert.Contains("au-delà du plan", vm.SpendBudgetText);
        Assert.Equal(5, vm.SpendRows.Count);
        Assert.Equal(4, vm.SpendCaveats.Count);
        Assert.False(vm.IsChecking);
    }

    [Fact]
    public async Task CheckSpend_InvalidInput_NothingSent_ErrorsUnderTheFields()
    {
        var vm = await LoadedWithPlanAsync();
        FillSpend(vm, amount: "", category: -1, date: new DateTime(2027, 3, 1));

        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.Empty(_service.SpendBodies);
        Assert.True(vm.HasAmountError);
        Assert.True(vm.HasCategoryError);
        Assert.True(vm.HasDateError);
        Assert.Contains("21/02/2027", vm.DateError);
    }

    [Fact]
    public async Task CheckSpend_ErrorsAreClearedOnTheNextValidTry()
    {
        var vm = await LoadedWithPlanAsync();
        FillSpend(vm, amount: "0");
        await vm.CheckSpendCommand.ExecuteAsync(null);
        Assert.True(vm.HasAmountError);

        FillSpend(vm);
        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.False(vm.HasAmountError);
        Assert.Single(_service.SpendBodies);
    }

    [Fact]
    public async Task CheckSpend_UnknownVerdict_IsNeverGuessed()
    {
        var vm = await LoadedWithPlanAsync();
        _service.SpendResult.verdict = "great";
        FillSpend(vm);

        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.Equal(PrevRules.VerdictText("unknown"), vm.VerdictText);
        Assert.Equal("!", vm.VerdictSymbol);
    }

    [Fact]
    public async Task CheckSpend_Director403_ClosesTheForm_WithoutError()
    {
        var vm = await LoadedWithPlanAsync();
        _service.SpendExceptions.Enqueue(Refusal("MODE_FORBIDDEN", HttpStatusCode.Forbidden));
        FillSpend(vm);

        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.True(vm.IsSpendClosed);
        Assert.False(vm.ShowSpendForm);
        Assert.Empty(_dialog.ShownErrors);
    }

    [Theory]
    [InlineData("AI_NOT_INCLUDED", HttpStatusCode.Forbidden)]
    [InlineData("AI_CREDITS_EXHAUSTED", HttpStatusCode.PaymentRequired)]
    [InlineData("AI_DAILY_LIMIT", (HttpStatusCode)429)]
    [InlineData("TOO_MANY_REQUESTS", (HttpStatusCode)429)]
    public async Task CheckSpend_AiRefusals_AreExplained_FormStaysOpen(string code, HttpStatusCode status)
    {
        var vm = await LoadedWithPlanAsync();
        _service.SpendExceptions.Enqueue(Refusal(code, status));
        FillSpend(vm);

        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.Equal(PrevRules.RefusalText(code), Assert.Single(_dialog.ShownInfos));
        Assert.False(vm.IsSpendClosed);
        Assert.True(vm.ShowSpendForm);
        Assert.Empty(_dialog.ShownErrors);
    }

    [Theory]
    [InlineData("PLAN_OUTDATED", HttpStatusCode.Conflict)]
    [InlineData("NO_PLAN", HttpStatusCode.NotFound)]
    public async Task CheckSpend_PlanChangedOrGone_ExplainsAndReloads(string code, HttpStatusCode status)
    {
        var vm = await LoadedWithPlanAsync();
        _service.SpendExceptions.Enqueue(Refusal(code, status));
        FillSpend(vm);

        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.Equal(PrevRules.RefusalText(code), Assert.Single(_dialog.ShownInfos));
        Assert.Equal(2, _service.PlanCalls);
        Assert.False(vm.HasSpendResult);
    }

    [Fact]
    public async Task CheckSpend_422_FieldsOfTheServer_GoUnderTheFields()
    {
        var vm = await LoadedWithPlanAsync();
        var error = new ApiError { Code = "VALIDATION_FAILED", Message = "Données non valides." };
        error.Errors.Add(new ApiValidationError { Path = "date", Message = "Hors du plan." });
        _service.SpendExceptions.Enqueue(new ApiException(error, HttpStatusCode.UnprocessableEntity));
        FillSpend(vm);

        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.Equal("Hors du plan.", vm.DateError);
        Assert.False(vm.HasAmountError);
        Assert.Empty(_dialog.ShownErrors);
    }

    [Fact]
    public async Task CheckSpend_UncertainOutcome_NoAutomaticRetry_OnlyTheOwnersGesture()
    {
        var vm = await LoadedWithPlanAsync();
        _service.SpendExceptions.Enqueue(ApiException.NoConnection());
        FillSpend(vm);

        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.True(vm.IsUncertain);
        Assert.Single(_service.SpendBodies);
        Assert.False(vm.HasSpendResult);

        await vm.RetrySpendCommand.ExecuteAsync(null);

        Assert.False(vm.IsUncertain);
        Assert.Equal(2, _service.SpendBodies.Count);
        Assert.True(vm.HasSpendResult);
    }

    [Fact]
    public async Task CheckSpend_WhileUncertain_NormalButtonIsHidden_UntilTheSpendChanges()
    {
        var vm = await LoadedWithPlanAsync();
        _service.SpendExceptions.Enqueue(ApiException.NoConnection());
        FillSpend(vm);
        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.False(vm.CanCheckSpend);
        await vm.CheckSpendCommand.ExecuteAsync(null);
        Assert.Single(_service.SpendBodies);

        vm.SpendAmountText = "300";
        Assert.False(vm.IsUncertain);
        Assert.True(vm.CanCheckSpend);
        await vm.CheckSpendCommand.ExecuteAsync(null);
        Assert.Equal(2, _service.SpendBodies.Count);
    }

    [Fact]
    public async Task CheckSpend_OtherError_FollowsTheUsualCircuit()
    {
        var vm = await LoadedWithPlanAsync();
        _service.SpendExceptions.Enqueue(Refusal("SOMETHING_ELSE", HttpStatusCode.InternalServerError));
        FillSpend(vm);

        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.Single(_dialog.ShownErrors);
        Assert.False(vm.IsChecking);
    }

    [Fact]
    public async Task CheckSpend_WithoutPlan_DoesNothing()
    {
        var vm = Create();
        await vm.LoadAsync();
        FillSpend(vm);

        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.Empty(_service.SpendBodies);
    }

    // --- PREV-CLAIR : « Mon plan » en clair, impacts de « Puis-je dépenser ? » ---

    private async Task<PrevPlanViewModel> LoadedWithPeriodsPlanAsync()
    {
        _service.CurrentPlan = JsonConvert.DeserializeObject<PrevCurrentPlan>(PrevClairTests.PeriodsPlanJson);
        _service.PlanMonths = JsonConvert.DeserializeObject<PrevPlanMonths>(PrevClairTests.MonthsJson);
        _service.SpendResult = JsonConvert.DeserializeObject<PrevSpendResult>(PrevTests.SpendJson)!;
        var vm = Create();
        await vm.LoadAsync();
        return vm;
    }

    [Fact]
    public async Task Load_PeriodsPlan_SentenceStatePeriodsAndMonths()
    {
        var vm = await LoadedWithPeriodsPlanAsync();

        Assert.Equal("Plan n°\u00A03, validé le 10/12/2026", vm.PlanText);
        Assert.Equal("Du 13/12/2026 au 31/08/2027 · c'est le plan que l'appli suit en ce moment", vm.PlanSubtitleText);
        Assert.Equal(["Suivie par ce plan", "Prévue par le plan n°\u00A05", "Suivie par ce plan"], vm.PlanPeriods.Select(row => row.StatusText));
        Assert.True(vm.HasMonths);
        Assert.Equal(3, vm.Months.Count);
        Assert.Equal(1, _service.MonthsCalls);
    }

    [Fact]
    public async Task Load_WithoutPlan_MonthsAreNotRead()
    {
        var vm = Create();

        await vm.LoadAsync();

        Assert.Equal(0, _service.MonthsCalls);
        Assert.False(vm.HasMonths);
    }

    [Fact]
    public async Task Load_MonthsRefused_PlanStillShown_NoErrorWindow()
    {
        _service.MonthsException = Refusal("FORBIDDEN", HttpStatusCode.Forbidden);

        var vm = await LoadedWithPeriodsPlanAsync();

        Assert.True(vm.HasPlan);
        Assert.False(vm.HasMonths);
        Assert.Equal(3, vm.PlanPeriods.Count);
        Assert.Empty(_dialog.ShownErrors);
    }

    [Fact]
    public async Task CheckSpend_Impacts_ShownAsServed_OldRowsAndBudgetLineHidden()
    {
        var vm = await LoadedWithPeriodsPlanAsync();
        _service.SpendResult.impacts = JsonConvert.DeserializeObject<List<PrevSpendImpact>>(PrevClairTests.ImpactsJson);
        _service.SpendResult.verdict = "affordable_unprofitable";
        FillSpend(vm, category: 1, date: new DateTime(2026, 12, 20));

        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.True(vm.HasImpacts);
        Assert.False(vm.HasSpendRows);
        Assert.Equal(4, vm.SpendImpacts.Count);
        Assert.Equal("Publicité · Hiver 2026-2027", vm.SpendImpacts[0].Title);
        Assert.True(vm.SpendImpacts[0].Highlight);
        Assert.Empty(vm.SpendRows);
        Assert.Equal(string.Empty, vm.SpendBudgetText);
        Assert.Equal("Possible, mais vous passez sous le point mort.", vm.VerdictText);
    }

    [Fact]
    public async Task CheckSpend_WithoutImpacts_TheBeforeAfterRowsRemain()
    {
        var vm = await LoadedWithPlanAsync();
        FillSpend(vm);

        await vm.CheckSpendCommand.ExecuteAsync(null);

        Assert.False(vm.HasImpacts);
        Assert.True(vm.HasSpendRows);
        Assert.Empty(vm.SpendImpacts);
        Assert.Equal(5, vm.SpendRows.Count);
    }

    [Fact]
    public async Task CheckSpend_DateInALaterPlannedPeriod_IsAccepted_BeyondIsRefused()
    {
        var vm = await LoadedWithPeriodsPlanAsync();
        FillSpend(vm, date: new DateTime(2027, 6, 15));

        await vm.CheckSpendCommand.ExecuteAsync(null);
        Assert.Single(_service.SpendBodies);
        Assert.Equal("2027-06-15", _service.SpendBodies[0]["date"]);

        FillSpend(vm, date: new DateTime(2027, 9, 1));
        await vm.CheckSpendCommand.ExecuteAsync(null);
        Assert.Single(_service.SpendBodies);
        Assert.Contains("31/08/2027", vm.DateError);
    }

    [Fact]
    public async Task OpenProposals_OpensNewPlan()
    {
        var routes = new List<string>();
        var vm = Create();
        vm.NavigateAsync = route =>
        {
            routes.Add(route);
            return Task.CompletedTask;
        };

        await vm.OpenProposalsCommand.ExecuteAsync(null);

        Assert.Equal(["PrevProposalsPage"], routes);
    }
}
