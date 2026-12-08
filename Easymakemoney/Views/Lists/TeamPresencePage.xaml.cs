namespace Easymakemoney.Views.Lists
{
    public partial class TeamPresencePage : ContentPage
    {
        private readonly TeamPresenceViewModel _viewModel;

        public TeamPresencePage(TeamPresenceViewModel viewModel)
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
