namespace Easymakemoney.Models
{
    /// <summary>
    /// « Préparer une période » devient un raccourci vers les Prévisions (GET gestion/preparation/raccourci?periodId=) : la
    /// période visée, les entrées à donner à « Me faire proposer des budgets » et la méthode de ventes conseillée.
    /// </summary>
    public class PreparationShortcut
    {
        public PreparationShortcutPeriod? period { get; set; }
        public PreparationShortcutInputs? inputs { get; set; }
        public PreparationRecommended? recommended { get; set; }
    }

    public class PreparationShortcutPeriod
    {
        public int id { get; set; }
        public string? periodKey { get; set; }
        public string? from { get; set; }
        public string? to { get; set; }
    }

    public class PreparationShortcutInputs
    {
        /// <summary>AAAA-MM-JJ ; absent, le serveur part d'aujourd'hui.</summary>
        public string? startDate { get; set; }

        public int months { get; set; }
        public string? salesMethod { get; set; }
    }

    public class PreparationRecommended
    {
        public string? method { get; set; }
        public string? reason { get; set; }
    }

    public static class PreparationRules
    {
        /// <summary>Méthode d'estimation des ventes, en clair ; une méthode inconnue reste lisible.</summary>
        public static string MethodLabel(string? method) => method switch
        {
            "lastYear" => "Même période l'an dernier",
            "average" => "Moyenne des dernières périodes",
            "pace" => "Rythme des 30 derniers jours",
            "custom" => "Mon objectif",
            null or "" => "Non précisée",
            _ => "Autre méthode",
        };

        /// <summary>Refus de la route du raccourci, en français ; null pour suivre le circuit habituel.</summary>
        public static string? RefusalText(string? code) => code switch
        {
            "REQUIRED" => "Aucune période choisie : ouvrez la préparation depuis une période.",
            "INVALID_ID" => "Cette période n'est pas valide.",
            "PERIOD_NOT_FOUND" => "Cette période n'existe plus.",
            "PERIOD_CLOSED" => "Cette période est clôturée : elle ne se prépare plus. Rouvrez-la depuis le tableau de bord si besoin.",
            "PERIOD_ENDED" => "Cette période est terminée : préparez plutôt la suivante.",
            _ => null,
        };

        /// <summary>Entrées passées à l'écran des budgets proposés ; null quand le serveur n'en donne pas.</summary>
        public static PrevProposalInputs? ToInputs(PreparationShortcut shortcut)
        {
            if (shortcut.inputs is not { } inputs)
                return null;

            var period = shortcut.period;
            return new PrevProposalInputs
            {
                StartDate = string.IsNullOrWhiteSpace(inputs.startDate) ? null : inputs.startDate,
                Months = inputs.months > 0 ? inputs.months : null,
                SalesMethod = string.IsNullOrWhiteSpace(inputs.salesMethod) ? null : inputs.salesMethod,
                RecommendedMethod = shortcut.recommended?.method,
                RecommendedReason = shortcut.recommended?.reason,
                PeriodText = period == null
                    ? null
                    : $"{period.periodKey ?? "Période"} : du {PrevRules.Range(period.from, period.to)}",
            };
        }
    }
}
