using Newtonsoft.Json.Linq;

namespace Easymakemoney.Services
{
    /// <summary>« Mes achats » (lot LISIBILITÉ-B), en lecture seule, gérant seulement.</summary>
    public interface IPurchaseHealthService
    {
        /// <summary>GET /api/gestion/achats/sante?months=… (1 à 24 mois jusqu'à aujourd'hui).</summary>
        Task<PurchaseHealth> GetAsync(int months);
    }

    public class PurchaseHealthService : IPurchaseHealthService
    {
        /// <summary>L'application est en français, comme les autres appels.</summary>
        private const string Locale = "fr";

        private readonly IHttpService _httpService;

        public PurchaseHealthService(IHttpService httpService)
        {
            _httpService = httpService;
        }

        public async Task<PurchaseHealth> GetAsync(int months) =>
            PurchaseHealth.Read(await _httpService.GetAsync<JObject?>($"gestion/achats/sante?months={Math.Clamp(months, 1, 24)}&locale={Locale}"));
    }
}
