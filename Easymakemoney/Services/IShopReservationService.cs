using Newtonsoft.Json.Linq;

namespace Easymakemoney.Services
{
    /// <summary>Réservations de la boutique en attente (écran « Réservations en attente », vignette reservations).</summary>
    public interface IShopReservationService
    {
        /// <summary>GET /api/site/reservations-boutique?status=pending&amp;limit=50.</summary>
        Task<ShopReservationList> GetPendingAsync();

        /// <summary>POST /api/site/reservations-boutique/{id}/confirmer, sans corps.</summary>
        Task<ShopReservationChange> AcceptAsync(int reservationId);

        /// <summary>POST /api/site/reservations-boutique/{id}/annuler, sans corps.</summary>
        Task<ShopReservationChange> RefuseAsync(int reservationId);
    }

    public class ShopReservationService : IShopReservationService
    {
        private readonly IHttpService _httpService;

        public ShopReservationService(IHttpService httpService)
        {
            _httpService = httpService;
        }

        public async Task<ShopReservationList> GetPendingAsync() =>
            ShopReservationList.Read(await _httpService.GetAsync<JObject?>($"site/reservations-boutique?status=pending&limit={ShopReservationList.Limit}"));

        public async Task<ShopReservationChange> AcceptAsync(int reservationId) =>
            ShopReservationChange.Read(await _httpService.PostAsyncWithAuth<JObject?>($"site/reservations-boutique/{reservationId}/confirmer", null!));

        public async Task<ShopReservationChange> RefuseAsync(int reservationId) =>
            ShopReservationChange.Read(await _httpService.PostAsyncWithAuth<JObject?>($"site/reservations-boutique/{reservationId}/annuler", null!));
    }
}
