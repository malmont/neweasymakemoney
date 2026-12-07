namespace Easymakemoney.Services
{
    /// <summary>Prévisions sur le téléphone (lot PREV-M, essentiel) : routes gestion/prev, contrat docs/prev-gestion.md du backend.</summary>
    public interface IPrevService
    {
        /// <summary>Suivi en direct (§ 8) ; sans plan, le serveur répond 200 avec une raison, jamais une erreur.</summary>
        Task<PrevTracking> GetTrackingAsync();

        /// <summary>Plan suivi (§ 5) ; null quand aucun plan n'est validé (404 NO_PLAN).</summary>
        Task<PrevCurrentPlan?> GetCurrentPlanAsync();

        /// <summary>« Est-ce que je peux dépenser… ? » (§ 9) : 1 unité d'IA ; rend le 202 tel quel.</summary>
        Task<PrevSpendResult> CheckSpendAsync(IReadOnlyDictionary<string, object> body);
    }
}
