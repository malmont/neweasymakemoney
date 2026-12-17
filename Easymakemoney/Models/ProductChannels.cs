using System.Net;
using Easymakemoney.Services.Api;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>
    /// Mise en ligne d'un article par canal (lot EN-LIGNE-CANAUX, 17/12/2026), lue dans la fiche du catalogue
    /// (GET /api/site/catalogue/articles/{id} → { product, settings, locks, … }) :
    /// <c>settings.isWeb</c> = boutique web ET appli client (même canal), <c>settings.isPos</c> = caisse.
    /// Verrous (§ 9.6 du contrat catalogue) : <c>locks.platformResale</c> bloque le web et la caisse,
    /// <c>locks.platformCatalogue</c> bloque le web seul.
    /// </summary>
    public sealed class ProductChannels
    {
        public bool IsWeb { get; init; }
        public bool IsPos { get; init; }
        public bool PlatformResale { get; init; }
        public bool PlatformCatalogue { get; init; }

        public bool WebLocked => PlatformResale || PlatformCatalogue;
        public bool PosLocked => PlatformResale;

        public string LockText => PlatformResale
            ? "Produit revendu de la plateforme : sa mise en ligne est réglée par la plateforme."
            : PlatformCatalogue
                ? "Produit du catalogue de la plateforme : sa mise en ligne sur le web est réglée par la plateforme."
                : string.Empty;

        /// <summary>Lecture tolérante : sans <c>settings</c> ou sans booléen isWeb / isPos, rien (la section reste cachée).</summary>
        public static ProductChannels? Parse(JToken? sheet)
        {
            if (sheet is not JObject root || root["settings"] is not JObject settings)
                return null;
            if (settings["isWeb"]?.Type != JTokenType.Boolean || settings["isPos"]?.Type != JTokenType.Boolean)
                return null;
            var locks = root["locks"] as JObject;
            return new ProductChannels
            {
                IsWeb = settings.Value<bool>("isWeb"),
                IsPos = settings.Value<bool>("isPos"),
                PlatformResale = locks?["platformResale"]?.Type == JTokenType.Boolean && locks.Value<bool>("platformResale"),
                PlatformCatalogue = locks?["platformCatalogue"]?.Type == JTokenType.Boolean && locks.Value<bool>("platformCatalogue"),
            };
        }
    }

    /// <summary>Textes des refus de la mise en ligne ; null = message du serveur tel quel (DialogService).</summary>
    public static class ProductChannelErrors
    {
        public const string NoAccessText = "Votre compte ne permet pas de changer la mise en ligne de ce produit.";

        public static bool IsLock(ApiException exception) =>
            exception.ApiError.Code is "PRODUCT_LOCKED" or "USE_PLATFORM_CATALOGUE";

        public static string? Text(ApiException exception)
        {
            if (exception.StatusCode == HttpStatusCode.Forbidden)
                return NoAccessText;
            return exception.ApiError.Code switch
            {
                "PRODUCT_LOCKED" => "Ce produit vient de la plateforme : sa mise en ligne ne se change pas ici.",
                "USE_PLATFORM_CATALOGUE" => "Ce produit se règle dans le catalogue de la plateforme.",
                "PRODUCT_NOT_FOUND" => "Produit introuvable : il a peut-être été supprimé.",
                _ => exception.ApiError.Errors is { Count: > 0 } errors && !string.IsNullOrWhiteSpace(errors[0].Message)
                    ? errors[0].Message
                    : null,
            };
        }
    }
}
