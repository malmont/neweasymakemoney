namespace Easymakemoney.Models.DashbordCollection
{
    public class DashBoardCollection
    {
        public double averageMultiplier { get; set; }
        public required BudgetGeneral budgetGeneral { get; set; }
        public required CollectionDuration collectionDuration { get; set; }
        public double totalItemCost { get; set; }
        public required GeneralExpenses generalExpenses { get; set; }
        public required Statistics statistics { get; set; }
        public required ValeurStock valeurStock { get; set; }

        public required TauxMarge tauxMarge { get; set; }

        /// <summary>
        /// Suivi du plan de prévisions (clé « plan ») : null hors période en cours ou sans plan ; sinon la réponse de
        /// gestion/prev/suivi et ses pastilles. Gardé brut et lu par PrevRules.ReadDashboardPlan, pour qu'une forme
        /// inattendue n'empêche jamais d'afficher le tableau de bord.
        /// </summary>
        public Newtonsoft.Json.Linq.JToken? plan { get; set; }

    }
}