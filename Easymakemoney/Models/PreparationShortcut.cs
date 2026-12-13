namespace Easymakemoney.Models
{
    /// <summary>
    /// Raccourci d'une période vers « Nouveau plan » (GET gestion/preparation/raccourci?periodId=, contrat PREV-CLAIR § 10) : la période
    /// visée et la plage à pré-choisir (inputs.periods). Lu seulement quand la période demandée n'est pas dans la liste des périodes.
    /// </summary>
    public class PreparationShortcut
    {
        public PrevPeriodRef? period { get; set; }
        public PreparationShortcutInputs? inputs { get; set; }
    }

    public class PreparationShortcutInputs
    {
        public PreparationShortcutPeriods? periods { get; set; }
    }

    public class PreparationShortcutPeriods
    {
        public int fromId { get; set; }
        public int toId { get; set; }
    }
}
