using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Services;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.ViewModels.Lists;
using Xunit;
using static Easymakemoney.Tests.Models.TileScreensTests;

namespace Easymakemoney.Tests.ViewModels;

/// <summary>Écrans ouverts depuis les vignettes : « Commandes à expédier », « Réservations en attente », « Santé de la caisse ».</summary>
public class TileScreensViewModelTests
{
    private sealed class FakeOrders : IOrdersToShipService
    {
        public Queue<OrdersToShipList> Lists { get; } = new();
        public OrdersToShipList Default { get; set; } = new()
        {
            ToShip = new() { new OrderToShip { Id = 1, Reference = "WEB-1", Currency = "CAD" } },
            InTransit = new() { new OrderToShip { Id = 2, Reference = "WEB-2", Currency = "CAD" } },
            ToShipCount = 1,
            InTransitCount = 1,
        };
        public Exception? LoadError { get; set; }
        public Exception? ActionError { get; set; }
        public int Loads { get; private set; }
        public List<(int Id, ShipFormInput Input)> Shipped { get; } = new();
        public List<int> Delivered { get; } = new();
        public TaskCompletionSource? Gate { get; set; }

        public Task<OrdersToShipList> GetAsync()
        {
            Loads++;
            if (LoadError != null)
                return Task.FromException<OrdersToShipList>(LoadError);
            return Task.FromResult(Lists.Count > 0 ? Lists.Dequeue() : Default);
        }

        public async Task<OrderShipResult> ShipAsync(int orderId, ShipFormInput input)
        {
            Shipped.Add((orderId, input));
            if (Gate != null)
                await Gate.Task;
            if (ActionError != null)
                throw ActionError;
            return new OrderShipResult { Shipped = true, Notified = input.Notify };
        }

        public Task MarkDeliveredAsync(int orderId)
        {
            Delivered.Add(orderId);
            return ActionError != null ? Task.FromException(ActionError) : Task.CompletedTask;
        }
    }

    // ── Commandes à expédier ────────────────────────────────────────────────

    [Fact]
    public async Task Orders_Load_FillsBothSections()
    {
        var service = new FakeOrders();
        var vm = new OrdersToShipViewModel(service, new FakeDialogService());

        await vm.LoadAsync();

        Assert.Single(vm.ToShip);
        Assert.Single(vm.InTransit);
        Assert.Equal("À expédier (1)", vm.ToShipHeader);
        Assert.Equal("En route (1)", vm.InTransitHeader);
        Assert.True(vm.CanWrite);
        Assert.True(vm.ShowSections);
    }

    [Fact]
    public async Task Orders_ReadOnlyAnswer_HidesTheButtons()
    {
        var service = new FakeOrders();
        service.Lists.Enqueue(new OrdersToShipList { ReadOnly = true, ToShip = service.Default.ToShip });
        var vm = new OrdersToShipViewModel(service, new FakeDialogService());

        await vm.LoadAsync();
        vm.OpenShipFormCommand.Execute(vm.ToShip[0]);

        Assert.True(vm.IsReadOnly);
        Assert.False(vm.CanWrite);
        Assert.False(vm.IsShipFormOpen);
    }

    [Fact]
    public async Task Orders_Load403_IsReadOnly()
    {
        var service = new FakeOrders { LoadError = Api(HttpStatusCode.Forbidden, """{ "error": "MODE_FORBIDDEN" }""") };
        var vm = new OrdersToShipViewModel(service, new FakeDialogService());

        await vm.LoadAsync();

        Assert.True(vm.IsReadOnly);
        Assert.Equal(OrderShippingErrors.ReadOnlyText, vm.Notice);
    }

    [Fact]
    public async Task Ship_LocalErrors_DoNotCallTheServer()
    {
        var service = new FakeOrders();
        var vm = new OrdersToShipViewModel(service, new FakeDialogService());
        await vm.LoadAsync();

        vm.OpenShipFormCommand.Execute(vm.ToShip[0]);
        vm.TrackingUrl = "suivi.test";
        await vm.ConfirmShipCommand.ExecuteAsync(null);

        Assert.Empty(service.Shipped);
        Assert.True(vm.HasCarrierError);
        Assert.True(vm.HasTrackingUrlError);
        Assert.True(vm.IsShipFormOpen);
        Assert.True(vm.Notify);
    }

