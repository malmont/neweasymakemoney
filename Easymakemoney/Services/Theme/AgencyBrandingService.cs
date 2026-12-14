using Easymakemoney.Services.Session;
using Easymakemoney.Services.Tenant;

namespace Easymakemoney.Services.Theme;

/// <summary>
/// Marque de l'agence à l'écran (lot AG-4b mobile). Lue en tâche de fond, jamais avant l'affichage : le nom arrive d'abord, le
/// logo ensuite s'il se charge (sinon le nom reste seul). Rien n'est gardé sur l'appareil ; rien n'est jamais écrit au serveur.
/// </summary>
public partial class AgencyBrandingService : ObservableObject, IAgencyBrandingService
{
    /// <summary>Après un échec de lecture des contextes, nouvel essai à la navigation suivante, pas avant ce délai.</summary>
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(60);

    private readonly IAgencyBrandService _service;
    private readonly ITenantStore _tenantStore;
    private readonly ISessionService _sessionService;
    private readonly SemaphoreSlim _headerGate = new(1, 1);
    private readonly SemaphoreSlim _loginGate = new(1, 1);
    private readonly Dictionary<string, byte[]> _logos = new(StringComparer.OrdinalIgnoreCase);
    private string? _headerKey;
    private DateTime _headerRetryAt = DateTime.MinValue;
    private string? _loginKey;

    /// <summary>Passage au fil de l'interface ; remplacé dans les essais.</summary>
    public Func<Action, Task> Dispatch { get; set; } = action => MainThread.InvokeOnMainThreadAsync(action);

    /// <summary>Horloge ; remplacée dans les essais.</summary>
    public Func<DateTime> Now { get; set; } = () => DateTime.UtcNow;

    public AgencyBrandingService(IAgencyBrandService service, ITenantStore tenantStore, ISessionService sessionService)
    {
        _service = service;
        _tenantStore = tenantStore;
        _sessionService = sessionService;
    }

