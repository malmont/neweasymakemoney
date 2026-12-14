namespace Easymakemoney.Services
{
    /// <summary>
    /// Impôts et taxes (lot FIS-5b mobile), en lecture seule : routes gestion/taux de l'écran web « Impôts et taxes »
    /// (src/components/Gestion/api/tauxApi.js). Gérant seul : 403 MODE_FORBIDDEN au directeur d'un groupe entré et à l'agence.
    /// </summary>
    public interface ITaxService
    {
        /// <summary>
        /// GET gestion/taux/impots-et-taxes?locale=fr : les trois estimations de l'exercice en cours (impôt sur les bénéfices,
        /// charges patronales, taxes à reverser), sans total, et l'estimation détaillée de l'impôt (corporateTax). Sans profil fiscal
        /// confirmé : 200, impôt et charges en available faux.
        /// </summary>
        Task<TaxesBoard> GetTaxesBoardAsync();
    }
}
