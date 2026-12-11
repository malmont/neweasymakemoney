namespace Easymakemoney.Services
{
    public interface IHomeTilesService
    {
        Task<List<HomeTile>> GetTilesAsync(string locale);

        /// <summary>Liste longue pour l'écran « Alertes » (?limit=1..20, lot NOTIF-VIGNETTES) : elle prolonge la liste courte, même ordre.</summary>
        Task<List<HomeTile>> GetTilesAsync(string locale, int limit) => GetTilesAsync(locale);
        Task DismissAsync(string tileId);
    }
}
