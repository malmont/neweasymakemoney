using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Api;
using Easymakemoney.Services;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.ViewModels.Lists;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests;

/// <summary>Lot EN-LIGNE-CANAUX (17/12/2026) : mise en ligne d'un article (web et appli, caisse) depuis la commande fournisseur.</summary>
public class EnLigneCanauxTests
{
    private static JObject Sheet(bool isWeb = false, bool isPos = true, bool platformResale = false, bool platformCatalogue = false) => JObject.Parse($$"""
        { "product": { "id": 17, "name": "Gourde inox" },
          "settings": { "isWeb": {{(isWeb ? "true" : "false")}}, "isPos": {{(isPos ? "true" : "false")}}, "saleEnabled": true },
          "locks": { "platformResale": {{(platformResale ? "true" : "false")}}, "platformCatalogue": {{(platformCatalogue ? "true" : "false")}} },
          "warnings": [] }
        """);

    private static ApiException Refusal(HttpStatusCode status, string code, string message = "Refusé.") =>
        new(new ApiError { Code = code, Message = message }, status);

    private sealed class FakeChannelsService : IProductChannelsService
    {
        public JObject? Current { get; set; }
        public Exception? GetError { get; set; }
        public Exception? SetError { get; set; }
        public List<(int Id, string Key, bool Value)> Sets { get; } = new();
        public int Gets { get; private set; }

        public Task<JObject?> GetAsync(int productId)
        {
            Gets++;
            return GetError != null ? Task.FromException<JObject?>(GetError) : Task.FromResult(Current);
        }

        public Task<JObject?> SetAsync(int productId, string key, bool value)
        {
            Sets.Add((productId, key, value));
            if (SetError != null)
                return Task.FromException<JObject?>(SetError);
            var next = (JObject)Current!.DeepClone();
            next["settings"]![key] = value;
            Current = next;
            return Task.FromResult<JObject?>(next);
        }
    }

    private static async Task<(ProductChannelsViewModel Vm, FakeChannelsService Service, FakeDialogService Dialog)> Loaded(JObject? sheet)
    {
        var service = new FakeChannelsService { Current = sheet };
        var dialog = new FakeDialogService();
        var vm = new ProductChannelsViewModel(service, dialog);
        await vm.LoadAsync(17);
        return (vm, service, dialog);
    }

    // ---- Lecture ----

