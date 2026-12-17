using Newtonsoft.Json.Linq;

namespace Easymakemoney.Services
{
    public class ProductChannelsService : IProductChannelsService
    {
        public const string KeyWeb = "isWeb";
        public const string KeyPos = "isPos";

        private readonly IHttpService _httpService;

        public ProductChannelsService(IHttpService httpService)
        {
            _httpService = httpService;
        }

        public static string Route(int productId) => $"site/catalogue/articles/{productId}?locale=fr";

        public Task<JObject?> GetAsync(int productId) => _httpService.GetAsync<JObject?>(Route(productId));

        public Task<JObject?> SetAsync(int productId, string key, bool value)
        {
            if (key is not (KeyWeb or KeyPos))
                throw new ArgumentOutOfRangeException(nameof(key), key, "Seules isWeb et isPos se changent ici.");
            var body = new Dictionary<string, bool> { [key] = value };
            return _httpService.PatchAsyncWithAuth<JObject?>(Route(productId), body);
        }
    }
}