    [Fact]
    public async Task Ship_Success_ClosesTheFormAndReloads()
    {
        var service = new FakeOrders();
        var dialogs = new FakeDialogService();
        var vm = new OrdersToShipViewModel(service, dialogs);
        await vm.LoadAsync();

        vm.OpenShipFormCommand.Execute(vm.ToShip[0]);
        vm.Carrier = "Postes Canada";
        vm.TrackingNumber = "123";
        await vm.ConfirmShipCommand.ExecuteAsync(null);

        var (id, input) = service.Shipped.Single();
        Assert.Equal(1, id);
        Assert.Equal("Postes Canada", input.Carrier);
        Assert.True(input.Notify);
        Assert.False(vm.IsShipFormOpen);
        Assert.Equal(new[] { "Commande marquée expédiée. Le client est prévenu." }, dialogs.ShownInfos);
        Assert.Equal(2, service.Loads);
    }

    [Fact]
    public async Task Ship_DoubleTap_SendsOnce()
    {
        var service = new FakeOrders { Gate = new TaskCompletionSource() };
        var vm = new OrdersToShipViewModel(service, new FakeDialogService());
        await vm.LoadAsync();
        vm.OpenShipFormCommand.Execute(vm.ToShip[0]);
        vm.Carrier = "UPS";

        var first = vm.ConfirmShipCommand.ExecuteAsync(null);
        await vm.ConfirmShipCommand.ExecuteAsync(null);
        Assert.True(vm.IsActing);
        service.Gate.SetResult();
        await first;

        Assert.Single(service.Shipped);
        Assert.False(vm.IsActing);
    }

    [Fact]
    public async Task Ship_Conflict_ShowsTheMessageAndReloads()
    {
        var service = new FakeOrders { ActionError = Api(HttpStatusCode.Conflict, """{ "error": "ALREADY_SHIPPED" }""") };
        var dialogs = new FakeDialogService();
        var vm = new OrdersToShipViewModel(service, dialogs);
        await vm.LoadAsync();

        vm.OpenShipFormCommand.Execute(vm.ToShip[0]);
        vm.Carrier = "UPS";
        await vm.ConfirmShipCommand.ExecuteAsync(null);

        Assert.False(vm.IsShipFormOpen);
        Assert.Equal(new[] { "Cette commande est déjà marquée expédiée." }, dialogs.ShownInfos);
        Assert.Equal(2, service.Loads);
    }

    [Fact]
    public async Task Ship_Validation_PutsTheMessagesOnTheFields()
    {
        var service = new FakeOrders
        {
            ActionError = Api(HttpStatusCode.UnprocessableEntity,
                """{ "error": "VALIDATION_FAILED", "errors": [ { "path": "trackingUrl", "message": "Adresse refusée." } ] }"""),
        };
        var vm = new OrdersToShipViewModel(service, new FakeDialogService());
        await vm.LoadAsync();

        vm.OpenShipFormCommand.Execute(vm.ToShip[0]);
        vm.Carrier = "UPS";
        vm.TrackingUrl = "https://ups.test/1";
        await vm.ConfirmShipCommand.ExecuteAsync(null);

        Assert.True(vm.IsShipFormOpen);
        Assert.Equal("Adresse refusée.", vm.TrackingUrlError);
        Assert.False(vm.HasCarrierError);
        Assert.Equal(1, service.Loads);
    }

    [Fact]
    public async Task Ship_RateLimited_StaysOnTheForm()
    {
        var service = new FakeOrders { ActionError = Api((HttpStatusCode)429, """{ "error": "RATE_LIMITED", "retryAfter": 12 }""") };
        var vm = new OrdersToShipViewModel(service, new FakeDialogService());
        await vm.LoadAsync();

        vm.OpenShipFormCommand.Execute(vm.ToShip[0]);
        vm.Carrier = "UPS";
        await vm.ConfirmShipCommand.ExecuteAsync(null);

        Assert.True(vm.IsShipFormOpen);
        Assert.Equal("Trop de tentatives. Veuillez patienter 12 secondes.", vm.FormError);
    }

