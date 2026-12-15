namespace Easymakemoney.Components
{
    /// <summary>Rendu du « Suivi du plan » (PlanFollowUpViewModel), partagé par les écrans qui le montrent.</summary>
    public partial class PlanFollowUpView : ContentView
    {
        public PlanFollowUpView()
        {
            InitializeComponent();
        }

        /// <summary>Élément à faire défiler pour une clé de pastille : la carte du poste, des ventes ou de la rentabilité ; sinon la section.</summary>
        public VisualElement Target(string? key)
        {
            switch (key)
            {
                case "sales":
                    return SalesCard;
                case "profitability":
                    return ProfitabilityCard;
            }

            if (Find(LinesLayout, key) is { } planned)
                return planned;

            // Lot LISIBILITÉ C : un poste non prévu est dans le bloc replié « Autres postes (non prévus) » : l'ouvrir d'abord.
            if (BindingContext is PlanFollowUpViewModel { HasOthers: true } followUp
                && followUp.OtherLines.Concat(followUp.UnspentLines).Any(line => line.category == key))
            {
                followUp.IsOtherOpen = true;
                return Find(OtherLinesLayout, key) ?? OthersLayout;
            }

            return this;
        }

        private static VisualElement? Find(Layout layout, string? key) =>
            layout.Children
                .OfType<VisualElement>()
                .FirstOrDefault(child => child.BindingContext is PrevTrackingLine line && line.category == key);
    }
}
