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

/// <summary>« Mon plan » (lot PREV-M, essentiel) : suivi en direct, plan suivi en lecture, « Est-ce que je peux dépenser… ? ».</summary>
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
        _service.Tracking = JsonConvert.DeserializeObject<PrevTracking>(PrevTests.TrackingJson)!;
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
        Assert.False(vm.HasTracking);
        Assert.True(vm.HasNoTracking);
        Assert.Contains("gestion web", vm.ReasonText);
        Assert.False(vm.HasPlan);
        Assert.False(vm.ShowSpendForm);
        Assert.Empty(vm.Lines);
        Assert.Empty(_dialog.ShownErrors);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Load_WithPlan_FillsTracking_Lines_Sales_Profitability_AndBudgets()
    {
        _service.CurrentPlan = JsonConvert.DeserializeObject<PrevCurrentPlan>(PrevTests.CurrentPlanJson);
        _service.Tracking = JsonConvert.DeserializeObject<PrevTracking>(PrevTests.TrackingJson)!;
        var vm = Create();

        await vm.LoadAsync();

        Assert.True(vm.HasTracking);
        Assert.False(vm.HasNoTracking);
        Assert.Equal("2026-12 · jour 10 sur 31", vm.HeaderText);
        Assert.Equal(("✕", "Dépassé"), (vm.OverallSymbol, vm.OverallText));
        Assert.Equal(new[] { "purchases", "trip", "advertising", "other" }, vm.Lines.Select(line => line.category));
        Assert.All(vm.Lines, line => Assert.Equal("EUR", line.Currency));
        Assert.Equal("Ventes très en retard sur le plan", vm.SalesTitle);
        Assert.Contains("-100 %", vm.SalesText);
        Assert.Equal("Sous le point mort : pas encore rentable à ce rythme", vm.ProfitabilityTitle);
        Assert.Contains("point mort", vm.ProfitabilityText);
        Assert.True(vm.IsEarly);

        Assert.True(vm.HasPlan);
        Assert.Equal("Plan version 2, du 25/07/2051 au 22/09/2051", vm.PlanText);
        Assert.Equal(2, vm.Budgets.Count);
        Assert.Contains("13/09/2051", vm.PendingText);
        Assert.True(vm.ShowSpendForm);
    }

    [Fact]
    public async Task Load_BreakEvenNull_IsWrittenAsNotComputable()
    {
        var tracking = JsonConvert.DeserializeObject<PrevTracking>(PrevTests.TrackingJson)!;
        tracking.profitability!.breakEvenSales = null;
        _service.Tracking = tracking;
        var vm = Create();

        await vm.LoadAsync();

        Assert.Contains("point mort non calculable", vm.ProfitabilityText);
    }

    [Fact]
    public async Task Load_SalesGapNull_NoGapWritten()
    {
        var tracking = JsonConvert.DeserializeObject<PrevTracking>(PrevTests.TrackingJson)!;
        tracking.sales!.gap = null;
        _service.Tracking = tracking;
        var vm = Create();

        await vm.LoadAsync();

        Assert.DoesNotContain("écart", vm.SalesText);
    }

    [Fact]
    public async Task Load_Failure_ShowsTheError_AndReleasesBusy()
    {
        _service.TrackingException = new InvalidOperationException("réseau");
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

        Assert.Equal(2, _service.TrackingCalls);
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
        Assert.Equal(2, _service.TrackingCalls);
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
}
