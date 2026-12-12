using System.Net;
using Easymakemoney.Services.Api;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>
    /// Nom lu au plus juste : une chaîne, ou un objet { name | label | title | displayName | firstName + lastName | email }.
    /// Sert aux champs dont la forme n'est pas fixée par le contrat (group, head, plan, customer).
    /// </summary>
    public static class JsonNames
    {
        public static string? Name(JToken? token)
        {
            if (token is not JObject item)
                return InvoiceExtraction.Text(token);

            foreach (var key in new[] { "name", "label", "title", "displayName", "fullName" })
                if (InvoiceExtraction.Text(item[key]) is { } text)
                    return text;

            var person = string.Join(" ", new[] { InvoiceExtraction.Text(item["firstName"]), InvoiceExtraction.Text(item["lastName"]) }
                .Where(part => part != null));
            return person.Length > 0 ? person : InvoiceExtraction.Text(item["email"]);
        }
    }

    /// <summary>
    /// Invitation à rejoindre un groupe de boutiques (GET /api/site/group-invitations?locale=fr → { invitations: [...] }) :
    /// { id, group, head, expiresAt, consent, consentVersion, sameCompanyConsent, sameCompanyConsentVersion }. Les textes de
    /// consentement sont montrés en entier, tels que servis ; leur version est renvoyée telle quelle à l'acceptation.
    /// </summary>
    public sealed class GroupInvitation
    {
        public int Id { get; init; }
        public string? Group { get; init; }
        public string? Head { get; init; }
        public DateTime? ExpiresAt { get; init; }
        public string? Consent { get; init; }
        public JToken? ConsentVersion { get; init; }
        public string? SameCompanyConsent { get; init; }
        public JToken? SameCompanyConsentVersion { get; init; }

        public string GroupText => !string.IsNullOrWhiteSpace(Group) ? Group! : "Groupe de boutiques";

        public string HeadText => !string.IsNullOrWhiteSpace(Head) ? $"Directeur : {Head}" : string.Empty;

        public bool HasHead => HeadText.Length > 0;

        public string ExpiresText => ExpiresAt is { } date ? $"Valable jusqu'au {TileScreenDates.DateTimeText(date)}" : string.Empty;

        public bool HasExpires => ExpiresText.Length > 0;

        public bool HasConsent => !string.IsNullOrWhiteSpace(Consent);

        /// <summary>La 2e case « Même entreprise » n'apparaît que si le serveur sert ce texte.</summary>
        public bool HasSameCompanyConsent => !string.IsNullOrWhiteSpace(SameCompanyConsent);

        /// <summary>Corps de l'acceptation : { consent } et, si « Même entreprise » est cochée, { sameCompany: true, sameCompanyConsent }.</summary>
        public JObject AcceptBody(bool sameCompany)
        {
            var body = new JObject { ["consent"] = ConsentVersion?.DeepClone() ?? JValue.CreateNull() };
            if (sameCompany && HasSameCompanyConsent)
            {
                body["sameCompany"] = true;
                body["sameCompanyConsent"] = SameCompanyConsentVersion?.DeepClone() ?? JValue.CreateNull();
            }
            return body;
        }

        public static GroupInvitation Read(JObject item) => new()
        {
            Id = InvoiceExtraction.Int(item["id"]) ?? 0,
            Group = JsonNames.Name(item["group"]),
            Head = JsonNames.Name(item["head"]),
            ExpiresAt = TileScreenDates.Parse(item["expiresAt"]),
            Consent = RawText(item["consent"]),
            ConsentVersion = Version(item["consentVersion"]),
            SameCompanyConsent = RawText(item["sameCompanyConsent"]),
            SameCompanyConsentVersion = Version(item["sameCompanyConsentVersion"]),
        };

        public static List<GroupInvitation> ReadList(JToken? json)
        {
            var items = json switch
            {
                JObject root => root["invitations"] as JArray,
                JArray array => array,
                _ => null,
            };
            return items?.OfType<JObject>().Select(Read).Where(invitation => invitation.Id > 0).ToList() ?? new List<GroupInvitation>();
        }

        /// <summary>Texte de consentement gardé ENTIER, sans retouche (pas de Trim des lignes) ; vide : null.</summary>
        internal static string? RawText(JToken? token) =>
            token is JValue { Type: JTokenType.String } value && !string.IsNullOrWhiteSpace(value.Value<string>()) ? value.Value<string>() : null;

        internal static JToken? Version(JToken? token) =>
            token == null || token.Type is JTokenType.Null or JTokenType.Undefined ? null : token.DeepClone();
    }

    /// <summary>
    /// Lien « même entreprise » avec le siège du groupe (GET /api/site/group-same-company?locale=fr) :
    /// { sameCompany, since, request: null | { id, group, head, expiresAt, consent, consentVersion } }.
    /// </summary>
    public sealed class GroupSameCompany
    {
        public bool SameCompany { get; init; }
        public DateTime? Since { get; init; }
        public SameCompanyRequest? Request { get; init; }

        public string SinceText => Since is { } date ? $"Lié depuis le {TileScreenDates.DayText(date)}" : "Lié";

        public static GroupSameCompany Read(JToken? json)
        {
            if (json is not JObject root)
                return new GroupSameCompany();
            return new GroupSameCompany
            {
                SameCompany = TileScreenDates.Bool(root["sameCompany"]) == true,
                Since = TileScreenDates.Parse(root["since"]),
                Request = root["request"] is JObject request && SameCompanyRequest.Read(request) is { Id: > 0 } read ? read : null,
            };
        }
    }

    /// <summary>Demande du siège : reconnaître que la boutique appartient à la même entreprise.</summary>
    public sealed class SameCompanyRequest
    {
        public int Id { get; init; }
        public string? Group { get; init; }
        public string? Head { get; init; }
        public DateTime? ExpiresAt { get; init; }
        public string? Consent { get; init; }
        public JToken? ConsentVersion { get; init; }

        public string GroupText => !string.IsNullOrWhiteSpace(Group) ? Group! : "Groupe de boutiques";

        public string HeadText => !string.IsNullOrWhiteSpace(Head) ? $"Directeur : {Head}" : string.Empty;

        public bool HasHead => HeadText.Length > 0;

        public string ExpiresText => ExpiresAt is { } date ? $"Valable jusqu'au {TileScreenDates.DateTimeText(date)}" : string.Empty;

        public bool HasExpires => ExpiresText.Length > 0;

        public JObject ConfirmBody() => new() { ["consent"] = ConsentVersion?.DeepClone() ?? JValue.CreateNull() };

        public static SameCompanyRequest Read(JObject item) => new()
        {
            Id = InvoiceExtraction.Int(item["id"]) ?? 0,
            Group = JsonNames.Name(item["group"]),
            Head = JsonNames.Name(item["head"]),
            ExpiresAt = TileScreenDates.Parse(item["expiresAt"]),
            Consent = GroupInvitation.RawText(item["consent"]),
            ConsentVersion = GroupInvitation.Version(item["consentVersion"]),
        };
    }

    /// <summary>Codes d'erreur des invitations et du lien « même entreprise », en français.</summary>
    public static class GroupInvitationErrors
    {
        public const string ManagerOnlyText = "Réservé au gérant de la boutique.";

        public static string? MessageFor(string? code, int? retryAfterSeconds = null) => code switch
        {
            "GROUP_INVITATION_NOT_FOUND" => "Cette invitation n'existe plus.",
            "SAME_COMPANY_REQUEST_NOT_FOUND" => "Cette demande n'existe plus.",
            "GROUP_ALREADY_MEMBER" => "Votre boutique fait déjà partie d'un groupe.",
            "GROUP_SHOP_LIMIT" => "Ce groupe a atteint son nombre maximal de boutiques.",
            "GROUP_CONSENT_REQUIRED" => "Cochez « J'ai lu et j'accepte » pour continuer.",
            "SAME_COMPANY_NOT_SET" => "Votre boutique n'est pas liée au siège : il n'y a rien à retirer.",
            "GROUP_FORBIDDEN" or "MODE_FORBIDDEN" => ManagerOnlyText,
            "RATE_LIMITED" => $"Trop de tentatives. Veuillez patienter {retryAfterSeconds ?? 60} secondes.",
            _ => null,
        };

        public static bool IsManagerOnly(ApiException exception) =>
            exception.StatusCode == HttpStatusCode.Forbidden || exception.ApiError.Code is "GROUP_FORBIDDEN" or "MODE_FORBIDDEN";

        public static TileActionRefusal From(ApiException exception)
        {
            var error = exception.ApiError;
            var code = error.Code ?? string.Empty;
            var message = MessageFor(code, error.RetryAfterSeconds) ?? error.Message;
            if (IsManagerOnly(exception))
                return new TileActionRefusal { Code = code, Message = ManagerOnlyText, Outcome = TileActionOutcome.ReadOnly };

            var status = (int?)exception.StatusCode;
            if (status == 422 || code == "GROUP_CONSENT_REQUIRED")
                return new TileActionRefusal { Code = code, Message = message, Outcome = TileActionOutcome.Validation };

            var reload = status is (int)HttpStatusCode.NotFound or (int)HttpStatusCode.Conflict;
            return new TileActionRefusal { Code = code, Message = message, Outcome = reload ? TileActionOutcome.Reload : TileActionOutcome.Message };
        }
    }
}
