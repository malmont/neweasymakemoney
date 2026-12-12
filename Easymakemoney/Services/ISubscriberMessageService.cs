using Newtonsoft.Json.Linq;

namespace Easymakemoney.Services
{
    /// <summary>Messages des abonnés (écran « Messages des abonnés », vignette abonnements.messages).</summary>
    public interface ISubscriberMessageService
    {
        /// <summary>GET /api/site/abonnements/fils?locale=fr.</summary>
        Task<List<SubscriberThread>> GetThreadsAsync();

        /// <summary>GET /api/site/abonnements/{id}/fil, puis ?before=&lt;id du plus ancien&gt; : 50 messages par page. Les lire les marque lus.</summary>
        Task<List<SubscriberMessage>> GetMessagesAsync(int subscriptionId, int? beforeId = null);

        /// <summary>POST /api/site/abonnements/{id}/fil { body } → 201 { message, emailed }.</summary>
        Task<SubscriberReplyResult> ReplyAsync(int subscriptionId, string body);
    }

    public class SubscriberMessageService : ISubscriberMessageService
    {
        private readonly IHttpService _httpService;

        public SubscriberMessageService(IHttpService httpService)
        {
            _httpService = httpService;
        }

        public async Task<List<SubscriberThread>> GetThreadsAsync() =>
            SubscriberThread.ReadList(await _httpService.GetAsync<JObject?>("site/abonnements/fils?locale=fr"));

        public async Task<List<SubscriberMessage>> GetMessagesAsync(int subscriptionId, int? beforeId = null) =>
            SubscriberMessage.ReadList(await _httpService.GetAsync<JObject?>(
                beforeId is int before ? $"site/abonnements/{subscriptionId}/fil?before={before}" : $"site/abonnements/{subscriptionId}/fil"));

        public async Task<SubscriberReplyResult> ReplyAsync(int subscriptionId, string body) =>
            SubscriberReplyResult.Read(await _httpService.PostAsyncWithAuth<JObject?>($"site/abonnements/{subscriptionId}/fil", new { body }));
    }
}
