namespace Easymakemoney.Services
{
    public class TaxService : ITaxService
    {
        private const string Route = "gestion/taux";

        /// <summary>L'application est en français : messages et réserves du serveur en français.</summary>
        private const string Locale = "fr";

        private readonly IHttpService _httpService;

        public TaxService(IHttpService httpService)
        {
            _httpService = httpService;
        }

        public async Task<TaxesBoard> GetTaxesBoardAsync() =>
            (await _httpService.GetAsync<TaxesBoard>($"{Route}/impots-et-taxes?locale={Locale}") ?? new TaxesBoard()).Prepare();
    }
}
