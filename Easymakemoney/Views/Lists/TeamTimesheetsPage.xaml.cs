namespace Easymakemoney.Views.Lists
{
    /// <summary>Feuilles d'heures de l'équipe (vignette equipe.feuilles).</summary>
    [QueryProperty(nameof(Week), "Week")]
    public partial class TeamTimesheetsPage : ContentPage
    {
        private readonly TeamTimesheetsViewModel _viewModel;

        public TeamTimesheetsPage(TeamTimesheetsViewModel viewModel)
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
