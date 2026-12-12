namespace Easymakemoney.Services
{
    /// <summary>« Préparer une période » : raccourci vers les Prévisions (GET gestion/preparation/raccourci).</summary>
    public interface IPreparationService
    {
        Task<PreparationShortcut> GetShortcutAsync(int periodId);
    }

    public class PreparationService : IPreparationService
    {
        private readonly IHttpService _httpService;

        public PreparationService(IHttpService httpService)
        {
            _httpService = httpService;
        }

        public async Task<PreparationShortcut> GetShortcutAsync(int periodId) =>
            await _httpService.GetAsync<PreparationShortcut>($"gestion/preparation/raccourci?periodId={periodId}") ?? new PreparationShortcut();
    }
}
