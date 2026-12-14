using Newtonsoft.Json.Linq;

namespace Easymakemoney.Services
{
    public class AgencyBrandService : IAgencyBrandService
    {
        private const string PublicRoute = "site/brand";
        private const string ContextsRoute = "me/contexts";

        /// <summary>Le serveur refuse un logo de plus de 1 Mo ; au-delà de 2 Mo, la réponse est ignorée.</summary>
        public const int MaxLogoBytes = 2 * 1024 * 1024;

        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

        private readonly IHttpService _httpService;
        private readonly IHttpClientFactory _httpClientFactory;

        public AgencyBrandService(IHttpService httpService, IHttpClientFactory httpClientFactory)
        {
            _httpService = httpService;
            _httpClientFactory = httpClientFactory;
        }

        public async Task<AgencyBrand?> GetPublicBrandAsync()
        {
            // Client « auth » : en-tête du site, sans jeton (comme l'identité du site sur l'écran de connexion).
            var client = _httpClientFactory.CreateClient("auth");
            using var cts = new CancellationTokenSource(Timeout);
            using var response = await client.GetAsync(PublicRoute, cts.Token);
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadAsStringAsync(cts.Token);
            return AgencyBrand.NormalizePublic(string.IsNullOrWhiteSpace(body) ? null : JToken.Parse(body));
        }

        public async Task<AgencyContexts?> GetContextsAsync() =>
            AgencyContexts.Parse(await _httpService.GetWithoutRefreshAsync<JObject>(ContextsRoute));

        public async Task<byte[]?> GetLogoAsync(string logoUrl)
        {
            var route = AgencyBrand.LogoRoute(logoUrl);
            if (route == null)
                return null;
            try
            {
                var client = _httpClientFactory.CreateClient("auth");
                using var cts = new CancellationTokenSource(Timeout);
                using var response = await client.GetAsync(route, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxLogoBytes)
                    return null;
                var bytes = await ReadBoundedAsync(response.Content, cts.Token);
                return bytes != null && IsPngOrJpeg(bytes) ? bytes : null;
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException)
            {
                return null;
            }
        }

        /// <summary>Lit au plus MaxLogoBytes octets, même sans Content-Length (réponse découpée) : au-delà, null.</summary>
        public static async Task<byte[]?> ReadBoundedAsync(HttpContent content, CancellationToken token)
        {
            await using var stream = await content.ReadAsStreamAsync(token);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, token)) > 0)
            {
                if (buffer.Length + read > MaxLogoBytes)
                    return null;
                buffer.Write(chunk, 0, read);
            }
            return buffer.ToArray();
        }

        /// <summary>Le serveur n'accepte que du PNG ou du JPEG : toute autre réponse est ignorée (le nom est montré seul).</summary>
        public static bool IsPngOrJpeg(byte[]? bytes)
        {
            if (bytes == null)
                return false;
            ReadOnlySpan<byte> png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            ReadOnlySpan<byte> jpeg = [0xFF, 0xD8, 0xFF];
            return bytes.AsSpan().StartsWith(png) || bytes.AsSpan().StartsWith(jpeg);
        }
    }
}
