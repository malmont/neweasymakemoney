namespace Easymakemoney.Services
{
    /// <summary>« Qui est là » : GET site/equipe/presents (lecture seule, sans cache : une présence d'hier n'a aucun sens).</summary>
    public interface ITeamPresenceService
    {
        Task<TeamPresents> GetPresentsAsync();
    }

    public class TeamPresenceService : ITeamPresenceService
    {
        private readonly IHttpService _httpService;

        public TeamPresenceService(IHttpService httpService)
        {
            _httpService = httpService;
        }

        public async Task<TeamPresents> GetPresentsAsync() =>
            await _httpService.GetAsync<TeamPresents>("site/equipe/presents") ?? new TeamPresents();
    }
}
