using System.Globalization;
using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Api;
using Easymakemoney.Services;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Lists;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests;

/// <summary>
/// « Mes achats » (lot LISIBILITÉ-B, mobile) : GET /api/gestion/achats/sante, serveur en ligne au train 367. Réponse réelle de demo
/// du 17/12/2026 (raccourcie par le serveur à 2 commandes et 3 articles), puis variantes : absent, null, cassé, 403, 429, chaque état.
/// Mots alignés sur la gestion web.
/// </summary>
[Collection("SiteCurrency")]
public sealed class MesAchatsTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public MesAchatsTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-CA");
        SiteCurrency.Reset();
        SiteCurrency.SetCurrency("CAD");
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    private static string Plain(string text) => text.Replace('\u00A0', ' ').Replace('\u202F', ' ');

    public const string DemoJson = """
    {
     "range": {"from": "2026-06-18", "to": "2026-12-17"},
     "currency": "CAD",
     "pricesIncludeTax": false,
     "stock": {"costValue": 3335444, "unknownCostItems": 7, "unknownCostSaleValue": 145400},
     "orders": [
      {"id": 21, "name": "Facture DL-2026-1215 — Distribution Laurentides", "supplier": "Distribution Laurentides", "date": "2026-12-15",
       "receivedAt": "2026-12-15", "receptionApproximate": false, "invested": 300000, "received": 114, "sold": 0, "gone": 0, "remaining": 114,
       "soldPercent": 0, "revenue": 0, "marginRealized": 0, "recovered": 0, "recoveredPercent": 0,
       "ifAllSold": {"revenue": 529279, "margin": 229279}, "sellOutDate": null, "soldOut": false, "state": "new",
       "watch": {"productId": 1, "name": "Casquette brodée", "remaining": 17, "lastSaleAt": "2026-10-29"}},
      {"id": 15, "name": "Facture AN-2026-0457 — Atelier Nord Textile", "supplier": "Atelier Nord Textile", "date": "2026-11-05",
       "receivedAt": "2026-11-09", "receptionApproximate": false, "invested": 39800, "received": 7, "sold": 0, "gone": 0, "remaining": 7,
       "soldPercent": 0, "revenue": 0, "marginRealized": 0, "recovered": 0, "recoveredPercent": 0,
       "ifAllSold": {"revenue": 98300, "margin": 58500}, "sellOutDate": "2027-06-05", "soldOut": false, "state": "slow",
       "watch": {"productId": 25, "name": "Robe d'été en lin", "remaining": 6, "lastSaleAt": "2026-12-15"}}
     ],
     "dormant": {"count": 21, "costValue": 1619360, "unknownCostCount": 0, "items": [
       {"productId": 23, "name": "Jean coupe droite brut", "stock": 34, "costValue": 185130, "lastSaleAt": "2026-03-08", "firstEntryAt": "2025-12-05"},
       {"productId": 14, "name": "Panier bio de la semaine", "stock": 87, "costValue": 178350, "lastSaleAt": null, "firstEntryAt": "2026-10-08"},
       {"productId": 22, "name": "Chemise en flanelle à carreaux", "stock": 28, "costValue": 100100, "lastSaleAt": "2026-01-15", "firstEntryAt": "2026-01-12"}]},
     "caveats": ["UNKNOWN_COST", "STOCK_NOT_FROM_ORDERS", "RECEPTION_DATE_APPROXIMATE"]
    }
    """;

    private static PurchaseHealth Demo() => PurchaseHealth.Read(JToken.Parse(DemoJson));

    private static PurchaseOrderHealth Order(string json) => PurchaseOrderHealth.Read(JObject.Parse(json), "CAD");

    // ── Lecture de la réponse réelle ─────────────────────────────────────────

    [Fact]
    public void Demo_Stock_AndRange()
    {
        var health = Demo();

        Assert.Equal("du 18/06/2026 au 17/12/2026", health.RangeText);
        Assert.Equal("33 354,44 $", Plain(health.StockValueText));
        Assert.Equal("7 articles en stock sans coût (valeur au prix de vente 1 454,00 $)", Plain(health.UnknownCostText));
    }

    [Fact]
    public void Demo_NewOrder_Card()
    {
        var order = Demo().Orders[0];

        Assert.Equal("Facture DL-2026-1215 — Distribution Laurentides", order.Title);
        Assert.False(order.HasSupplier); // le fournisseur est déjà dans le nom
        Assert.Equal("Nouvelle", order.StateText);
        Assert.Equal("reçue le 15/12/2026", order.ReceivedText);
        Assert.Equal("Investi : 3 000,00 $", Plain(order.InvestedText));
        Assert.Equal("Vendu 0 % (0 sur 114 pièces)", Plain(order.SoldText));
        Assert.Equal("Remboursé 0 % (marge réalisée 0,00 $)", Plain(order.RecoveredText));
        Assert.Equal("Si tout est vendu : ventes 5 292,79 $, marge 2 292,79 $", Plain(order.IfAllSoldText));
        Assert.Equal("Pas de vente ces 30 derniers jours", order.SellOutText);
        Assert.Equal("À surveiller : Casquette brodée, 17 restantes, dernière vente le 29/10/2026", order.WatchText);
    }

    [Fact]
    public void Demo_SlowOrder_SellsOutLater()
    {
        var order = Demo().Orders[1];

        Assert.Equal("Se vend lentement", order.StateText);
        Assert.Equal(PrevRules.ColorOf("orange"), order.StateColor);
        Assert.Equal("Tout vendu vers le 05/06/2027", order.SellOutText);
        Assert.Equal("Vendu 0 % (0 sur 7 pièces)", Plain(order.SoldText));
    }

    [Fact]
    public void Demo_Dormant_Block()
    {
        var health = Demo();

        Assert.Equal("21 articles, 16 193,60 $ bloqués", Plain(health.DormantSummaryText));
        Assert.False(health.HasDormantUnknownCost);
        Assert.False(health.HasNoDormant);
        Assert.Equal(3, health.DormantItems.Count);
        var jean = health.DormantItems[0];
        Assert.Equal("Stock : 34", jean.StockText);
        Assert.Equal("Argent bloqué : 1 851,30 $", Plain(jean.CostText));
        Assert.Equal("Dernière vente le 08/03/2026", jean.LastSaleText);
        Assert.Equal("Entré le 05/12/2025", jean.EntryText);
        Assert.Equal("Jamais vendu", health.DormantItems[1].LastSaleText);
    }

    [Fact]
    public void Demo_Caveats_Translated()
    {
        var texts = Demo().CaveatTexts;

        Assert.Equal(3, texts.Count);
        Assert.Contains("Certains articles n'ont pas de coût d'achat : les valeurs et les marges sont incomplètes.", texts);
        Assert.Contains("Une partie du stock ne vient d'aucune commande enregistrée.", texts);
        Assert.Contains("Certaines dates de réception sont approximatives.", texts);
    }

    [Fact]
    public void Caveats_UnknownCode_IsHidden_TaxCode_IsTranslated()
    {
        var health = PurchaseHealth.Read(JToken.Parse("""{ "caveats": ["SOMETHING_NEW", "PRICES_INCLUDE_TAX", null, 3] }"""));

        Assert.Equal(new[] { "« Si tout est vendu » compte les prix affichés, taxes comprises ; les ventes sont hors taxes." }, health.CaveatTexts);
    }

    // ── États ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("new", "Nouvelle", null)]
    [InlineData("selling", "Se vend bien", "green")]
    [InlineData("slow", "Se vend lentement", "orange")]
    [InlineData("dormant", "Dort", "red")]
    [InlineData("sold_out", "Tout vendu", "green")]
    public void States_WordAndColor(string state, string word, string? color)
    {
        Assert.Equal(word, PurchaseOrderHealth.StateLabel(state));
        Assert.Equal(PrevRules.ColorOf(color), PurchaseOrderHealth.StateColorFor(state));
    }

    [Fact]
    public void State_Unknown_NoBadge()
    {
        var order = Order("""{ "name": "A", "state": "later" }""");

        Assert.False(order.HasState);
    }

    [Fact]
    public void SoldOut_SaysAllSold_AndNoWatch()
    {
        var order = Order("""{ "name": "A", "state": "sold_out", "soldOut": true, "sellOutDate": null, "watch": null, "soldPercent": 100, "sold": 7, "received": 7 }""");

        Assert.Equal("Tout vendu", order.SellOutText);
        Assert.False(order.HasWatch);
        Assert.Equal("Vendu 100 % (7 sur 7 pièces)", Plain(order.SoldText));
    }

    [Fact]
    public void Approximate_Reception_SaysEnviron()
    {
        var order = Order("""{ "name": "A", "receivedAt": "2026-11-09", "receptionApproximate": true }""");

        Assert.Equal("reçue environ le 09/11/2026", order.ReceivedText);
    }

    [Fact]
    public void MarginRealized_Null_RecoveredWithoutMargin()
    {
        var order = Order("""{ "name": "A", "recoveredPercent": 112.5, "marginRealized": null }""");

        Assert.Equal("Remboursé 112,5 %", Plain(order.RecoveredText));
    }

    [Fact]
    public void Watch_NeverSold_OneLeft()
    {
        var order = Order("""{ "name": "A", "watch": { "name": "Bonnet", "remaining": 1, "lastSaleAt": null } }""");

        Assert.Equal("À surveiller : Bonnet, 1 restante, jamais vendu", order.WatchText);
    }

    [Fact]
    public void Supplier_Shown_WhenNotInTheName()
    {
        var order = Order("""{ "name": "Facture 12", "supplier": "Atelier Nord" }""");

        Assert.Equal("Atelier Nord", order.SupplierText);
    }

    // ── Lecture tolérante ───────────────────────────────────────────────────

    [Fact]
    public void Broken_Fields_LineDisappears_CardStays()
    {
        var order = Order("""
        { "name": "Facture X", "invested": "beaucoup", "soldPercent": {}, "recoveredPercent": [], "ifAllSold": 12,
          "receivedAt": "hier", "sellOutDate": 5, "watch": "Casquette", "state": 3 }
        """);

        Assert.Equal("Facture X", order.Title);
        Assert.False(order.HasInvested);
        Assert.False(order.HasSold);
        Assert.False(order.HasRecovered);
        Assert.False(order.HasIfAllSold);
        Assert.False(order.HasReceived);
        Assert.False(order.HasWatch);
        Assert.False(order.HasState);
        Assert.Equal("Pas de vente ces 30 derniers jours", order.SellOutText);
    }

    [Fact]
    public void IfAllSold_WithoutMargin_ShowsSales()
    {
        var order = Order("""{ "name": "A", "ifAllSold": { "revenue": 10000, "margin": null } }""");

        Assert.Equal("Si tout est vendu : ventes 100,00 $", Plain(order.IfAllSoldText));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"texte\"")]
    [InlineData("{}")]
    public void Root_AbsentOrBroken_EmptyScreen_NoCrash(string json)
    {
        var health = PurchaseHealth.Read(JToken.Parse(json));

        Assert.False(health.HasStockValue);
        Assert.False(health.HasUnknownCost);
        Assert.False(health.HasRangeText);
        Assert.True(health.HasNoOrders);
        Assert.True(health.HasNoDormant);
        Assert.Empty(health.CaveatTexts);
    }

    [Fact]
    public void Root_Null_Token()
    {
        Assert.True(PurchaseHealth.Read(null).HasNoOrders);
    }

    [Fact]
    public void Orders_And_Items_BrokenEntries_Skipped()
    {
        var health = PurchaseHealth.Read(JToken.Parse("""
        { "orders": [ 3, null, { "name": "Bonne" } ],
          "dormant": { "count": 2, "costValue": null, "unknownCostCount": 1, "items": [ { "name": "" }, "x", { "name": "Pull", "costValue": null, "stock": null } ] } }
        """));

        Assert.Single(health.Orders);
        Assert.Single(health.DormantItems);
        Assert.Equal("2 articles", health.DormantSummaryText);
        Assert.Equal("1 article qui dort n'a pas de coût connu : l'argent bloqué est incomplet.", health.DormantUnknownCostText);
        Assert.Equal("Argent bloqué : coût inconnu", health.DormantItems[0].CostText);
        Assert.False(health.DormantItems[0].HasStock);
    }

    [Fact]
    public void Dormant_None_SaysSo()
    {
        var health = PurchaseHealth.Read(JToken.Parse("""{ "dormant": { "count": 0, "costValue": 0, "items": [] } }"""));

        Assert.True(health.HasNoDormant);
    }

    [Fact]
    public void UnknownCost_Zero_Hidden_One_Singular()
    {
        Assert.False(PurchaseHealth.Read(JToken.Parse("""{ "stock": { "costValue": 0, "unknownCostItems": 0 } }""")).HasUnknownCost);
        Assert.Equal("1 article en stock sans coût",
            PurchaseHealth.Read(JToken.Parse("""{ "stock": { "unknownCostItems": 1, "unknownCostSaleValue": null } }""")).UnknownCostText);
    }

    // ── Écran ────────────────────────────────────────────────────────────────

    private sealed class FakePurchaseHealth : IPurchaseHealthService
    {
        public List<int> Months { get; } = new();
        public PurchaseHealth Health { get; set; } = Demo();
        public Exception? Error { get; set; }

        public Task<PurchaseHealth> GetAsync(int months)
        {
            Months.Add(months);
            return Error != null ? Task.FromException<PurchaseHealth>(Error) : Task.FromResult(Health);
        }
    }

    private static ApiException Api(HttpStatusCode status, string json) => new(ApiError.FromHttpResponse(json, status, null), status);

    [Fact]
    public async Task Screen_Loads_SixMonthsByDefault()
    {
        var service = new FakePurchaseHealth();
        var vm = new PurchaseHealthViewModel(service, new FakeDialogService());

        await vm.LoadAsync();

        Assert.Equal(new[] { 6 }, service.Months);
        Assert.True(vm.HasHealth);
        Assert.Equal(2, vm.Orders.Count);
        Assert.Equal(3, vm.DormantItems.Count);
        Assert.Equal(3, vm.Caveats.Count);
        Assert.True(vm.HasCaveats);
        Assert.False(vm.HasNotice);
        Assert.Equal(new[] { 1, 3, 6, 12, 24 }, vm.Ranges.Select(range => range.Months));
        Assert.Equal("6 mois", vm.SelectedRange.Label);
    }

    [Fact]
    public async Task Screen_ChangingTheRange_Reloads()
    {
        var service = new FakePurchaseHealth();
        var vm = new PurchaseHealthViewModel(service, new FakeDialogService());
        await vm.LoadAsync();

        vm.SelectedRange = vm.Ranges.First(range => range.Months == 12);
        await Task.Yield();

        Assert.Equal(new[] { 6, 12 }, service.Months);
    }

    [Fact]
    public async Task Screen_Forbidden_IsForTheManager_NoDialog()
    {
        var dialogs = new FakeDialogService();
        var vm = new PurchaseHealthViewModel(new FakePurchaseHealth { Error = Api(HttpStatusCode.Forbidden, """{ "code": "MODE_FORBIDDEN" }""") }, dialogs);

        await vm.LoadAsync();

        Assert.Equal("Réservé au gérant.", vm.Notice);
        Assert.False(vm.HasHealth);
        Assert.Empty(vm.Orders);
        Assert.Empty(dialogs.ShownErrors);
    }

    [Fact]
    public async Task Screen_TooManyRequests_AsksToWait()
    {
        var dialogs = new FakeDialogService();
        var vm = new PurchaseHealthViewModel(new FakePurchaseHealth { Error = Api((HttpStatusCode)429, """{ "code": "TOO_MANY_REQUESTS" }""") }, dialogs);

        await vm.LoadAsync();

        Assert.Equal(PurchaseHealth.TooManyRequestsText, vm.Notice);
        Assert.Empty(dialogs.ShownErrors);
    }

    [Fact]
    public async Task Screen_Offline_SaysSo()
    {
        var vm = new PurchaseHealthViewModel(new FakePurchaseHealth { Error = ApiException.NoConnection() }, new FakeDialogService());

        await vm.LoadAsync();

        Assert.Equal(PurchaseHealthViewModel.OfflineText, vm.Notice);
    }

    [Fact]
    public async Task Screen_OtherError_ShowsTheDialog()
    {
        var dialogs = new FakeDialogService();
        var vm = new PurchaseHealthViewModel(new FakePurchaseHealth { Error = new InvalidOperationException("boum") }, dialogs);

        await vm.LoadAsync();

        Assert.Single(dialogs.ShownErrors);
        Assert.False(vm.HasHealth);
    }

    [Fact]
    public async Task Screen_AfterAnError_ASuccessClearsTheNotice()
    {
        var service = new FakePurchaseHealth { Error = Api((HttpStatusCode)429, "{}") };
        var vm = new PurchaseHealthViewModel(service, new FakeDialogService());
        await vm.LoadAsync();

        service.Error = null;
        await vm.LoadAsync();

        Assert.False(vm.HasNotice);
        Assert.True(vm.HasHealth);
    }

    [Fact]
    public async Task Service_AsksMonths_InFrench_Clamped()
    {
        var http = new FakeHttpService { ResultToReturn = JObject.Parse(DemoJson) };
        var service = new PurchaseHealthService(http);

        var health = await service.GetAsync(6);
        await service.GetAsync(99);

        Assert.Equal(new[] { "gestion/achats/sante?months=6&locale=fr", "gestion/achats/sante?months=24&locale=fr" }, http.RequestedUrls);
        Assert.Equal(2, health.Orders.Count);
    }
}