    [Fact]
    public async Task Ship_Forbidden_SwitchesToReadOnly()
    {
        var service = new FakeOrders { ActionError = Api(HttpStatusCode.Forbidden, """{ "error": "FORBIDDEN" }""") };
        var vm = new OrdersToShipViewModel(service, new FakeDialogService());
        await vm.LoadAsync();

        vm.OpenShipFormCommand.Execute(vm.ToShip[0]);
        vm.Carrier = "UPS";
        await vm.ConfirmShipCommand.ExecuteAsync(null);

        Assert.True(vm.IsReadOnly);
        Assert.False(vm.IsShipFormOpen);
    }

    [Fact]
    public async Task Delivered_AsksFirst_ThenReloads()
    {
        var service = new FakeOrders();
        var dialogs = new FakeDialogService();
        var vm = new OrdersToShipViewModel(service, dialogs);
        await vm.LoadAsync();

        dialogs.ConfirmResults.Enqueue(false);
        await vm.MarkDeliveredCommand.ExecuteAsync(vm.InTransit[0]);
        Assert.Empty(service.Delivered);

        await vm.MarkDeliveredCommand.ExecuteAsync(vm.InTransit[0]);

        Assert.Equal(new[] { 2 }, service.Delivered);
        Assert.Equal(2, dialogs.ConfirmCalls.Count);
        Assert.Equal(new[] { OrdersToShipViewModel.DeliveredMessage }, dialogs.ShownInfos);
        Assert.Equal(2, service.Loads);
    }

    [Fact]
    public async Task Delivered_NotShipped_ReloadsWithTheFrenchMessage()
    {
        var service = new FakeOrders { ActionError = Api(HttpStatusCode.Conflict, """{ "error": "NOT_SHIPPED", "message": "Order not shipped" }""") };
        var dialogs = new FakeDialogService();
        var vm = new OrdersToShipViewModel(service, dialogs);
        await vm.LoadAsync();

        await vm.MarkDeliveredCommand.ExecuteAsync(vm.InTransit[0]);

        Assert.Equal(new[] { "Cette commande n'a pas encore été expédiée : elle ne peut pas être marquée livrée." }, dialogs.ShownInfos);
        Assert.Equal(2, service.Loads);
    }

    // ── Réservations en attente ─────────────────────────────────────────────

    private sealed class FakeReservations : IShopReservationService
    {
        public ShopReservationList List { get; set; } = new()
        {
            Items = new() { new ShopReservation { Id = 31, ServiceName = "Massage", ClientName = "Anne" } },
            Total = 1,
        };
        public Exception? LoadError { get; set; }
        public Exception? ActionError { get; set; }
        public int Loads { get; private set; }
        public List<(int Id, bool Accept)> Calls { get; } = new();

        public Task<ShopReservationList> GetPendingAsync()
        {
            Loads++;
            return LoadError != null ? Task.FromException<ShopReservationList>(LoadError) : Task.FromResult(List);
        }

        public Task<ShopReservationChange> AcceptAsync(int reservationId) => Act(reservationId, true);

        public Task<ShopReservationChange> RefuseAsync(int reservationId) => Act(reservationId, false);

        private Task<ShopReservationChange> Act(int id, bool accept)
        {
            Calls.Add((id, accept));
            return ActionError != null
                ? Task.FromException<ShopReservationChange>(ActionError)
                : Task.FromResult(new ShopReservationChange { Changed = true, EmailRequested = true });
        }
    }

    [Fact]
    public async Task Reservations_Empty_SaysSo()
    {
        var service = new FakeReservations { List = new ShopReservationList() };
        var vm = new ShopReservationsViewModel(service, new FakeDialogService());

        await vm.LoadAsync();

        Assert.Empty(vm.Items);
        Assert.Equal("Aucune réservation en attente.", vm.Notice);
    }

    [Theory]
    [InlineData(1, 1, "1 réservation en attente")]
    [InlineData(3, 3, "3 réservations en attente")]
    [InlineData(72, 50, "72 réservations en attente (50 affichées)")]
    [InlineData(0, 0, "")]
    public void Reservations_CountText(int total, int shown, string expected)
    {
        Assert.Equal(expected, ShopReservationsViewModel.Count(total, shown));
    }

    [Fact]
    public async Task Reservations_Accept_AsksThenReloads()
    {
        var service = new FakeReservations();
        var dialogs = new FakeDialogService();
        var vm = new ShopReservationsViewModel(service, dialogs);
        await vm.LoadAsync();

        await vm.AcceptCommand.ExecuteAsync(vm.Items[0]);

        Assert.Equal(new[] { (31, true) }, service.Calls);
        Assert.Equal("Accepter la réservation", dialogs.ConfirmCalls.Single().Title);
        Assert.Equal(new[] { "Réservation acceptée. Le client va recevoir un courriel." }, dialogs.ShownInfos);
        Assert.Equal(2, service.Loads);
    }

