namespace Easymakemoney.Views.Lists
{
    /// <summary>Messages des abonnés : un fil par abonnement (vignette abonnements.messages).</summary>
    public partial class SubscriberThreadsPage : ContentPage
    {
        private readonly SubscriberThreadsViewModel _viewModel;

        public SubscriberThreadsPage(SubscriberThreadsViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _viewModel = viewModel;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _viewModel.LoadAsync();
        }
    }
}
