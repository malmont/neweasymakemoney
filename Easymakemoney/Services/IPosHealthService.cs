using Newtonsoft.Json.Linq;

namespace Easymakemoney.Services
{
    /// <summary>Santé de la caisse, en lecture seule (écran « Santé de la caisse », vignette caisse.sante).</summary>
    public interface IPosHealthService
    {
        /// <summary>GET /api/pos/health.</summary>
        Task<PosHealth> GetAsync();
    }

    public class PosHealthService : IPosHealthService
    {
        private readonly IHttpService _httpService;

        public PosHealthService(IHttpService httpService)
        {
            _httpService = httpService;
        }

        public async Task<PosHealth> GetAsync() =>
            PosHealth.Read(await _httpService.GetAsync<JObject?>("pos/health"));
    }
}
