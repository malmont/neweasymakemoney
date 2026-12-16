using Newtonsoft.Json.Linq;

namespace Easymakemoney.Services
{
    /// <summary>
    /// Écrans Équipe (préfixe /api/site/equipe) : feuilles, pointages, planning et courriels du planning. Les réponses sont lues sans
    /// conversion des dates (<see cref="TeamJson"/>) : tout est à l'heure du magasin.
    /// </summary>
    public interface ITeamScheduleService
    {
        /// <summary>GET feuilles?du=&lt;lundi&gt;&amp;au=&lt;dimanche&gt;&amp;locale=fr.</summary>
        Task<TeamTimesheets> GetTimesheetsAsync(DateTime monday);

        /// <summary>POST feuilles/valider { du, au } → 201 { validated: [...] } ; rend le nombre de feuilles validées.</summary>
        Task<int> ValidateWeekAsync(DateTime monday);

        /// <summary>GET pointages?du=&lt;date&gt;&amp;au=&lt;date&gt;.</summary>
        Task<List<ClockSheetDay>> GetClockAsync(DateTime day);

        /// <summary>POST pointages/{id}/correction { at: « AAAA-MM-JJTHH:MM », reason }.</summary>
        Task CorrectClockAsync(int clockId, string at, string reason);

        /// <summary>POST pointages/{id}/correction { cancel: true, reason }.</summary>
        Task CancelClockAsync(int clockId, string reason);

        /// <summary>POST pointages/oubli { memberId, kind, at, reason }.</summary>
        Task AddMissingClockAsync(int memberId, string kind, string at, string reason);

        /// <summary>GET semaines/&lt;lundi&gt;, ou semaines/courante sans lundi.</summary>
        Task<PlanningWeek> GetWeekAsync(DateTime? monday);

        /// <summary>POST semaines/&lt;weekStart réel&gt;/publier { revision } → semaine + mail ; rend le message à montrer.</summary>
        Task<string> PublishWeekAsync(DateTime weekStart, int revision);

        /// <summary>GET semaines/&lt;lundi&gt;/courriels.</summary>
        Task<PlanningMails> GetMailsAsync(DateTime monday);

        /// <summary>POST membres/{memberId}/courriel { week } → 202 { status }.</summary>
        Task ResendMailAsync(int memberId, DateTime weekStart);
    }

    public class TeamScheduleService : ITeamScheduleService
    {
        private const string Base = "site/equipe";

        /// <summary>L'application est en français : phrases « En bref » des feuilles en français.</summary>
        private const string Locale = "fr";
        private readonly IHttpService _httpService;

        public TeamScheduleService(IHttpService httpService)
        {
            _httpService = httpService;
        }

        private async Task<JToken?> GetAsync(string url) => (await _httpService.GetAsync<TeamJson?>(url))?.Root;

        private async Task<JToken?> PostAsync(string url, object body) => (await _httpService.PostAsyncWithAuth<TeamJson?>(url, body))?.Root;

        public async Task<TeamTimesheets> GetTimesheetsAsync(DateTime monday) =>
            TeamTimesheets.Read(await GetAsync($"{Base}/feuilles?du={TeamTime.Iso(monday)}&au={TeamTime.Iso(monday.AddDays(6))}&locale={Locale}"));

        public async Task<int> ValidateWeekAsync(DateTime monday) =>
            TeamTimesheets.ValidatedCount(await PostAsync($"{Base}/feuilles/valider",
                new Dictionary<string, string> { ["du"] = TeamTime.Iso(monday), ["au"] = TeamTime.Iso(monday.AddDays(6)) }));

        public async Task<List<ClockSheetDay>> GetClockAsync(DateTime day) =>
            TeamClock.Read(await GetAsync($"{Base}/pointages?du={TeamTime.Iso(day)}&au={TeamTime.Iso(day)}"));

        public Task CorrectClockAsync(int clockId, string at, string reason) =>
            PostAsync($"{Base}/pointages/{clockId}/correction", new Dictionary<string, object> { ["at"] = at, ["reason"] = reason });

        public Task CancelClockAsync(int clockId, string reason) =>
            PostAsync($"{Base}/pointages/{clockId}/correction", new Dictionary<string, object> { ["cancel"] = true, ["reason"] = reason });

        public Task AddMissingClockAsync(int memberId, string kind, string at, string reason) =>
            PostAsync($"{Base}/pointages/oubli", new Dictionary<string, object> { ["memberId"] = memberId, ["kind"] = kind, ["at"] = at, ["reason"] = reason });

        public async Task<PlanningWeek> GetWeekAsync(DateTime? monday) =>
            PlanningWeek.Read(await GetAsync($"{Base}/semaines/{(monday is { } day ? TeamTime.Iso(day) : "courante")}"));

        public async Task<string> PublishWeekAsync(DateTime weekStart, int revision) =>
            PlanningWeek.PublishMessage(await PostAsync($"{Base}/semaines/{TeamTime.Iso(weekStart)}/publier", new Dictionary<string, int> { ["revision"] = revision }));

        public async Task<PlanningMails> GetMailsAsync(DateTime monday) =>
            PlanningMails.Read(await GetAsync($"{Base}/semaines/{TeamTime.Iso(monday)}/courriels"));

        public Task ResendMailAsync(int memberId, DateTime weekStart) =>
            PostAsync($"{Base}/membres/{memberId}/courriel", new Dictionary<string, string> { ["week"] = TeamTime.Iso(weekStart) });
    }
}
