namespace Easymakemoney.Views.Lists
{
    /// <summary>Courriels du planning (vignette equipe).</summary>
    [QueryProperty(nameof(Week), "Week")]
    public partial class TeamMailsPage : ContentPage
    {
        private readonly TeamMailsViewModel _viewModel;

        public TeamMailsPage(TeamMailsViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _viewModel = viewModel;
            _viewModel.SetWeek(null);
        }

        public string Week
        {
            set => _viewModel.SetWeek(value);
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _viewModel.LoadAsync();
        }
    }
}
