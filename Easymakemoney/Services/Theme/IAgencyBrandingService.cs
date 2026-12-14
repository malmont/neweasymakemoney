namespace Easymakemoney.Services.Theme;

/// <summary>
/// Marque de l'agence à l'écran (lot AG-4b mobile), en lecture seule : discrète devant le nom du site dans l'en-tête, ligne
/// « Site géré par … » pour un site géré, et en tête de l'écran de connexion. Sans marque, rien n'est montré.
/// </summary>
public interface IAgencyBrandingService
{
    // En-tête (connecté)
    bool HasHeaderBrand { get; }
    string HeaderName { get; }
    ImageSource? HeaderLogo { get; }
    bool HasHeaderLogo { get; }
    bool HasHeaderNameOnly { get; }
    bool IsManaged { get; }
    string ManagedByLabel { get; }
    string ManagedBySuffix { get; }
    string? SupportMailto { get; }

    // Écran de connexion (sans compte)
    bool HasLoginBrand { get; }
    string LoginName { get; }
    ImageSource? LoginLogo { get; }
    bool HasLoginLogo { get; }
    bool HasLoginNameOnly { get; }

    /// <summary>Lit la marque du site connecté (une fois par site et par connexion), en tâche de fond ; sans session, l'efface.</summary>
    Task EnsureHeaderLoadedAsync();

    /// <summary>Lit la marque publique du site enregistré pour l'écran de connexion, en tâche de fond.</summary>
    Task EnsureLoginLoadedAsync();
}
