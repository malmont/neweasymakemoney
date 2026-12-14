using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>
    /// Marque d'une agence de média (lot AG-4b mobile), en lecture seule : nom et logo réglés par l'agence dans la gestion web,
    /// jamais modifiés ici. Règles recopiées de la gestion web (src/components/EspaceAdmin/core/brand.js) :
    /// - name : 2 à 60 signes, sans caractère de contrôle, espaces resserrés ; sinon pas de marque du tout ;
    /// - logoUrl : seulement la route publique du logo (/api/site/brand/logo?v=…), relative ; autre chose : pas de logo, le nom seul ;
    /// - supportEmail : seulement une adresse simple (aucun destinataire, sujet ou corps ajouté), sinon cachée ;
    /// - relation : managed (ligne « Site géré par … ») ou home (site d'attache de l'agence, pas de ligne).
    /// Sans marque (null), l'application reste exactement comme avant.
    /// </summary>
    public sealed class AgencyBrand
    {
        public const int NameMin = 2;
        public const int NameMax = 60;
        public const string RelationManaged = "managed";
        public const string RelationHome = "home";

        /// <summary>Texte de la gestion web (public/locales/fr/admin.json, header.managed_by).</summary>
        public const string ManagedByLabel = "Site géré par";

        private const int EmailMax = 180;

        /// <summary>Route publique du logo, version en clé de cache (AgencyBrand::LOGO_ROUTE du serveur).</summary>
        private static readonly Regex LogoPattern =
            new(@"^/api/site/brand/logo\?v=[A-Za-z0-9_-]{1,64}\z", RegexOptions.CultureInvariant);

        /// <summary>Adresse simple : sans espace ni caractère de requête ou de séparation.</summary>
        private static readonly Regex EmailPattern =
            new(@"^[A-Za-z0-9._+-]{1,64}@[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,24}\z", RegexOptions.CultureInvariant);

        private static readonly Regex Spaces = new(@"\s+", RegexOptions.CultureInvariant);

        public string Name { get; init; } = string.Empty;
        public string? LogoUrl { get; init; }
        public string? SupportEmail { get; init; }
        public string? Relation { get; init; }

        /// <summary>Nom affichable, ou null (pas de marque montrée).</summary>
        public static string? BrandName(string? value)
        {
            var name = Str(value);
            if (name == null)
                return null;
            var runes = name.EnumerateRunes().ToList();
            if (runes.Count < NameMin || runes.Count > NameMax)
                return null;
            if (runes.Any(IsForbidden))
                return null;
            return Spaces.Replace(name, " ");
        }

        /// <summary>Adresse du logo seulement si c'est la route publique du logo ; sinon null.</summary>
        public static string? LogoSrc(string? value) => value != null && LogoPattern.IsMatch(value) ? value : null;

        public static string? SafeEmail(string? value)
        {
            var email = Str(value);
            return email != null && email.Length <= EmailMax && EmailPattern.IsMatch(email) ? email : null;
        }

        /// <summary>Lien mailto seulement pour une adresse simple ; sinon null (le lien est caché).</summary>
        public static string? MailtoOf(string? value) => SafeEmail(value) is { } email ? $"mailto:{email}" : null;

        /// <summary>
        /// Route relative à l'adresse de l'API de l'application (qui finit déjà par /api/) : « site/brand/logo?v=… » ;
        /// null si l'adresse n'est pas la route publique du logo.
        /// </summary>
        public static string? LogoRoute(string? logoUrl) => LogoSrc(logoUrl) is { } src ? src["/api/".Length..] : null;

        /// <summary>Bloc brand de GET me/contexts (connecté) : null, ou { name, logoUrl, supportEmail?, relation? } ; sans nom lisible : null.</summary>
        public static AgencyBrand? Normalize(JToken? raw)
        {
            if (raw is not JObject obj)
                return null;
            var name = BrandName(Text(obj["name"]));
            if (name == null)
                return null;
            var relation = Text(obj["relation"]);
            return new AgencyBrand
            {
                Name = name,
                LogoUrl = LogoSrc(Text(obj["logoUrl"])),
                SupportEmail = SafeEmail(Text(obj["supportEmail"])),
                Relation = relation is RelationManaged or RelationHome ? relation : null,
            };
        }

        /// <summary>
        /// GET site/brand (écran de connexion, sans compte) : { brand: null | { name, logoUrl } }. L'adresse et la relation ne sont
        /// jamais reprises, même si la réponse en portait.
        /// </summary>
        public static AgencyBrand? NormalizePublic(JToken? raw)
        {
            var brand = Normalize(raw is JObject obj ? obj["brand"] : null);
            return brand == null ? null : new AgencyBrand { Name = brand.Name, LogoUrl = brand.LogoUrl };
        }

        /// <summary>
        /// Ce que l'en-tête montre de la marque. Pendant une entrée (opérateur d'agence ou super administrateur dans le site d'un
        /// autre), rien.
        /// </summary>
        public static AgencyHeaderBrand? ForHeader(AgencyBrand? brand, bool entry = false)
        {
            if (entry || brand == null)
                return null;
            return new AgencyHeaderBrand
            {
                Name = brand.Name,
                LogoUrl = brand.LogoUrl,
                SupportEmail = brand.SupportEmail,
                Mailto = MailtoOf(brand.SupportEmail),
                Managed = brand.Relation == RelationManaged,
            };
        }

        /// <summary>
        /// En-tête de l'application à partir des contextes du compte. L'application ne fait pas d'entrée dans le site d'un autre
        /// (le jeton est celui du site enregistré) ; par prudence, des contextes qui ne sont pas ceux de ce site comptent comme une
        /// entrée : rien n'est montré.
        /// </summary>
        public static AgencyHeaderBrand? ForHeader(AgencyContexts? contexts, string? siteCode)
        {
            if (contexts == null)
                return null;
            var entry = string.IsNullOrWhiteSpace(siteCode) || contexts.Site == null
                || !string.Equals(contexts.Site, siteCode.Trim(), StringComparison.OrdinalIgnoreCase);
            return ForHeader(contexts.Brand, entry);
        }

        private static bool IsForbidden(Rune rune) => Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control
            or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

        private static string? Str(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        internal static string? Text(JToken? token) => token?.Type == JTokenType.String ? token.Value<string>() : null;
    }

    /// <summary>Marque telle que l'en-tête la montre : logo, sinon nom ; ligne « Site géré par … » pour un site géré.</summary>
    public sealed class AgencyHeaderBrand
    {
        public string Name { get; init; } = string.Empty;
        public string? LogoUrl { get; init; }
        public string? SupportEmail { get; init; }
        public string? Mailto { get; init; }
        public bool Managed { get; init; }
    }

    /// <summary>
    /// Ce que l'application lit de GET me/contexts (lot AG-3a du serveur, gestion web core/contexts.js) : le mode du compte, le
    /// code du site courant et la marque de son agence (null = plateforme). Mode inconnu : pas de contextes.
    /// </summary>
    public sealed class AgencyContexts
    {
        public static readonly IReadOnlyList<string> Modes = new[] { "single", "agency", "super_admin", "group" };

        public string Mode { get; init; } = string.Empty;
        public string? Site { get; init; }
        public AgencyBrand? Brand { get; init; }

        public static AgencyContexts? Parse(JToken? raw)
        {
            if (raw is not JObject obj)
                return null;
            var mode = AgencyBrand.Text(obj["mode"]);
            if (mode == null || !Modes.Contains(mode))
                return null;
            var site = AgencyBrand.Text(obj["site"]);
            return new AgencyContexts
            {
                Mode = mode,
                Site = string.IsNullOrWhiteSpace(site) ? null : site.Trim(),
                Brand = AgencyBrand.Normalize(obj["brand"]),
            };
        }
    }
}