    [Fact]
    public async Task Reservations_Refuse_Cancelled_NothingSent()
    {
        var service = new FakeReservations();
        var dialogs = new FakeDialogService { ConfirmResult = false };
        var vm = new ShopReservationsViewModel(service, dialogs);
        await vm.LoadAsync();

        await vm.RefuseCommand.ExecuteAsync(vm.Items[0]);

        Assert.Empty(service.Calls);
        Assert.Equal(1, service.Loads);
    }

    [Fact]
    public async Task Reservations_AlreadyCancelled_ReloadsWithTheMessage()
    {
        var service = new FakeReservations { ActionError = Api(HttpStatusCode.Conflict, """{ "error": "RESERVATION_CANCELLED" }""") };
        var dialogs = new FakeDialogService();
        var vm = new ShopReservationsViewModel(service, dialogs);
        await vm.LoadAsync();

        await vm.RefuseCommand.ExecuteAsync(vm.Items[0]);

        Assert.Equal(new[] { "Cette réservation a déjà été annulée." }, dialogs.ShownInfos);
        Assert.Equal(2, service.Loads);
    }

    [Fact]
    public async Task Reservations_ModeForbidden_IsReadOnly()
    {
        var service = new FakeReservations { ActionError = Api(HttpStatusCode.Forbidden, """{ "error": "MODE_FORBIDDEN" }""") };
        var vm = new ShopReservationsViewModel(service, new FakeDialogService());
        await vm.LoadAsync();

        await vm.AcceptCommand.ExecuteAsync(vm.Items[0]);
        await vm.AcceptCommand.ExecuteAsync(vm.Items[0]);

        Assert.True(vm.IsReadOnly);
        Assert.False(vm.CanWrite);
        Assert.Single(service.Calls);
    }

    // ── Santé de la caisse ──────────────────────────────────────────────────

    private sealed class FakeHealth : IPosHealthService
    {
        public PosHealth Health { get; set; } = new() { Status = "ok" };
        public Exception? Error { get; set; }

        public Task<PosHealth> GetAsync() => Error != null ? Task.FromException<PosHealth>(Error) : Task.FromResult(Health);
    }

    [Fact]
    public async Task Health_Load_ShowsTheStateAndChecks()
    {
        var service = new FakeHealth
        {
            Health = new PosHealth
            {
                Status = "critical",
                Reconcile = new PosReconcile { MinutesAgo = 5 },
                Checks = new() { new PosHealthCheck { Code = "OFFLINE", Level = "critical" } },
            },
        };
        var vm = new PosHealthViewModel(service, new FakeDialogService());

        await vm.LoadAsync();

        Assert.True(vm.HasHealth);
        Assert.True(vm.HasReconcile);
        Assert.Single(vm.Checks);
        Assert.False(vm.HasNoCheck);
        Assert.Equal("Critique", vm.Health!.StatusText);
    }

    [Fact]
    public async Task Health_NoCheck_SaysSo()
    {
        var vm = new PosHealthViewModel(new FakeHealth(), new FakeDialogService());

        await vm.LoadAsync();

        Assert.True(vm.HasNoCheck);
        Assert.False(vm.HasReconcile);
    }

    [Fact]
    public async Task Health_Forbidden_IsForTheManager()
    {
        var dialogs = new FakeDialogService();
        var vm = new PosHealthViewModel(new FakeHealth { Error = Api(HttpStatusCode.Forbidden, """{ "error": "FORBIDDEN" }""") }, dialogs);

        await vm.LoadAsync();

        Assert.Equal("Réservé au gérant.", vm.Notice);
        Assert.False(vm.HasHealth);
        Assert.Empty(dialogs.ShownErrors);
    }

    [Fact]
    public async Task Health_Offline_SaysSo()
    {
        var vm = new PosHealthViewModel(new FakeHealth { Error = ApiException.NoConnection() }, new FakeDialogService());

        await vm.LoadAsync();

        Assert.Equal(PosHealthViewModel.OfflineText, vm.Notice);
    }
}
