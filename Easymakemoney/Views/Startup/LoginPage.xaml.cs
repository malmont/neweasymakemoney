using Easymakemoney.Services.Theme;

namespace Easymakemoney.Views.Startup;

public partial class LoginPage : ContentPage
{
    private readonly LoginPageViewModel _viewModel;

    // Initialisé avant InitializeComponent : les liaisons x:Reference de la page le lisent à la construction.
    public ISiteBrandingService? Branding { get; } = IPlatformApplication.Current?.Services.GetService<ISiteBrandingService>();

    /// <summary>Marque de l'agence du site enregistré (AG-4b), lue sans compte par GET site/brand.</summary>
    public IAgencyBrandingService? AgencyBranding { get; } = IPlatformApplication.Current?.Services.GetService<IAgencyBrandingService>();

    public LoginPage(LoginPageViewModel viewModel)
    {
        InitializeComponent();
        this.BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        // En tâche de fond : l'écran n'attend jamais la marque.
        if (AgencyBranding != null)
            _ = AgencyBranding.EnsureLoginLoadedAsync();
        await _viewModel.InitializeAsync();
    }
}
