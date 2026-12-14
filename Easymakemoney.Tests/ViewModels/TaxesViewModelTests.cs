using System.Globalization;
using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Lists;
using Xunit;
using static Easymakemoney.Tests.Models.TaxesBoardTests;
using static Easymakemoney.Tests.Models.TileScreensTests;

namespace Easymakemoney.Tests.ViewModels;

/// <summary>Écran « Impôts et taxes » (FIS-5b mobile) : lecture seule, gérant seul, rien d'inventé.</summary>
[Collection("SiteCurrency")]
public class TaxesViewModelTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public TaxesViewModelTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-CA");
        SiteCurrency.Reset();
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    private static (TaxesViewModel Vm, FakeTaxService Service, FakeDialogService Dialogs) Create(string? json = null)
    {
        var service = new FakeTaxService();
        if (json != null)
            service.Board = Read(json);
        var dialogs = new FakeDialogService();
        return (new TaxesViewModel(service, dialogs), service, dialogs);
    }

    [Fact]
    public async Task Load_ShowsTheCorporateEstimate_TheTable_AndTheCaveats()
    {
        var (vm, service, dialogs) = Create(FloridaBoardJson);

        await vm.LoadAsync();

        Assert.Equal(1, service.Calls);
        Assert.True(vm.HasBoard);
        Assert.True(vm.HasCorporate);
        Assert.True(vm.Corporate!.IsEstimated);
        Assert.Equal("Solde à payer vers le 15 avril 2027 · le 15 du 4e mois après la fin de l'exercice", vm.Corporate.DueText);
        Assert.Equal(new[] { "corporate_tax", "payroll_employer", "sales_tax" }, vm.Rows.Select(r => r.kind));
        Assert.Equal(3, vm.CorporateNotes.Count);
        Assert.Equal(new[] { "Pas de total." }, vm.BoardCaveats);
        Assert.Empty(vm.CorporateNotComputed);
        Assert.False(vm.HasNotice);
        Assert.Empty(dialogs.ShownErrors);
    }

    [Fact]
    public async Task Load_PersonalForm_SaysItIsNotEstimated()
    {
        var (vm, _, _) = Create(PersonalBoardJson);

        await vm.LoadAsync();

        Assert.True(vm.Corporate!.IsNotEstimated);
        Assert.False(vm.Corporate.IsEstimated);
        Assert.Equal("Non estimé : avec cette forme juridique, le bénéfice est imposé chez vous, personnellement", vm.Corporate.NotEstimatedText);
        Assert.Empty(vm.CorporateNotes);
    }

    [Theory]
    [InlineData("""{ "error": "MODE_FORBIDDEN" }""")]
    [InlineData("""{ "error": "FORBIDDEN" }""")]
    public async Task Refused_DirectorOrAgency_IsForTheManager_AndNoFigureStays(string json)
    {
        var (vm, service, dialogs) = Create(FloridaBoardJson);
        await vm.LoadAsync();
        Assert.True(vm.HasBoard);

        service.Error = Api(HttpStatusCode.Forbidden, json);
        await vm.RefreshCommand.ExecuteAsync(null);

        Assert.Equal("Cet écran est réservé au gérant du site : aucun chiffre n'est montré ici.", vm.Notice);
        Assert.False(vm.HasBoard);
        Assert.False(vm.HasCorporate);
        Assert.Empty(vm.Rows);
        Assert.Empty(vm.CorporateNotes);
        Assert.Empty(vm.BoardCaveats);
        Assert.Empty(dialogs.ShownErrors);
    }

    [Fact]
    public async Task ModuleInactive_IsNotAManagerRefusal_TheGateOpensItsOwnScreen()
    {
        var (vm, service, dialogs) = Create();
        service.Error = Api(HttpStatusCode.Forbidden, """{ "error": "MODULE_INACTIVE", "code": "MODULE_INACTIVE", "module": "management" }""");

        await vm.LoadAsync();

        Assert.False(vm.HasNotice);
        Assert.False(vm.HasBoard);
        Assert.Empty(dialogs.ShownErrors);
        Assert.False(TaxesViewModel.IsManagerOnlyRefusal((ApiException)service.Error));
    }

    [Fact]
    public async Task Offline_SaysSo_WithoutFigures()
    {
        var (vm, service, dialogs) = Create();
        service.Error = ApiException.NoConnection();

        await vm.LoadAsync();

        Assert.Equal(TaxTexts.OfflineText, vm.Notice);
        Assert.False(vm.HasBoard);
        Assert.Empty(dialogs.ShownErrors);
    }

    [Fact]
    public async Task OtherError_ShowsTheError_AndClears()
    {
        var (vm, service, dialogs) = Create(FloridaBoardJson);
        await vm.LoadAsync();

        service.Error = Api(HttpStatusCode.InternalServerError, """{ "error": "SERVER_ERROR" }""");
        await vm.LoadAsync();

        Assert.Single(dialogs.ShownErrors);
        Assert.False(vm.HasBoard);
        Assert.Empty(vm.Rows);
        Assert.False(vm.HasNotice);
    }

    [Fact]
    public async Task Reload_ReplacesTheFigures_NothingIsKeptFromBefore()
    {
        var (vm, service, _) = Create(FloridaBoardJson);
        await vm.LoadAsync();

        service.Board = Read(NoProfileBoardJson);
        await vm.LoadAsync();

        Assert.Equal(3, vm.Rows.Count);
        Assert.False(vm.Rows[0].available);
        Assert.True(vm.Corporate!.IsNotEstimated);
        Assert.Empty(vm.CorporateNotes);
        Assert.Equal(new[] { "Pas de total.", "Une estimation, pas un avis fiscal." }, vm.BoardCaveats);
    }
}