    // ---- En-tête ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHeaderBrand))]
    [NotifyPropertyChangedFor(nameof(HasHeaderNameOnly))]
    private string _headerName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHeaderLogo))]
    [NotifyPropertyChangedFor(nameof(HasHeaderNameOnly))]
    private ImageSource? _headerLogo;

    [ObservableProperty]
    private bool _isManaged;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ManagedBySuffix))]
    private string? _supportEmail;

    [ObservableProperty]
    private string? _supportMailto;

    public bool HasHeaderBrand => !string.IsNullOrEmpty(HeaderName);
    public bool HasHeaderLogo => HasHeaderBrand && HeaderLogo != null;
    public bool HasHeaderNameOnly => HasHeaderBrand && HeaderLogo == null;
    public string ManagedByLabel => AgencyBrand.ManagedByLabel;
    public string ManagedBySuffix => string.IsNullOrEmpty(SupportEmail) ? string.Empty : $" · {SupportEmail}";

    // ---- Écran de connexion ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoginBrand))]
    [NotifyPropertyChangedFor(nameof(HasLoginNameOnly))]
    private string _loginName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoginLogo))]
    [NotifyPropertyChangedFor(nameof(HasLoginNameOnly))]
    private ImageSource? _loginLogo;

    public bool HasLoginBrand => !string.IsNullOrEmpty(LoginName);
    public bool HasLoginLogo => HasLoginBrand && LoginLogo != null;
    public bool HasLoginNameOnly => HasLoginBrand && LoginLogo == null;

    public async Task EnsureHeaderLoadedAsync()
    {
        string code;
        AgencyHeaderBrand? brand;
        await _headerGate.WaitAsync();
        try
        {
            var tenant = await _tenantStore.GetTenantAsync();
            var token = await _sessionService.GetTokenAsync();
            if (tenant == null || string.IsNullOrWhiteSpace(token))
            {
                // Déconnecté ou sans site : la marque du compte précédent ne reste jamais affichée.
                if (_headerKey != null || HasHeaderBrand)
                {
                    _headerKey = null;
                    await ApplyHeaderAsync(null);
                }
                _headerRetryAt = DateTime.MinValue;
                return;
            }

            if (string.Equals(_headerKey, tenant.Code, StringComparison.OrdinalIgnoreCase) || Now() < _headerRetryAt)
                return;

            AgencyContexts? contexts;
            try
            {
                contexts = await _service.GetContextsAsync();
            }
            catch (Exception ex)
            {
                // Lecture de fond : l'en-tête reste comme avant, nouvel essai plus tard.
                Debug.WriteLine($"[AgencyBranding] {ex.GetType().Name}");
                _headerRetryAt = Now() + RetryDelay;
                return;
            }

            code = tenant.Code;
            _headerKey = code;
            _headerRetryAt = DateTime.MinValue;
            brand = AgencyBrand.ForHeader(contexts, code);
            await ApplyHeaderAsync(brand);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[AgencyBranding] {ex.GetType().Name}");
            return;
        }
        finally
        {
            _headerGate.Release();
        }

        // Logo après le nom, hors du verrou : la navigation n'attend jamais l'image.
        if (brand?.LogoUrl is { } logoUrl && await LogoAsync(code, logoUrl) is { } bytes)
        {
            await Dispatch(() =>
            {
                if (string.Equals(_headerKey, code, StringComparison.OrdinalIgnoreCase) && HeaderName == brand.Name)
                    HeaderLogo = ImageOf(bytes);
            });
        }
    }

    public async Task EnsureLoginLoadedAsync()
    {
        string code;
        AgencyBrand? brand;
        await _loginGate.WaitAsync();
        try
        {
            var tenant = await _tenantStore.GetTenantAsync();
            if (tenant == null)
            {
                _loginKey = null;
                await ApplyLoginAsync(null);
                return;
            }

            if (string.Equals(_loginKey, tenant.Code, StringComparison.OrdinalIgnoreCase))
                return;

            if (_loginKey != null)
            {
                // Autre site : la marque du site précédent disparaît tout de suite.
                _loginKey = null;
                await ApplyLoginAsync(null);
            }

            try
            {
                brand = await _service.GetPublicBrandAsync();
            }
            catch (Exception ex)
            {
                // Réseau ou route indisponible : l'écran reste comme avant ; nouvel essai au prochain affichage.
                Debug.WriteLine($"[AgencyBranding] {ex.GetType().Name}");
                return;
            }

            code = tenant.Code;
            _loginKey = code;
            await ApplyLoginAsync(brand);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[AgencyBranding] {ex.GetType().Name}");
            return;
        }
        finally
        {
            _loginGate.Release();
        }

        if (brand?.LogoUrl is { } logoUrl && await LogoAsync(code, logoUrl) is { } bytes)
        {
            await Dispatch(() =>
            {
                if (string.Equals(_loginKey, code, StringComparison.OrdinalIgnoreCase) && LoginName == brand.Name)
                    LoginLogo = ImageOf(bytes);
            });
        }
    }

    private async Task<byte[]?> LogoAsync(string code, string logoUrl)
    {
        // L'adresse porte la version du logo : la même adresse pour le même site donne la même image.
        var key = $"{code}|{logoUrl}";
        lock (_logos)
        {
            if (_logos.TryGetValue(key, out var cached))
                return cached;
        }

        byte[]? bytes;
        try
        {
            bytes = await _service.GetLogoAsync(logoUrl);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[AgencyBranding] {ex.GetType().Name}");
            return null;
        }

        if (bytes == null)
            return null;
        lock (_logos)
            _logos[key] = bytes;
        return bytes;
    }

    private static ImageSource ImageOf(byte[] bytes) => ImageSource.FromStream(() => new MemoryStream(bytes));

    private Task ApplyHeaderAsync(AgencyHeaderBrand? brand) => Dispatch(() =>
    {
        HeaderLogo = null;
        HeaderName = brand?.Name ?? string.Empty;
        IsManaged = brand?.Managed == true;
        SupportEmail = brand?.Mailto == null ? null : brand.SupportEmail;
        SupportMailto = brand?.Mailto;
    });

    private Task ApplyLoginAsync(AgencyBrand? brand) => Dispatch(() =>
    {
        LoginLogo = null;
        LoginName = brand?.Name ?? string.Empty;
    });
}
