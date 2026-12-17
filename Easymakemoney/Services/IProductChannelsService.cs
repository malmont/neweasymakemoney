using Newtonsoft.Json.Linq;

namespace Easymakemoney.Services
{
    /// <summary>Mise en ligne d'un article (web et appli client, caisse) : fiche du catalogue du site (lot EN-LIGNE-CANAUX).</summary>
    public interface IProductChannelsService
    {
        /// <summary>GET /api/site/catalogue/articles/{id}?locale=fr : la fiche (settings, locks).</summary>
        Task<JObject?> GetAsync(int productId);

        /// <summary>PATCH /api/site/catalogue/articles/{id}?locale=fr avec la seule clé changée (isWeb ou isPos) : la nouvelle fiche.</summary>
        Task<JObject?> SetAsync(int productId, string key, bool value);
    }
}