    [Fact]
    public void Parse_reads_settings_and_locks()
    {
        var channels = ProductChannels.Parse(Sheet(isWeb: true, isPos: false));
        Assert.NotNull(channels);
        Assert.True(channels!.IsWeb);
        Assert.False(channels.IsPos);
        Assert.False(channels.WebLocked);
        Assert.False(channels.PosLocked);
        Assert.Equal(string.Empty, channels.LockText);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{ "settings": null }""")]
    [InlineData("""{ "settings": { "isWeb": "oui", "isPos": true } }""")]
    [InlineData("""{ "settings": { "isPos": true } }""")]
    public void Parse_tolerates_missing_or_broken_sheet(string json)
    {
        Assert.Null(ProductChannels.Parse(JToken.Parse(json)));
    }

    [Fact]
    public void Parse_without_locks_means_unlocked()
    {
        var channels = ProductChannels.Parse(JObject.Parse("""{ "settings": { "isWeb": true, "isPos": true } }"""));
        Assert.NotNull(channels);
        Assert.False(channels!.WebLocked);
        Assert.False(channels.PosLocked);
    }

    [Fact]
    public void Locks_platformResale_blocks_both_platformCatalogue_blocks_web_only()
    {
        var resale = ProductChannels.Parse(Sheet(platformResale: true))!;
        Assert.True(resale.WebLocked);
        Assert.True(resale.PosLocked);
        Assert.Contains("plateforme", resale.LockText);

        var catalogue = ProductChannels.Parse(Sheet(platformCatalogue: true))!;
        Assert.True(catalogue.WebLocked);
        Assert.False(catalogue.PosLocked);
        Assert.Contains("web", catalogue.LockText);
    }

    [Fact]
    public async Task Load_shows_current_state()
    {
        var (vm, _, _) = await Loaded(Sheet(isWeb: false, isPos: true));
        Assert.True(vm.IsLoaded);
        Assert.False(vm.IsWeb);
        Assert.True(vm.IsPos);
        Assert.True(vm.CanToggleWeb);
        Assert.True(vm.CanTogglePos);
        Assert.False(vm.NoAccess);
    }

    [Fact]
    public async Task Load_with_broken_sheet_hides_the_section()
    {
        var (vm, _, _) = await Loaded(JObject.Parse("""{ "product": { "id": 17 } }"""));
        Assert.False(vm.IsLoaded);
        Assert.False(vm.CanToggleWeb);
        Assert.False(vm.CanTogglePos);
    }

    [Fact]
    public async Task Load_with_null_answer_hides_the_section()
    {
        var (vm, _, _) = await Loaded(null);
        Assert.False(vm.IsLoaded);
    }

    [Fact]
    public async Task Load_refused_403_shows_a_plain_line_without_dialog()
    {
        var service = new FakeChannelsService { GetError = Refusal(HttpStatusCode.Forbidden, "MODE_FORBIDDEN") };
        var dialog = new FakeDialogService();
        var vm = new ProductChannelsViewModel(service, dialog);
        await vm.LoadAsync(17);
        Assert.False(vm.IsLoaded);
        Assert.True(vm.NoAccess);
        Assert.Equal(ProductChannelErrors.NoAccessText, vm.NoAccessText);
        Assert.Empty(dialog.ShownErrors);
        Assert.Empty(dialog.ShownInfos);
    }

    [Fact]
    public async Task Load_other_failure_hides_the_section_quietly()
    {
        var service = new FakeChannelsService { GetError = ApiException.NoConnection() };
        var dialog = new FakeDialogService();
        var vm = new ProductChannelsViewModel(service, dialog);
        await vm.LoadAsync(17);
        Assert.False(vm.IsLoaded);
        Assert.False(vm.NoAccess);
        Assert.Empty(dialog.ShownErrors);
    }

    [Fact]
    public async Task Locked_sheet_disables_the_switches()
    {
        var (vm, _, _) = await Loaded(Sheet(platformCatalogue: true));
        Assert.False(vm.CanToggleWeb);
        Assert.True(vm.CanTogglePos);
        Assert.True(vm.HasLockText);
    }

    // ---- Envoi ----

    [Fact]
    public async Task Turning_web_on_sends_only_isWeb_without_confirmation()
    {
        var (vm, service, dialog) = await Loaded(Sheet(isWeb: false, isPos: true));
        vm.IsWeb = true;
        await vm.LastChange;
        Assert.Equal(new[] { (17, "isWeb", true) }, service.Sets);
        Assert.Empty(dialog.ConfirmCalls);
        Assert.True(vm.IsWeb);
        Assert.True(vm.IsPos);
        Assert.False(vm.IsSending);
    }

    [Fact]
    public async Task Turning_web_off_asks_confirmation_then_sends()
    {
        var (vm, service, dialog) = await Loaded(Sheet(isWeb: true));
        dialog.ConfirmResult = true;
        vm.IsWeb = false;
        await vm.LastChange;
        Assert.Single(dialog.ConfirmCalls);
        Assert.Equal(ProductChannelsViewModel.ConfirmOfflineMessage, dialog.ConfirmCalls[0].Message);
        Assert.Equal(new[] { (17, "isWeb", false) }, service.Sets);
        Assert.False(vm.IsWeb);
    }

    [Fact]
    public async Task Turning_web_off_cancelled_restores_and_sends_nothing()
    {
        var (vm, service, dialog) = await Loaded(Sheet(isWeb: true));
        dialog.ConfirmResult = false;
        vm.IsWeb = false;
        await vm.LastChange;
        Assert.Empty(service.Sets);
        Assert.True(vm.IsWeb);
    }

    [Fact]
    public async Task Turning_pos_off_needs_no_confirmation()
    {
        var (vm, service, dialog) = await Loaded(Sheet(isPos: true));
        vm.IsPos = false;
        await vm.LastChange;
        Assert.Empty(dialog.ConfirmCalls);
        Assert.Equal(new[] { (17, "isPos", false) }, service.Sets);
        Assert.False(vm.IsPos);
    }

    [Fact]
    public async Task Refusal_409_restores_old_value_shows_text_and_rereads()
    {
        var (vm, service, dialog) = await Loaded(Sheet(isWeb: false));
        service.SetError = Refusal(HttpStatusCode.Conflict, "USE_PLATFORM_CATALOGUE");
        var getsBefore = service.Gets;
        vm.IsWeb = true;
        await vm.LastChange;
        Assert.False(vm.IsWeb);
        Assert.Equal(new[] { "Ce produit se règle dans le catalogue de la plateforme." }, dialog.ShownInfos);
        Assert.Empty(dialog.ShownErrors);
        Assert.Equal(getsBefore + 1, service.Gets);
        Assert.False(vm.IsSending);
    }

    [Fact]
    public async Task Refusal_PRODUCT_LOCKED_has_its_own_text()
    {
        var (vm, service, dialog) = await Loaded(Sheet(isPos: true));
        service.SetError = Refusal(HttpStatusCode.Conflict, "PRODUCT_LOCKED");
        vm.IsPos = false;
        await vm.LastChange;
        Assert.True(vm.IsPos);
        Assert.Contains("plateforme", Assert.Single(dialog.ShownInfos));
    }

    [Fact]
    public async Task Refusal_403_restores_and_says_so_plainly()
    {
        var (vm, service, dialog) = await Loaded(Sheet(isPos: true));
        service.SetError = Refusal(HttpStatusCode.Forbidden, "MODE_FORBIDDEN", "Forbidden");
        vm.IsPos = false;
        await vm.LastChange;
        Assert.True(vm.IsPos);
        Assert.Equal(new[] { ProductChannelErrors.NoAccessText }, dialog.ShownInfos);
    }

    [Fact]
    public async Task Refusal_422_shows_first_field_message()
    {
        var (vm, service, dialog) = await Loaded(Sheet(isWeb: false));
        var error = new ApiError { Code = "VALIDATION_FAILED", Message = "Saisie refusée." };
        error.Errors.Add(new ApiValidationError { Path = "isWeb", Message = "Ajoutez d'abord une variante vendable." });
        service.SetError = new ApiException(error, HttpStatusCode.UnprocessableEntity);
        vm.IsWeb = true;
        await vm.LastChange;
        Assert.False(vm.IsWeb);
        Assert.Equal(new[] { "Ajoutez d'abord une variante vendable." }, dialog.ShownInfos);
    }

    [Fact]
    public async Task Unknown_refusal_uses_server_message_dialog()
    {
        var (vm, service, dialog) = await Loaded(Sheet(isWeb: false));
        service.SetError = Refusal(HttpStatusCode.InternalServerError, "SERVER_ERROR", "Erreur du serveur.");
        vm.IsWeb = true;
        await vm.LastChange;
        Assert.False(vm.IsWeb);
        Assert.Single(dialog.ShownErrors);
        Assert.Empty(dialog.ShownInfos);
    }

    [Fact]
    public async Task Network_failure_restores_and_rereads_real_state()
    {
        var (vm, service, dialog) = await Loaded(Sheet(isWeb: false));
        service.SetError = new HttpRequestException("coupure");
        // Le serveur a pu écrire malgré la coupure : la relecture donne l'état réel.
        service.Current = Sheet(isWeb: true);
        vm.IsWeb = true;
        await vm.LastChange;
        Assert.Single(dialog.ShownErrors);
        Assert.True(vm.IsWeb);
    }

    [Fact]
    public async Task Locked_switch_change_is_reverted_without_sending()
    {
        var (vm, service, _) = await Loaded(Sheet(isWeb: false, platformResale: true));
        vm.IsWeb = true;
        await vm.LastChange;
        Assert.Empty(service.Sets);
        Assert.False(vm.IsWeb);
    }

    [Fact]
    public async Task Server_answer_is_applied_after_success()
    {
        var (vm, service, _) = await Loaded(Sheet(isWeb: false, isPos: false));
        vm.IsPos = true;
        await vm.LastChange;
        Assert.True(vm.IsPos);
        Assert.False(vm.IsWeb);
        Assert.Single(service.Sets);
    }

    // ---- Service ----

    [Fact]
    public async Task Service_patches_catalogue_route_with_the_single_key()
    {
        var http = new FakeHttpService { ResultToReturn = Sheet(isWeb: true) };
        var service = new ProductChannelsService(http);
        await service.SetAsync(17, ProductChannelsService.KeyWeb, true);
        var (url, data) = Assert.Single(http.PostedAuthData);
        Assert.Equal("site/catalogue/articles/17?locale=fr", url);
        Assert.Equal("""{"isWeb":true}""", JsonConvert.SerializeObject(data));
    }

    [Fact]
    public async Task Service_reads_catalogue_sheet()
    {
        var http = new FakeHttpService { ResultToReturn = Sheet() };
        var service = new ProductChannelsService(http);
        var sheet = await service.GetAsync(17);
        Assert.Equal("site/catalogue/articles/17?locale=fr", Assert.Single(http.RequestedUrls));
        Assert.NotNull(ProductChannels.Parse(sheet));
    }

    [Fact]
    public async Task Service_refuses_any_other_key()
    {
        var service = new ProductChannelsService(new FakeHttpService());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.SetAsync(17, "saleEnabled", true));
    }
}
