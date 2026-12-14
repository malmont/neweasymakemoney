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

        public async Task<PrevPlannable> GetPeriodsAsync() =>
            await _httpService.GetAsync<PrevPlannable>($"{Route}/periodes?locale=fr") ?? new PrevPlannable();

        public async Task<PrevPlanMonths?> GetPlanMonthsAsync()
        {
            try
            {
                return await _httpService.GetAsync<PrevPlanMonths?>($"{Route}/plans/current/mois?locale=fr");
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound || ex.ApiError.Code == "NO_PLAN")
            {
                return null;
            }
        }

        public async Task<PrevProposalResponse> ProposeAsync(PrevPlanInputs? inputs = null) =>
            await _httpService.PostAsyncWithAuth<PrevProposalResponse>($"{Route}/propositions", PrevProposalRules.ProposeBody(inputs))
            ?? new PrevProposalResponse();

        public async Task<PrevPlanCreated> ValidatePlanAsync(Newtonsoft.Json.Linq.JObject body) =>
            await _httpService.PostAsyncWithAuth<PrevPlanCreated>($"{Route}/plans", body) ?? new PrevPlanCreated();

        public async Task<ConsoleConversation> GetConversationAsync(int conversationId) =>
            await _httpService.GetAsync<ConsoleConversation>($"gestion/console/conversations/{conversationId}?locale=fr") ?? new ConsoleConversation();

        public async Task<PrevBudgetLookup?> GetBudgetAsync(DateTime date, string type, int? orderId = null)
        {
            var url = $"{Route}/budget?date={PrevBudgetTypes.ToApi(date)}&type={Uri.EscapeDataString(type)}";
            if (orderId is > 0)
                url += $"&orderId={orderId.Value}";
            return await _httpService.GetAsync<PrevBudgetLookup?>(url);
        }

        public async Task<PrevSpendResult> CheckSpendAsync(IReadOnlyDictionary<string, object> body) =>
            await _httpService.PostAsyncWithAuth<PrevSpendResult>($"{Route}/depense", body) ?? new PrevSpendResult();
    }
}
