namespace Easymakemoney.Views.Lists
{
    /// <summary>Planning de la semaine (vignette equipe.planning).</summary>
    [QueryProperty(nameof(Week), "Week")]
    public partial class TeamPlanningPage : ContentPage
    {
        private readonly TeamPlanningViewModel _viewModel;

        public TeamPlanningPage(TeamPlanningViewModel viewModel)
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
