namespace Easymakemoney.Views.Lists
{
    /// <summary>Invitations du groupe et lien « même entreprise » (vignette groupe.invitations).</summary>
    public partial class GroupInvitationsPage : ContentPage
    {
        private readonly GroupInvitationsViewModel _viewModel;

        public GroupInvitationsPage(GroupInvitationsViewModel viewModel)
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
