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

            return LinesLayout.Children
                .OfType<VisualElement>()
                .FirstOrDefault(child => child.BindingContext is PrevTrackingLine line && line.category == key)
                ?? this;
        }
    }
}
