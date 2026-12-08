using System.Net;
using Easymakemoney.Services.Api;

namespace Easymakemoney.Services
{
    public class PrevService : IPrevService
    {
        private const string Route = "gestion/prev";

        private readonly IHttpService _httpService;

        public PrevService(IHttpService httpService)
        {
            _httpService = httpService;
        }

        public async Task<PrevTracking> GetTrackingAsync() =>
            await _httpService.GetAsync<PrevTracking>($"{Route}/suivi?locale=fr") ?? new PrevTracking { reason = "NO_PLAN" };

        public async Task<PrevCurrentPlan?> GetCurrentPlanAsync()
        {
            try
            {
                return await _httpService.GetAsync<PrevCurrentPlan?>($"{Route}/plans/current");
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound || ex.ApiError.Code == "NO_PLAN")
            {
                return null;
            }
        }

        public async Task<PrevProposalResponse> ProposeAsync() =>
            await _httpService.PostAsyncWithAuth<PrevProposalResponse>($"{Route}/propositions", new Dictionary<string, object> { ["locale"] = "fr" })
            ?? new PrevProposalResponse();

        public async Task<PrevPlanCreated> ValidatePlanAsync(Newtonsoft.Json.Linq.JObject body) =>
            await _httpService.PostAsyncWithAuth<PrevPlanCreated>($"{Route}/plans", body) ?? new PrevPlanCreated();

        public async Task<ConsoleConversation> GetConversationAsync(int conversationId) =>
            await _httpService.GetAsync<ConsoleConversation>($"gestion/console/conversations/{conversationId}?locale=fr") ?? new ConsoleConversation();

        public async Task<PrevSpendResult> CheckSpendAsync(IReadOnlyDictionary<string, object> body) =>
            await _httpService.PostAsyncWithAuth<PrevSpendResult>($"{Route}/depense", body) ?? new PrevSpendResult();
    }
}
