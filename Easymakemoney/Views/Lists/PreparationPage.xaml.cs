namespace Easymakemoney.Views.Lists
{
    /// <summary>« Préparer une période » : raccourci vers les budgets proposés ; « PeriodId » facultatif (sinon la période en cours).</summary>
    [QueryProperty(nameof(PeriodId), "PeriodId")]
    public partial class PreparationPage : ContentPage
    {
        private readonly PreparationViewModel _viewModel;

        public PreparationPage(PreparationViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _viewModel = viewModel;
        }

        public string PeriodId
        {
            set => _viewModel.PeriodId = int.TryParse(value, out var id) ? id : 0;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _viewModel.StartAsync();
        }
    }
}
