using Newtonsoft.Json.Linq;

namespace Easymakemoney.Services
{
    /// <summary>Commandes en ligne à expédier et en route (écran « Commandes à expédier », vignette commandes.a_expedier).</summary>
    public interface IOrdersToShipService
    {
        /// <summary>GET /api/site/commandes/a-traiter?limit=100.</summary>
        Task<OrdersToShipList> GetAsync();

        /// <summary>POST /api/site/commandes/{id}/expedier { carrier, trackingNumber?, trackingUrl?, notify }.</summary>
        Task<OrderShipResult> ShipAsync(int orderId, ShipFormInput input);

        /// <summary>POST /api/site/commandes/{id}/livree, sans corps.</summary>
        Task MarkDeliveredAsync(int orderId);
    }

    public class OrdersToShipService : IOrdersToShipService
    {
        private readonly IHttpService _httpService;

        public OrdersToShipService(IHttpService httpService)
        {
            _httpService = httpService;
        }

        public async Task<OrdersToShipList> GetAsync() =>
            OrdersToShipList.Read(await _httpService.GetAsync<JObject?>($"site/commandes/a-traiter?limit={OrdersToShipList.Limit}"));

        public async Task<OrderShipResult> ShipAsync(int orderId, ShipFormInput input) =>
            OrderShipResult.Read(await _httpService.PostAsyncWithAuth<JObject?>($"site/commandes/{orderId}/expedier", input.Body()));

        public async Task MarkDeliveredAsync(int orderId) =>
            await _httpService.PostAsyncWithAuth<JObject?>($"site/commandes/{orderId}/livree", null!);
    }
}
