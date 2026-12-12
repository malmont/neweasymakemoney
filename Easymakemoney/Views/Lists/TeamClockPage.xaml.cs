namespace Easymakemoney.Views.Lists
{
    /// <summary>Pointages du jour (vignette equipe.pointages).</summary>
    [QueryProperty(nameof(Date), "Date")]
    public partial class TeamClockPage : ContentPage
    {
        private readonly TeamClockViewModel _viewModel;

        public TeamClockPage(TeamClockViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _viewModel = viewModel;
            _viewModel.SetDate(null);
        }

        public string Date
        {
            set => _viewModel.SetDate(value);
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _viewModel.LoadAsync();
        }
    }
}
