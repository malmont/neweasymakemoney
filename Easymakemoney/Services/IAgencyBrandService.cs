namespace Easymakemoney.Services
{
    /// <summary>
    /// Marque de l'agence (lot AG-4b mobile), en lecture seule : routes de la gestion web
    /// (src/components/EspaceAdmin/core/contextsApi.js). L'application n'écrit jamais la marque : le réglage se fait dans la
    /// gestion web (« Ma marque » de l'agence).
    /// </summary>
    public interface IAgencyBrandService
    {
        /// <summary>
        /// GET site/brand, sans compte (écran de connexion) : { brand: null | { name, logoUrl } }, pour le site enregistré
        /// (en-tête X-Tenant-Host). Jamais d'adresse d'assistance. Lève une exception si le serveur ne répond pas.
        /// </summary>
        Task<AgencyBrand?> GetPublicBrandAsync();

        /// <summary>GET me/contexts, connecté, appel de fond (un 401 ne rafraîchit pas le jeton) : mode, site et marque.</summary>
        Task<AgencyContexts?> GetContextsAsync();

        /// <summary>
        /// GET site/brand/logo?v=… (route publique du logo) : l'image PNG ou JPEG, ou null en cas d'échec (le nom est alors montré seul).
        /// </summary>
        Task<byte[]?> GetLogoAsync(string logoUrl);
    }
}
