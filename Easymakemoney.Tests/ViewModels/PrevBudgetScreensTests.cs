using System.Globalization;
using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Api;
using Easymakemoney.Models.DashboardCommand;
using Easymakemoney.Models.DashbordCollection;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.UseCase.DashboardCommandUseCase;
using Easymakemoney.UseCase.DocumentUseCase;
using Easymakemoney.UseCase.LisCommandeUseCase;
using Easymakemoney.UseCase.ListFournisseurUseCase;
using Easymakemoney.UseCase.ListFraisDePortUseCase;
using Easymakemoney.UseCase.ListNoteDeFraisUseCase;
using Easymakemoney.UseCase.ListTransporteurUseCase;
using Easymakemoney.UseCase.ProductAttachmentUseCase;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Components;
using Easymakemoney.ViewModels.Dashboard;
using Easymakemoney.ViewModels.FormModels;
using Easymakemoney.ViewModels.Lists;
using Xunit;

namespace Easymakemoney.Tests.ViewModels;

/// <summary>Étiquette du budget du plan dans la commande (formulaire et tableau de bord), la note de frais, le port et la campagne.</summary>
[Collection("SiteCurrency")]
public class PrevBudgetScreensTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private readonly FakePrevService _prev = new()
    {
        Budget = new PrevBudgetLookup
        {
            plan = new PrevBudgetLine
            {
                periodLabel = "Printemps 2027", type = PrevBudgetTypes.Purchases, currency = "CAD",
                planned = 500000, taken = 320000, remaining = 180000, status = "ok",
            },
        },
    };

    public PrevBudgetScreensTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
        SiteCurrency.Reset();
        SiteCurrency.SetCurrency("CAD");
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    private CommandFormModel CreateCommandForm() =>
        new(new GetListFournisseursUseCase(new FakeListFournisseursServices()), _prev);

    // ----- formulaire de commande -----

    [Fact]
    public async Task CommandForm_LoadsPurchasesForTheFormDate_WithoutOrder()
    {
        var form = CreateCommandForm();
        Assert.Empty(_prev.BudgetRequests); // rien avant l'ouverture du formulaire

        await form.LoadBudgetHintAsync();

        Assert.Equal(new[] { (DateTime.Today, "purchases", (int?)null) }, _prev.BudgetRequests);
        Assert.True(form.BudgetHint.IsVisible);
        Assert.True(form.BudgetHint.ShowUseRemaining);
    }

    [Fact]
    public async Task CommandForm_DateChange_ReloadsTheLabel()
    {
        var form = CreateCommandForm();
        form.Date = new DateTime(2027, 2, 1);
        Assert.Empty(_prev.BudgetRequests);

        await form.LoadBudgetHintAsync();
        form.Date = new DateTime(2027, 5, 10);

        Assert.Equal(new DateTime(2027, 5, 10), _prev.BudgetRequests.Last().Date);
        Assert.Equal(2, _prev.BudgetRequests.Count);
    }

    [Fact]
    public async Task CommandForm_UseRemaining_FillsTheBudgetField_SiteCurrency()
    {
        var form = CreateCommandForm();
        await form.LoadBudgetHintAsync();
        Assert.Null(form.Budget); // jamais rempli tout seul

        form.BudgetHint.UseRemainingCommand.Execute(null);

        Assert.Equal(1800, form.Budget);
        Assert.Equal("1800", form.BudgetText);
        Assert.Equal(180000, form.BudgetHint.EnteredCents);
        Assert.False(form.BudgetHint.HasEnteredOver);
    }

    [Fact]
    public async Task CommandForm_UseRemaining_ForeignSupplier_DividesByTheEnteredRate()
    {
        var form = CreateCommandForm();
        form.SelectedFournisseurs = new ListFournisseur { name = "Milan", purchaseCurrency = "USD" };
        await form.LoadBudgetHintAsync();

        form.BudgetHint.UseRemainingCommand.Execute(null);
        Assert.Null(form.Budget);
        Assert.True(form.BudgetHint.HasNotice);

        form.ExchangeRate = 1.36;
        form.BudgetHint.UseRemainingCommand.Execute(null);

        Assert.Equal(1323.53, form.Budget);
        Assert.Equal("1323,53", form.BudgetText);
        Assert.Equal(132353, form.BudgetHint.EnteredCents);
    }

    [Fact]
    public async Task CommandForm_TypedBudget_OverTheRemaining_Warns_WithoutBlocking()
    {
        var form = CreateCommandForm();
        await form.LoadBudgetHintAsync();

        form.BudgetText = "2000,50";

        Assert.Equal(2000.5, form.Budget);
        Assert.Equal(200050, form.BudgetHint.EnteredCents);
        Assert.True(form.BudgetHint.HasEnteredOver);
        Assert.Equal($"Ce montant va au-delà du plan de {SiteCurrency.FormatCents(20050, null, "CAD")}.", form.BudgetHint.EnteredOverText);

        form.BudgetText = string.Empty;
        Assert.Null(form.Budget);
        Assert.False(form.BudgetHint.HasEnteredOver);
    }

    [Fact]
    public async Task CommandForm_ServerError_HidesTheLabel_FormStillWorks()
    {
        _prev.BudgetException = new ApiException(new ApiError { Code = "MODE_FORBIDDEN", Message = "refus" }, HttpStatusCode.Forbidden);
        var form = CreateCommandForm();

        await form.LoadBudgetHintAsync();
        form.BudgetText = "150";

        Assert.False(form.BudgetHint.IsVisible);
        Assert.False(form.BudgetHint.HasEnteredOver);
        Assert.Equal(150, form.Budget);
    }

    [Fact]
    public async Task CommandPopup_StartsTheLabel_AndSavesEvenOverThePlan()
    {
        var commandService = new FakeListCommandService();
        var form = CreateCommandForm();
        var dialog = new FakeDialogService();
        var listVm = new ListNewCommandViewModel(
            new GetListCommandUseCase(commandService),
            new SaveCommandUseCase(new CreateCommandUseCase(commandService)),
            new DeleteCommandUseCase(commandService),
            form,
            dialog,
            new FakeTripService()) { CollectionId = 7 };
        var popup = new BottomSheetPopupViewModel(
            isCommandForm: true,
            commandFormModel: form,
            commandViewModel: listVm,
            saveCommandUseCase: new SaveCommandUseCase(new CreateCommandUseCase(commandService)),
            dialogService: dialog)
        {
            ClosePopupAsync = () => Task.CompletedTask,
        };

        Assert.Single(_prev.BudgetRequests);

        form.Name = "Commande d'hiver";
        form.BudgetText = "5000";
        Assert.True(form.BudgetHint.HasEnteredOver);
        await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)popup.SaveCommand).ExecuteAsync(null);

        Assert.Empty(dialog.ShownErrors);
        Assert.Equal(500000, Assert.Single(commandService.PostCalls).Command.budget);
    }

    // ----- note de frais et frais de port -----

    [Fact]
    public void NotePopup_AsksTheOtherPost_ForTheNoteDate_LabelOnly()
    {
        var form = new NoteDeFraisForModel(new GestListTypeNoteDeFraisUseCase(new FakeListNoteDeFraisServices()), _prev);

        _ = new BottomSheetPopupViewModel(isNoteDeFraisForm: true, noteDeFraisForm: form);
        form.Date = new DateTime(2027, 3, 3);

        Assert.Equal(new[]
        {
            (DateTime.Today, "other", (int?)null),
            (new DateTime(2027, 3, 3), "other", (int?)null),
        }, _prev.BudgetRequests);
        Assert.True(form.BudgetHint.IsVisible);
        Assert.False(form.BudgetHint.ShowUseRemaining);
    }

    [Fact]
    public void FraisDePortPopup_AsksTheShippingPost_ForToday_LabelOnly()
    {
        var form = new FraisDePortFormModel(new GetListTransporteurUseCase(new FakeListTransporteurService()), _prev);

        _ = new BottomSheetPopupViewModel(isFraisDePortForm: true, fraisDePortForm: form);

        Assert.Equal(new[] { (DateTime.Today, "shipping", (int?)null) }, _prev.BudgetRequests);
        Assert.False(form.BudgetHint.ShowUseRemaining);
    }

    // ----- tableau de bord d'une commande -----

    private static DashboardCommand SampleDashboard() => new()
    {
        budgetGeneral = new BudgetGeneral { generalBudget = 100000, usedBudget = 54500, remainingBudget = 45500 },
        statistics = new Statistics { orderCount = 1, itemCount = 12, modelCount = 4 },
        valeurStock = new ValeurStock { stockValue = 125000, marge = 70500 },
        tauxMarge = new TauxMarge { tauxMarge = 56.4, tauxMarque = 129.0 },
        transporteur = new Transporteur { id = 3, name = "Chronopost" },
    };

    private DashBoardCommandViewModel CreateDashboard(FakeDashboardCommandServices dashService, FakeDialogService dialog)
    {
        var commandService = new FakeListCommandService();
        var form = CreateCommandForm();
        var save = new SaveCommandUseCase(new CreateCommandUseCase(commandService));
        var getList = new GetListCommandUseCase(commandService);
        var listVm = new ListNewCommandViewModel(getList, save, new DeleteCommandUseCase(commandService), form, dialog, new FakeTripService());
        return new DashBoardCommandViewModel(new GetDashboardCommandUseCase(dashService), listVm, form, save, getList, dialog, _prev);
    }

    [Fact]
    public async Task Dashboard_AsksWithTheOrderDateAndId_LabelOnly()
    {
        var dashService = new FakeDashboardCommandServices { Result = SampleDashboard() };
        var vm = CreateDashboard(dashService, new FakeDialogService());

        await vm.SelectCommandAsync(new ListCommand { id = 12, name = "Milan", photo = "milan.png", date = "2027-01-15T00:00:00Z" });

        Assert.Equal(new[] { (new DateTime(2027, 1, 15), "purchases", (int?)12) }, _prev.BudgetRequests);
        Assert.True(vm.BudgetHint.IsVisible);
        Assert.False(vm.BudgetHint.ShowUseRemaining);
        Assert.NotNull(vm.DashBoardCommand);
    }

    [Fact]
    public async Task Dashboard_BudgetError_NoMessage_DashboardStillShown()
    {
        _prev.BudgetException = new ApiException(new ApiError { Code = "COMMANDE_NOT_FOUND", Message = "introuvable" }, HttpStatusCode.NotFound);
        var dialog = new FakeDialogService();
        var dashService = new FakeDashboardCommandServices { Result = SampleDashboard() };
        var vm = CreateDashboard(dashService, dialog);

        await vm.SelectCommandAsync(new ListCommand { id = 12, name = "Milan", photo = "milan.png", date = "2027-01-15" });

        Assert.False(vm.BudgetHint.IsVisible);
        Assert.Empty(dialog.ShownErrors);
        Assert.NotNull(vm.DashBoardCommand);
    }

    [Fact]
    public async Task Dashboard_UnreadableDate_HidesTheLabel_WithoutCall()
    {
        var dashService = new FakeDashboardCommandServices { Result = SampleDashboard() };
        var vm = CreateDashboard(dashService, new FakeDialogService());
        await vm.SelectCommandAsync(new ListCommand { id = 12, name = "Milan", photo = "milan.png", date = "2027-01-15" });

        await vm.SelectCommandAsync(new ListCommand { id = 13, name = "Rome", photo = "rome.png", date = "" });

        Assert.Single(_prev.BudgetRequests);
        Assert.False(vm.BudgetHint.IsVisible);
    }

    // ----- campagne -----

    private CampaignFormViewModel CreateCampaignForm(FakeCampaignService campaigns) => new(
        campaigns,
        new DocumentReaderUseCase(new FakeDocumentReaderService()),
        new GetAvailableProductsUseCase(new FakeProductAttachmentService()),
        new FakeDialogService(),
        _prev);

    [Fact]
    public async Task Campaign_Creation_AdvertisingForTheStartDate_UseRemainingFillsTheAmount()
    {
        var vm = CreateCampaignForm(new FakeCampaignService());

        await vm.InitAsync(0, 0);

        Assert.Equal(new[] { (DateTime.Today, "advertising", (int?)null) }, _prev.BudgetRequests);
        Assert.True(vm.BudgetHint.ShowUseRemaining);
        Assert.Null(vm.AmountText);

        vm.BudgetHint.UseRemainingCommand.Execute(null);
        Assert.Equal("1800,00", vm.AmountText);
        Assert.False(vm.BudgetHint.HasEnteredOver);

        vm.AmountText = "1900";
        Assert.True(vm.BudgetHint.HasEnteredOver);

        vm.StartDate = new DateTime(2027, 6, 1);
        Assert.Equal(new DateTime(2027, 6, 1), _prev.BudgetRequests.Last().Date);
    }

    [Fact]
    public async Task Campaign_Creation_ForeignCurrency_UsesTheEnteredRate()
    {
        var vm = CreateCampaignForm(new FakeCampaignService());
        await vm.InitAsync(0, 0);

        vm.SelectedCurrency = "USD";
        vm.BudgetHint.UseRemainingCommand.Execute(null);
        Assert.Null(vm.AmountText);
        Assert.True(vm.BudgetHint.HasNotice);

        vm.ExchangeRateText = "1,25";
        vm.BudgetHint.UseRemainingCommand.Execute(null);
        Assert.Equal("1440,00", vm.AmountText);

        vm.AmountText = "1500";
        Assert.Equal($"Ce montant va au-delà du plan de {SiteCurrency.FormatCents(7500, null, "CAD")}.", vm.BudgetHint.EnteredOverText);
    }

    [Fact]
    public async Task Campaign_Edit_LabelOnly()
    {
        var campaigns = new FakeCampaignService
        {
            CampaignResult = new Campaign { id = 5, name = "Hiver", channel = "facebook", amount = 250000, startDate = "2027-02-01", endDate = "2027-02-28" },
        };
        var vm = CreateCampaignForm(campaigns);

        await vm.InitAsync(5, 0);

        Assert.Equal(new[] { (new DateTime(2027, 2, 1), "advertising", (int?)null) }, _prev.BudgetRequests);
        Assert.True(vm.BudgetHint.IsVisible);
        Assert.False(vm.BudgetHint.ShowUseRemaining);
        Assert.Null(vm.BudgetHint.EnteredCents);
        Assert.False(vm.BudgetHint.HasEnteredOver);
    }
}
