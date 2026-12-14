namespace Easymakemoney.Services
{
    /// <summary>Prévisions sur le téléphone (lot PREV-M, essentiel) : routes gestion/prev, contrat docs/prev-gestion.md du backend.</summary>
    public interface IPrevService
    {
        /// <summary>Plan suivi (§ 5) ; null quand aucun plan n'est validé (404 NO_PLAN).</summary>
        Task<PrevCurrentPlan?> GetCurrentPlanAsync();

        /// <summary>« Est-ce que je peux dépenser… ? » (§ 9) : 1 unité d'IA ; rend le 202 tel quel.</summary>
        Task<PrevSpendResult> CheckSpendAsync(IReadOnlyDictionary<string, object> body);

        /// <summary>Périodes qu'on peut planifier (§ 19.1) : la période en cours et les suivantes sur 12 mois, avec leur plan suivi.</summary>
        Task<PrevPlannable> GetPeriodsAsync();

        /// <summary>Mois des plans suivis, prévu contre réel (§ 20.6), toutes périodes bout à bout ; null sans plan (404 NO_PLAN).</summary>
        Task<PrevPlanMonths?> GetPlanMonthsAsync();

        /// <summary>
        /// « Me proposer 3 scénarios » (§ 7) : 2 unités d'IA ; trois scénarios tout de suite, le commentaire arrive ensuite.
        /// La plage de périodes et la méthode des ventes partent dans « inputs ».
        /// </summary>
        Task<PrevProposalResponse> ProposeAsync(PrevPlanInputs? inputs = null);

        /// <summary>Valide un plan (§ 5) : entrées du scénario + previewHash ; 409 PREVIEW_CHANGED porte la simulation à jour.</summary>
        Task<PrevPlanCreated> ValidatePlanAsync(Newtonsoft.Json.Linq.JObject body);

        /// <summary>
        /// Budget du plan pour une dépense (lecture seule) : poste <paramref name="type"/> (voir <see cref="PrevBudgetTypes"/>)
        /// de la période de <paramref name="date"/> ; avec <paramref name="orderId"/>, la part de cette commande (self).
        /// Rend plan = null sans période, sans plan ou sans ligne pour ce poste.
        /// </summary>
        Task<PrevBudgetLookup?> GetBudgetAsync(DateTime date, string type, int? orderId = null);

        /// <summary>L'échange de la console qui porte le commentaire de l'IA.</summary>
        Task<ConsoleConversation> GetConversationAsync(int conversationId);
    }
}
