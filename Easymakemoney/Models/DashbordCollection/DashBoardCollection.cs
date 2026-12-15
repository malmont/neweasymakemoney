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

        // --- Lot LISIBILITÉ C : chiffres dits en phrases ---

        /// <summary>« Si tout ce stock est vendu : X de ventes, dont Y de marge ».</summary>
        [JsonIgnore]
        public string StockIfSoldText => FigureTexts.StockIfSold(
            SiteCurrency.FormatCents(valeurStock?.stockValue ?? 0), SiteCurrency.FormatCents(valeurStock?.marge ?? 0));

        /// <summary>« 114 articles commandés ».</summary>
        [JsonIgnore]
        public string ItemsOrderedText => FigureTexts.ItemsOrdered(statistics?.itemCount ?? 0);

        /// <summary>Faux quand le serveur dit qu'aucun budget général n'est réglé : le bloc se cache.</summary>
        [JsonIgnore]
        public bool IsBudgetShown => budgetGeneral?.IsShown != false;

    }
}