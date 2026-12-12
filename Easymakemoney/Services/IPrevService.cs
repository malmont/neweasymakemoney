namespace Easymakemoney.Services
{
    /// <summary>Prévisions sur le téléphone (lot PREV-M, essentiel) : routes gestion/prev, contrat docs/prev-gestion.md du backend.</summary>
    public interface IPrevService
    {
        /// <summary>Plan suivi (§ 5) ; null quand aucun plan n'est validé (404 NO_PLAN).</summary>
        Task<PrevCurrentPlan?> GetCurrentPlanAsync();

        /// <summary>« Est-ce que je peux dépenser… ? » (§ 9) : 1 unité d'IA ; rend le 202 tel quel.</summary>
        Task<PrevSpendResult> CheckSpendAsync(IReadOnlyDictionary<string, object> body);

        /// <summary>
        /// « Proposez-moi des budgets » (§ 7) : 2 unités d'IA ; trois scénarios tout de suite, le commentaire arrive ensuite.
        /// Les entrées du raccourci « Préparer une période » (début, mois, méthode des ventes) partent quand il y en a.
        /// </summary>
        Task<PrevProposalResponse> ProposeAsync(PrevProposalInputs? inputs = null);

        /// <summary>Valide un plan (§ 5) : entrées du scénario + previewHash ; 409 PREVIEW_CHANGED porte la simulation à jour.</summary>
        Task<PrevPlanCreated> ValidatePlanAsync(Newtonsoft.Json.Linq.JObject body);

        /// <summary>L'échange de la console qui porte le commentaire de l'IA.</summary>
        Task<ConsoleConversation> GetConversationAsync(int conversationId);
    }
}
