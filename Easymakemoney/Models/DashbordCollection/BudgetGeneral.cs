namespace Easymakemoney.Models.DashbordCollection
{
    public class BudgetGeneral
    {
        public double generalBudget { get; set; }
         public double usedBudget { get; set; }
         public double remainingBudget { get; set; }

        /// <summary>Lot LISIBILITÉ C (serveur lisibilite-c) : faux quand aucun budget général n'est réglé ; absent avec un serveur d'avant.</summary>
        public bool? budgetSet { get; set; }

        private double? _budget;

        /// <summary>Lot LISIBILITÉ C : le budget général réglé, en cents ; null quand aucun n'est réglé. Absent avec un serveur d'avant.</summary>
        public double? budget
        {
            get => _budget;
            set
            {
                _budget = value;
                HasBudgetField = true;
            }
        }

        /// <summary>Vrai quand la réponse contient la clé « budget » (même à null).</summary>
        [JsonIgnore]
        public bool HasBudgetField { get; private set; }

        /// <summary>
        /// Aucun budget général réglé, dit par le serveur (budget null ou budgetSet faux) : le bloc se cache, il contredirait le budget
        /// du plan. Sans ces champs (serveur d'avant), faux : affichage d'avant.
        /// </summary>
        [JsonIgnore]
        public bool IsUnset => budgetSet == false || (HasBudgetField && budget == null);

        [JsonIgnore]
        public bool IsShown => !IsUnset;
    }
}
