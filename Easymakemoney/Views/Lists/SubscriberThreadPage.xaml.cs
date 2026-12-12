namespace Easymakemoney.Views.Lists
{
    /// <summary>Fil d'un abonnement : lire, charger les messages plus anciens, répondre.</summary>
    [QueryProperty(nameof(SubscriptionId), "SubscriptionId")]
    public partial class SubscriberThreadPage : ContentPage
    {
        private readonly SubscriberThreadViewModel _viewModel;

        public SubscriberThreadPage(SubscriberThreadViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _viewModel = viewModel;
        }

        public string SubscriptionId
        {
            set => _viewModel.SubscriptionId = int.TryParse(value, out var id) ? id : 0;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _viewModel.LoadAsync();
        }
    }
}
