using System.Globalization;
using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Api;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Tests.Models;
using Easymakemoney.UseCase.CollectionCloseUseCase;
using Easymakemoney.UseCase.DashBoardCollectionUseCase;
using Easymakemoney.UseCase.ListCollectionUsecase;
using Easymakemoney.UseCase.PeriodResultUseCase;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Dashboard;
using Xunit;

namespace Easymakemoney.Tests.ViewModels;

[Collection("SiteCurrency")]
public sealed class DashBoardCollectionViewModelTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public DashBoardCollectionViewModelTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
        SiteCurrency.Reset();
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    private static ListCollection Period(int id = 8, bool isClosed = false, string? reopenedAt = null) => new()
    {
        id = id,
        nomCollection = "Novembre 2026",
        photoCollection = "period.png",
        startDateCollection = "2026-11-01T00:00:00Z",
        endDateCollection = "2026-11-30T23:59:59Z",
        kind = "period",
        IsClosed = isClosed,
        reopenedAt = reopenedAt
    };

    private static (
        DashBoardCollectionViewModel ViewModel,
        FakeDashBoardCollectionService DashService,
        FakeCollectionCloseService CloseService,
        FakePeriodResultService ResultService,
        FakePeriodService PeriodService,
        FakeDialogService Dialog,
        List<string> Routes) Create() => Create(new FakeListCollectionService());

    private static (
        DashBoardCollectionViewModel ViewModel,
        FakeDashBoardCollectionService DashService,
        FakeCollectionCloseService CloseService,
        FakePeriodResultService ResultService,
        FakePeriodService PeriodService,
        FakeDialogService Dialog,
        List<string> Routes) Create(FakeListCollectionService collectionService)
    {
        var dashService = new FakeDashBoardCollectionService();
        var closeService = new FakeCollectionCloseService();
        var resultService = new FakePeriodResultService();
        var periodService = new FakePeriodService();
        var dialog = new FakeDialogService();
        var routes = new List<string>();

        var vm = new DashBoardCollectionViewModel(
            new GetDashBoardCollectionUseCase(dashService),
            new GetListCollectionsUseCase(collectionService),
            null!,
            null!,
            null!,
            new GetCollectionCloseUseCase(closeService),
            new GetPeriodResultUseCase(resultService),
            new PeriodUseCase(periodService),
            dialog)
        {
            NavigateAsync = route =>
            {
                routes.Add(route);
                return Task.CompletedTask;
            }
        };

        return (vm, dashService, closeService, resultService, periodService, dialog, routes);
    }

    [Fact]
    public async Task SelectCurrentPeriod_Null_StaysEmpty_WithoutDashBoardOrResultCalls()
    {
        var (vm, dashService, _, resultService, periodService, dialog, _) = Create();
        periodService.CurrentPeriodResult = null;

        await vm.SelectCurrentPeriodIfNoneAsync();

        Assert.Equal(0, vm.CollectionId);
        Assert.Null(vm.DashBoardCollection);
        Assert.Null(vm.PeriodResult);
        Assert.False(vm.IsClosedVisible);
        Assert.False(vm.HasPeriodResult);
        Assert.Empty(dashService.RequestedIds);
        Assert.Empty(resultService.RequestedPeriodIds);
        Assert.Empty(dialog.ShownErrors);
    }

    [Fact]
    public async Task SelectCollection_OpenPeriod_LoadsDashBoardAndPeriodResult_SetsPermissionsAndRoutes()
    {
        var (vm, dashService, _, resultService, _, _, routes) = Create();
        resultService.ResultToReturn = new PeriodResult
        {
            sales = new PeriodSales { revenue = 35_000 },
            result = new PeriodTotals { gross = 20_000, net = 12_000 }
        };

        await vm.SelectCollectionAsync(Period(id: 8, isClosed: false));

        Assert.Equal(8, vm.CollectionId);
        Assert.Equal(new[] { 8 }, dashService.RequestedIds);
        Assert.Equal(new[] { 8 }, resultService.RequestedPeriodIds);
        Assert.NotNull(vm.DashBoardCollection);
        Assert.True(vm.HasPeriodResult);
        Assert.True(vm.IsClosedVisible);
        Assert.True(vm.CanEditBudget);
        Assert.False(vm.CanReopen);
        Assert.False(vm.CanClose);

        await vm.OpenBudgetLinesCommand.ExecuteAsync(null);
        await vm.OpenSimulationCommand.ExecuteAsync(null);

        Assert.Equal(["PeriodBudgetPage?PeriodId=8&ReadOnly=0", "PeriodSimulationPage?PeriodId=8"], routes);
    }

    [Fact]
    public async Task SelectCollection_ClosedPeriod_SetsReopenPermission_BlocksSimulation_AndShowsLoadError()
    {
        var (vm, _, _, resultService, _, dialog, routes) = Create();
        resultService.ExceptionToThrow = new ApiException(
            ApiError.FromHttpResponse("""{"code":"SERVER_ERROR","message":"Résultat indisponible."}""", HttpStatusCode.InternalServerError, null),
            HttpStatusCode.InternalServerError);

        await vm.SelectCollectionAsync(Period(id: 8, isClosed: true));

        Assert.True(vm.CanReopen);
        Assert.False(vm.CanEditBudget);
        Assert.False(vm.HasPeriodResult);
        var error = Assert.IsType<ApiException>(Assert.Single(dialog.ShownErrors));
        Assert.Equal("Résultat indisponible.", error.Message);

        await vm.OpenBudgetLinesCommand.ExecuteAsync(null);
        await vm.OpenSimulationCommand.ExecuteAsync(null);

        Assert.Equal(["PeriodBudgetPage?PeriodId=8&ReadOnly=1"], routes);
    }

    [Fact]
    public async Task ReopenCollection_Declined_DoesNotCallService_And_Confirmed_ReopensAndReloads()
    {
        var (vm, dashService, closeService, resultService, _, dialog, _) = Create();
        await vm.SelectCollectionAsync(Period(id: 8, isClosed: true));
        dashService.RequestedIds.Clear();
        resultService.RequestedPeriodIds.Clear();

        dialog.ConfirmResult = false;
        await vm.ReopenCollectionCommand.ExecuteAsync(null);
        Assert.Empty(closeService.ReopenCalls);
        Assert.True(vm.IsClosed);

        dialog.ConfirmResult = true;
        await vm.ReopenCollectionCommand.ExecuteAsync(null);

        Assert.Equal(new[] { 8 }, closeService.ReopenCalls);
        Assert.False(vm.IsClosed);
        Assert.True(vm.IsReopened);
        Assert.True(vm.CanClose);
        Assert.Equal(new[] { 8 }, dashService.RequestedIds);
        Assert.Equal(new[] { 8 }, resultService.RequestedPeriodIds);
    }

    [Fact]
    public async Task ReopenCollection_ServerRefusal_ShowsError_AndKeepsClosedState()
    {
        var (vm, _, closeService, _, _, dialog, _) = Create();
        await vm.SelectCollectionAsync(Period(id: 8, isClosed: true));
        dialog.ConfirmResult = true;
        closeService.ReopenException = new ApiException(
            ApiError.FromHttpResponse("""{"code":"NOT_CLOSED"}""", HttpStatusCode.Conflict, null),
            HttpStatusCode.Conflict);

        await vm.ReopenCollectionCommand.ExecuteAsync(null);

        var error = Assert.IsType<ApiException>(Assert.Single(dialog.ShownErrors));
        Assert.Equal("NOT_CLOSED", error.ApiError?.Code);
        Assert.Equal("Cette période est déjà ouverte.", error.Message);
        Assert.True(vm.IsClosed);
        Assert.False(vm.IsReopened);
    }

    [Fact]
    public async Task CloseCollection_ConfirmationAndServerRefusal_HandlesCancelSuccessAndAlreadyClosed()
    {
        var (vm, dashService, closeService, resultService, _, dialog, _) = Create();
        await vm.SelectCollectionAsync(Period(id: 8, isClosed: false, reopenedAt: "2026-11-10T10:00:00Z"));
        dashService.RequestedIds.Clear();
        resultService.RequestedPeriodIds.Clear();

        // Refus de confirmation : aucune requête envoyée
        dialog.ConfirmResult = false;
        await vm.CloseCollectionCommand.ExecuteAsync(null);
        Assert.Empty(closeService.CloseCalls);
        Assert.False(vm.IsClosed);

        // Confirmation acceptée : clôture, message et rechargement du résultat
        // Note : CloseCollection appelle GetDashBoardCollectionAsync avant de libérer IsBusy (ligne 269), donc dashService n'est pas rappelé ici.
        dialog.ConfirmResult = true;
        await vm.CloseCollectionCommand.ExecuteAsync(null);
        Assert.Equal(new[] { 8 }, closeService.CloseCalls);
        Assert.True(vm.IsClosed);
        Assert.Contains("Période clôturée", dialog.ShownInfos);
        Assert.Empty(dashService.RequestedIds);
        Assert.Equal(new[] { 8 }, resultService.RequestedPeriodIds);

        // Refus serveur ALREADY_CLOSED : garde IsClosed inchangé (remis à false avant l'essai) et montre le message
        vm.IsClosed = false;
        closeService.CloseException = new ApiException(
            ApiError.FromHttpResponse("""{"code":"ALREADY_CLOSED"}""", HttpStatusCode.Conflict, null),
            HttpStatusCode.Conflict);
        await vm.CloseCollectionCommand.ExecuteAsync(null);

        var error = Assert.IsType<ApiException>(Assert.Single(dialog.ShownErrors));
        Assert.Equal("ALREADY_CLOSED", error.ApiError?.Code);
        Assert.Equal("Cet élément est déjà clôturé.", error.Message);
        Assert.False(vm.IsClosed);
    }

    [Fact]
    public async Task EditBudget_ValidAmountAndInvalidAmount_UpdatesBudgetOrShowsError()
    {
        var (vm, dashService, _, _, periodService, dialog, _) = Create();
        await vm.SelectCollectionAsync(Period(id: 8, isClosed: false));
        dashService.RequestedIds.Clear();

        dialog.PromptResult = "-5";
        await vm.EditBudgetCommand.ExecuteAsync(null);
        Assert.Empty(periodService.UpdateBudgetCalls);
        Assert.Contains("Montant invalide.", dialog.ShownInfos);

        dialog.PromptResult = "1 500,50";
        await vm.EditBudgetCommand.ExecuteAsync(null);
        Assert.Single(periodService.UpdateBudgetCalls);
        Assert.Equal((8, 150_050L), periodService.UpdateBudgetCalls[0]);
        Assert.Equal(new[] { 8 }, dashService.RequestedIds);
    }

    private static PeriodResult ResultWithFixedCosts(bool fixedCosts) => new()
    {
        result = new PeriodTotals { net = 12_000, netAfterFixed = fixedCosts ? 2_000 : null },
        fixedCosts = fixedCosts ? new PeriodFixedCosts { total = 10_000 } : null
    };

    private static Easymakemoney.Models.DashbordCollection.DashBoardCollection DashboardWithPlan(Newtonsoft.Json.Linq.JToken? plan)
    {
        var dashboard = FakeDashBoardCollectionService.CreateSample();
        dashboard.plan = plan;
        return dashboard;
    }

    [Fact]
    public async Task Plan_Null_NothingChanges_NoBadges_NoFollowUp()
    {
        var (vm, _, _, _, _, _, _) = Create();

        await vm.SelectCollectionAsync(Period());

        Assert.Null(vm.PlanTracking);
        Assert.False(vm.PlanFollowUp.HasTracking);
        Assert.Null(vm.SalesBadge);
        Assert.Null(vm.ResultBadge);
        Assert.Null(vm.ResultAfterFixedBadge);
        Assert.Null(vm.PurchasesBadge);
        Assert.Null(vm.NotesBadge);
        Assert.Null(vm.ShippingBadge);
    }

    [Fact]
    public async Task Plan_PeriodNotInPlan_NothingIsShown()
    {
        var (vm, dashService, _, _, _, _, _) = Create();
        dashService.ResultToReturn = DashboardWithPlan(Newtonsoft.Json.Linq.JObject.Parse(
            """{ "plan": { "id": 1, "version": 1 }, "period": { "id": 8 }, "reason": "PERIOD_NOT_IN_PLAN", "color": "none", "badges": { "sales": { "state": "watch", "label": "x" } } }"""));

        await vm.SelectCollectionAsync(Period());

        Assert.Null(vm.PlanTracking);
        Assert.Null(vm.SalesBadge);
        Assert.False(vm.PlanFollowUp.HasTracking);
    }

    [Fact]
    public async Task Plan_Badges_GoOnTheirCounters_ProfitabilityOnTheNetWithoutFixedCosts()
    {
        var (vm, dashService, _, resultService, _, _, _) = Create();
        dashService.ResultToReturn = DashboardWithPlan(PrevDashboardPlanTests.Plan());
        resultService.ResultToReturn = ResultWithFixedCosts(false);

        await vm.SelectCollectionAsync(Period());

        Assert.True(vm.PlanFollowUp.HasTracking);
        Assert.Equal("sales", vm.SalesBadge?.Key);
        Assert.Equal("profitability", vm.ResultBadge?.Key);
        Assert.Null(vm.ResultAfterFixedBadge);
        Assert.Equal("purchases", vm.PurchasesBadge?.Key);
        Assert.Equal("other", vm.NotesBadge?.Key);
        Assert.Equal("shipping", vm.ShippingBadge?.Key);
    }

    [Fact]
    public async Task Plan_WithFixedCosts_ProfitabilityGoesOnTheResultAfterFixedCosts()
    {
        var (vm, dashService, _, resultService, _, _, _) = Create();
        dashService.ResultToReturn = DashboardWithPlan(PrevDashboardPlanTests.Plan());
        resultService.ResultToReturn = ResultWithFixedCosts(true);

        await vm.SelectCollectionAsync(Period());

        Assert.Null(vm.ResultBadge);
        Assert.Equal("profitability", vm.ResultAfterFixedBadge?.Key);
    }

    [Fact]
    public async Task Plan_ChangingPeriod_ForgetsThePreviousBadges()
    {
        var (vm, dashService, _, _, _, _, _) = Create();
        dashService.ResultToReturn = DashboardWithPlan(PrevDashboardPlanTests.Plan());
        await vm.SelectCollectionAsync(Period(id: 8));

        dashService.ResultToReturn = DashboardWithPlan(null);
        await vm.SelectCollectionAsync(Period(id: 5, isClosed: true));

        Assert.Null(vm.PlanTracking);
        Assert.Null(vm.SalesBadge);
        Assert.False(vm.PlanFollowUp.HasTracking);
    }

    [Fact]
    public async Task OpenPlanBadge_ShowsTheReasonThenScrollsToThePost()
    {
        var (vm, dashService, _, _, _, dialog, _) = Create();
        dashService.ResultToReturn = DashboardWithPlan(PrevDashboardPlanTests.Plan());
        var scrolled = new List<string>();
        vm.ScrollToPlanAsync = key =>
        {
            scrolled.Add(key);
            return Task.CompletedTask;
        };
        await vm.SelectCollectionAsync(Period());

        await vm.OpenPlanBadgeCommand.ExecuteAsync(vm.NotesBadge);
        await vm.OpenPlanBadgeCommand.ExecuteAsync(vm.PurchasesBadge);
        await vm.OpenPlanBadgeCommand.ExecuteAsync(null);

        Assert.Equal(["Un budget a été modifié depuis le plan."], dialog.ShownInfos);
        Assert.Equal(["other", "purchases"], scrolled);
    }

    [Fact]
    public async Task OpenBudgetLines_WithBadges_PassesThemToTheBudgetPage()
    {
        var (vm, dashService, _, _, _, _, routes) = Create();
        dashService.ResultToReturn = DashboardWithPlan(PrevDashboardPlanTests.Plan());
        var withParameters = new List<(string Route, IDictionary<string, object> Parameters)>();
        vm.NavigateWithAsync = (route, parameters) =>
        {
            withParameters.Add((route, parameters));
            return Task.CompletedTask;
        };
        await vm.SelectCollectionAsync(Period());

        await vm.OpenBudgetLinesCommand.ExecuteAsync(null);

        Assert.Empty(routes);
        var (route, parameters) = Assert.Single(withParameters);
        Assert.Equal("PeriodBudgetPage?PeriodId=8&ReadOnly=0", route);
        var badges = Assert.IsAssignableFrom<IReadOnlyDictionary<string, PrevBadge>>(parameters["Badges"]);
        Assert.Equal(7, badges.Count);
    }

    [Fact]
    public async Task OpenForecasts_OpensMyPlan()
    {
        var (vm, _, _, _, _, _, routes) = Create();

        await vm.OpenForecastsCommand.ExecuteAsync(null);

        Assert.Equal(["PrevPlanPage"], routes);
    }

    [Fact]
    public async Task SelectPeriodOnAppearing_RequestedPeriod_IsOpened_Once()
    {
        var collections = new FakeListCollectionService();
        collections.CollectionsToReturn.Add(Period(id: 5));
        collections.CollectionsToReturn.Add(Period(id: 9));
        var (vm, dashService, _, _, periodService, _, _) = Create(collections);
        periodService.CurrentPeriodResult = Period(id: 8);
        vm.RequestedPeriodId = 9;

        await vm.SelectPeriodOnAppearingAsync();
        await vm.SelectPeriodOnAppearingAsync();

        Assert.Equal(9, vm.CollectionId);
        Assert.Equal([9], dashService.RequestedIds);
        Assert.Equal(1, collections.GetCalls);
    }

    [Fact]
    public async Task SelectPeriodOnAppearing_UnknownOrNoRequest_OpensTheCurrentPeriod()
    {
        var collections = new FakeListCollectionService();
        collections.CollectionsToReturn.Add(Period(id: 5));
        var (vm, _, _, _, periodService, _, _) = Create(collections);
        periodService.CurrentPeriodResult = Period(id: 8);
        vm.RequestedPeriodId = 42;

        await vm.SelectPeriodOnAppearingAsync();

        Assert.Equal(8, vm.CollectionId);
    }

    // --- Lot LISIBILITÉ C ---

    [Fact]
    public async Task LisibiliteC_BudgetNotSet_BlockHidden_ButtonSaysSetAGeneralBudget()
    {
        var (vm, dashService, _, _, _, _, _) = Create();
        var dashboard = FakeDashBoardCollectionService.CreateSample();
        dashboard.budgetGeneral = Newtonsoft.Json.JsonConvert.DeserializeObject<Easymakemoney.Models.DashbordCollection.BudgetGeneral>(
            """{ "generalBudget": 0, "usedBudget": 300000, "remainingBudget": -300000, "budgetSet": false, "budget": null }""")!;
        dashService.ResultToReturn = dashboard;

        await vm.SelectCollectionAsync(Period());

        Assert.False(vm.IsBudgetShown);
        Assert.Equal("Régler le budget de la période", vm.BudgetButtonText);
    }

    [Fact]
    public async Task LisibiliteC_OlderServer_BudgetShownAsBefore()
    {
        var (vm, _, _, _, _, _, _) = Create();

        await vm.SelectCollectionAsync(Period());

        Assert.True(vm.IsBudgetShown);
        Assert.Equal("Modifier le budget", vm.BudgetButtonText);
        Assert.Equal("15 articles commandés", vm.DashBoardCollection.ItemsOrderedText);
    }

    [Fact]
    public async Task LisibiliteC_HeadlineCarriesTheProfitabilityBadge_DetailsFoldToggles()
    {
        var (vm, dashService, _, resultService, _, _, _) = Create();
        dashService.ResultToReturn = DashboardWithPlan(PrevDashboardPlanTests.Plan());
        resultService.ResultToReturn = ResultWithFixedCosts(true);

        await vm.SelectCollectionAsync(Period());

        Assert.Equal("Sous le point mort", vm.HeadlineBadge?.Label);
        Assert.Equal("Résultat après frais fixes", vm.PeriodResult?.HeadlineTitle);
        Assert.False(vm.IsDetailsOpen);
        Assert.Equal("▸ Détails", vm.DetailsToggleText);
        vm.ToggleDetailsCommand.Execute(null);
        Assert.True(vm.IsDetailsOpen);
        Assert.Equal("▾ Détails", vm.DetailsToggleText);
    }

    // --- Suite du lot LISIBILITÉ C : budget de la période selon sa source ---

    private static (DashBoardCollectionViewModel ViewModel, FakeDashBoardCollectionService DashService, FakePeriodService PeriodService, FakeDialogService Dialog)
        CreateWithBudget(string budgetJson, bool isClosed = false)
    {
        var (vm, dashService, _, _, periodService, dialog, _) = Create();
        var dashboard = FakeDashBoardCollectionService.CreateSample();
        dashboard.budgetGeneral = Newtonsoft.Json.JsonConvert.DeserializeObject<Easymakemoney.Models.DashbordCollection.BudgetGeneral>(budgetJson)!;
        dashService.ResultToReturn = dashboard;
        vm.SelectCollectionAsync(Period(id: 8, isClosed: isClosed)).GetAwaiter().GetResult();
        dashService.RequestedIds.Clear();
        return (vm, dashService, periodService, dialog);
    }

    [Fact]
    public void BudgetSource_Plan_CardWithPosts_ReplaceButtonAndHint_NoBackToPlan()
    {
        var (vm, _, _, _) = CreateWithBudget(BudgetSourceTests.PlanOverJson);

        Assert.True(vm.IsSourceBudgetShown);
        Assert.False(vm.IsLegacyBudgetShown);
        Assert.False(vm.IsTopBudgetButtonShown);
        Assert.True(vm.IsSourceBudgetButtonShown);
        Assert.Equal("Remplacer le budget du plan", vm.BudgetButtonText);
        Assert.True(vm.IsReplacePlanHintShown);
        Assert.False(vm.IsBackToPlanShown);
        Assert.Equal("Budget de la période (selon votre plan)", vm.PeriodBudget.SourceTitle);
        Assert.Equal(5, vm.PeriodBudget.Posts.Count);
    }

    [Fact]
    public void BudgetSource_Manual_EditAndBackToPlanButtons()
    {
        var (vm, _, _, _) = CreateWithBudget(BudgetSourceTests.ManualJson);

        Assert.True(vm.IsSourceBudgetShown);
        Assert.False(vm.IsLegacyBudgetShown);
        Assert.Equal("Modifier le budget", vm.BudgetButtonText);
        Assert.True(vm.IsBackToPlanShown);
        Assert.False(vm.IsReplacePlanHintShown);
        Assert.Equal("Budget de la période (réglé par vous)", vm.PeriodBudget.SourceTitle);
    }

    [Fact]
    public void BudgetSource_None_NoFigures_OnlyTheSetButton()
    {
        var (vm, _, _, _) = CreateWithBudget(BudgetSourceTests.NoneJson);

        Assert.False(vm.IsBudgetShown);
        Assert.False(vm.IsSourceBudgetShown);
        Assert.False(vm.IsLegacyBudgetShown);
        Assert.True(vm.IsTopBudgetButtonShown);
        Assert.Equal("Régler le budget de la période", vm.BudgetButtonText);
        Assert.False(vm.IsBackToPlanShown);
    }

    [Fact]
    public void BudgetSource_Absent_DisplayOfBefore()
    {
        var (vm, _, _, _) = CreateWithBudget(BudgetSourceTests.OlderServerJson);

        Assert.True(vm.IsLegacyBudgetShown);
        Assert.False(vm.IsSourceBudgetShown);
        Assert.True(vm.IsTopBudgetButtonShown);
        Assert.Equal("Modifier le budget", vm.BudgetButtonText);
        Assert.False(vm.IsBackToPlanShown);
    }

    [Fact]
    public void BudgetSource_ClosedPeriod_NoButtons()
    {
        var (vm, _, _, _) = CreateWithBudget(BudgetSourceTests.ManualJson, isClosed: true);

        Assert.True(vm.IsSourceBudgetShown);
        Assert.False(vm.IsSourceBudgetButtonShown);
        Assert.False(vm.IsBackToPlanShown);
    }

    [Fact]
    public async Task BackToPlanBudget_AfterConfirmation_SendsBudgetZero_AndReloads()
    {
        var (vm, dashService, periodService, dialog) = CreateWithBudget(BudgetSourceTests.ManualJson);

        dialog.ConfirmResult = false;
        await vm.BackToPlanBudgetCommand.ExecuteAsync(null);
        Assert.Empty(periodService.UpdateBudgetCalls);
        Assert.Empty(dashService.RequestedIds);

        dialog.ConfirmResult = true;
        await vm.BackToPlanBudgetCommand.ExecuteAsync(null);

        Assert.Equal(2, dialog.ConfirmCalls.Count);
        Assert.Equal("Revenir au budget du plan", dialog.ConfirmCalls[0].Title);
        Assert.Equal((8, 0L), Assert.Single(periodService.UpdateBudgetCalls));
        Assert.Equal(new[] { 8 }, dashService.RequestedIds);
    }
}
