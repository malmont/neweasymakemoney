using Easymakemoney.Services.Offline;
using Easymakemoney.Services.Theme;

namespace Easymakemoney.Components;

public partial class AppHeader : ContentView
{
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(AppHeader), string.Empty);

    public static readonly BindableProperty IsRootProperty =
        BindableProperty.Create(nameof(IsRoot), typeof(bool), typeof(AppHeader), false, propertyChanged: OnIsRootChanged);

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public bool IsRoot
    {
        get => (bool)GetValue(IsRootProperty);
        set => SetValue(IsRootProperty, value);
    }

    public bool IsSubPage => !IsRoot;
    public string NavigationDescription => IsRoot ? "Ouvrir le menu" : "Retour";
    public ISiteBrandingService? Branding { get; }

    /// <summary>Marque de l'agence (AG-4b), en lecture seule ; absente ou sans marque réglée, l'en-tête reste comme avant.</summary>
    public IAgencyBrandingService? AgencyBranding { get; }

    /// <summary>Lecture servie depuis la copie de l'appareil (OfflineCacheHandler) : bandeau « Hors connexion : données de 14 h 05 ».</summary>
    public bool IsOffline => OfflineState.ServedAt != null;
    public string OfflineText => OfflineState.Text(OfflineState.ServedAt);

    public AppHeader()
    {
        InitializeComponent();
        Branding = IPlatformApplication.Current?.Services.GetService<ISiteBrandingService>();
        AgencyBranding = IPlatformApplication.Current?.Services.GetService<IAgencyBrandingService>();
        HeaderRoot.BindingContext = this;
        Loaded += (_, _) => { OfflineState.Changed += OnOfflineChanged; OnOfflineChanged(); };
        Unloaded += (_, _) => OfflineState.Changed -= OnOfflineChanged;
    }

    private void OnOfflineChanged() => MainThread.BeginInvokeOnMainThread(() =>
    {
        OnPropertyChanged(nameof(IsOffline));
        OnPropertyChanged(nameof(OfflineText));
    });

    private static void OnIsRootChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var header = (AppHeader)bindable;
        header.OnPropertyChanged(nameof(IsSubPage));
        header.OnPropertyChanged(nameof(NavigationDescription));
    }

    /// <summary>Adresse d'assistance de l'agence, seulement si elle est simple (lien mailto construit par AgencyBrand.MailtoOf).</summary>
    private async void OnManagedByTapped(object? sender, TappedEventArgs e)
    {
        try
        {
            if (AgencyBranding?.SupportMailto is { } mailto)
                await Launcher.Default.OpenAsync(new Uri(mailto));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[AppHeader] {ex.GetType().Name}");
        }
    }

    private async void OnNavigationTapped(object? sender, TappedEventArgs e)
    {
        try
        {
            if (IsRoot)
            {
                Shell.Current.FlyoutIsPresented = true;
            }
            else
            {
                await Shell.Current.GoToAsync("..");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[AppHeader] {ex.GetType().Name}");
        }
    }
}
