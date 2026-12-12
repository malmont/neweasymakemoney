using System.Net;
using Easymakemoney.Services.Api;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>
    /// Fil de messages d'un abonnement (GET /api/site/abonnements/fils?locale=fr → { threads: [...] }) :
    /// { subscriptionId, plan, unread, lastAt, customer }.
    /// </summary>
    public sealed class SubscriberThread
    {
        public int SubscriptionId { get; init; }
        public string? Plan { get; init; }
        public int Unread { get; init; }
        public DateTime? LastAt { get; init; }
        public string? Customer { get; init; }

        public string CustomerText => !string.IsNullOrWhiteSpace(Customer) ? Customer! : $"Abonnement n° {SubscriptionId}";

        public bool HasPlan => !string.IsNullOrWhiteSpace(Plan);

        public bool HasUnread => Unread > 0;

        public string UnreadText => Unread switch
        {
            <= 0 => string.Empty,
            1 => "1 non lu",
            _ => $"{Unread} non lus",
        };

        public string LastText => LastAt is { } date ? $"Dernier message le {TileScreenDates.DateTimeText(date)}" : string.Empty;

        public bool HasLast => LastText.Length > 0;

        public static SubscriberThread Read(JObject item) => new()
        {
            SubscriptionId = InvoiceExtraction.Int(item["subscriptionId"]) ?? 0,
            Plan = JsonNames.Name(item["plan"]),
            Unread = InvoiceExtraction.Int(item["unread"]) ?? 0,
            LastAt = TileScreenDates.Parse(item["lastAt"]),
            Customer = JsonNames.Name(item["customer"]),
        };

        public static List<SubscriberThread> ReadList(JToken? json)
        {
            var items = json switch
            {
                JObject root => root["threads"] as JArray,
                JArray array => array,
                _ => null,
            };
            return items?.OfType<JObject>().Select(Read).Where(thread => thread.SubscriptionId > 0).ToList() ?? new List<SubscriberThread>();
        }
    }

    /// <summary>
    /// Message d'un fil (GET /api/site/abonnements/{id}/fil → { messages: [...] }, 50 par page, dates ATOM) :
    /// { id, author, authorName, body, occurrenceId, createdAt, read }.
    /// </summary>
    public sealed class SubscriberMessage
    {
        public int Id { get; init; }
        public string? Author { get; init; }
        public string? AuthorName { get; init; }
        public string Body { get; init; } = string.Empty;
        public int? OccurrenceId { get; init; }
        public DateTime? CreatedAt { get; init; }
        public bool IsRead { get; init; }

        /// <summary>
        /// Message de l'abonné (« customer », « subscriber », « client ») ; tout autre auteur est la boutique. La liste des valeurs
        /// d'author n'est pas fixée par le contrat.
        /// </summary>
        public bool IsFromSubscriber => Author is "customer" or "subscriber" or "client";

        public bool IsFromShop => !IsFromSubscriber;

        public string AuthorText => !string.IsNullOrWhiteSpace(AuthorName) ? AuthorName! : IsFromSubscriber ? "Abonné" : "Boutique";

        public string DateText => CreatedAt is { } date ? TileScreenDates.DateTimeText(date) : string.Empty;

        public static SubscriberMessage Read(JObject item) => new()
        {
            Id = InvoiceExtraction.Int(item["id"]) ?? 0,
            Author = InvoiceExtraction.Text(item["author"]),
            AuthorName = InvoiceExtraction.Text(item["authorName"]),
            Body = item["body"] is JValue { Type: JTokenType.String } body ? body.Value<string>() ?? string.Empty : string.Empty,
            OccurrenceId = InvoiceExtraction.Int(item["occurrenceId"]),
            CreatedAt = TileScreenDates.Parse(item["createdAt"]),
            IsRead = TileScreenDates.Bool(item["read"]) == true,
        };

        public static List<SubscriberMessage> ReadList(JToken? json)
        {
            var items = json switch
            {
                JObject root => root["messages"] as JArray,
                JArray array => array,
                _ => null,
            };
            return items?.OfType<JObject>().Select(Read).Where(message => message.Id > 0).ToList() ?? new List<SubscriberMessage>();
        }

        /// <summary>Ordre d'affichage : du plus ancien au plus récent, quel que soit l'ordre servi.</summary>
        public static IEnumerable<SubscriberMessage> Chronological(IEnumerable<SubscriberMessage> messages) =>
            messages.OrderBy(message => message.CreatedAt ?? DateTime.MinValue).ThenBy(message => message.Id);
    }

    /// <summary>Réponse de POST /api/site/abonnements/{id}/fil : 201 { message, emailed }.</summary>
    public sealed class SubscriberReplyResult
    {
        public const string EmailedText = "L'abonné est prévenu par courriel.";
        public const string AlreadyEmailedText = "Courriel déjà envoyé dans l'heure.";

        public SubscriberMessage? Message { get; init; }
        public bool Emailed { get; init; }

        public string Notice => Emailed ? EmailedText : AlreadyEmailedText;

        public static SubscriberReplyResult Read(JToken? json) => json is JObject root
            ? new SubscriberReplyResult
            {
                Message = root["message"] is JObject message && SubscriberMessage.Read(message) is { Id: > 0 } read ? read : null,
                Emailed = TileScreenDates.Bool(root["emailed"]) == true,
            }
            : new SubscriberReplyResult();
    }

    /// <summary>Règles et codes d'erreur des messages des abonnés, en français.</summary>
    public static class SubscriberMessageErrors
    {
        public const int MaxBody = 2000;
        public const int PageSize = 50;
        public const string ManagerOnlyText = "Réservé au gérant de la boutique.";

        /// <summary>Erreur de la saisie (1 à 2000 caractères), vide si elle est bonne.</summary>
        public static string ValidateBody(string? body)
        {
            var text = body?.Trim() ?? string.Empty;
            if (text.Length == 0)
                return "Écrivez votre réponse.";
            return text.Length > MaxBody ? $"{MaxBody} caractères au plus ({text.Length} saisis)." : string.Empty;
        }

        public static string? MessageFor(string? code, int? retryAfterSeconds = null) => code switch
        {
            "SUBSCRIPTION_NOT_FOUND" => "Cet abonnement n'existe plus.",
            "BODY_REQUIRED" => "Écrivez votre réponse.",
            "BODY_TOO_LONG" => $"Votre réponse dépasse {MaxBody} caractères.",
            "BEFORE_INVALID" => "Les messages plus anciens n'ont pas pu être chargés. Actualisez le fil.",
            "MODE_FORBIDDEN" => ManagerOnlyText,
            "RATE_LIMITED" => $"Trop de tentatives. Veuillez patienter {retryAfterSeconds ?? 60} secondes.",
            _ => null,
        };

        public static bool IsManagerOnly(ApiException exception) =>
            exception.StatusCode == HttpStatusCode.Forbidden || exception.ApiError.Code == "MODE_FORBIDDEN";

        public static string Message(ApiException exception) =>
            IsManagerOnly(exception)
                ? ManagerOnlyText
                : MessageFor(exception.ApiError.Code, exception.ApiError.RetryAfterSeconds) ?? exception.ApiError.Message;
    }
}
