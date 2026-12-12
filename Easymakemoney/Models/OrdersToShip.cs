using System.Globalization;
using System.Net;
using Easymakemoney.Services.Api;
using Easymakemoney.Utilities;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>Lecture tolérante des dates des écrans ouverts depuis les vignettes (chaîne du serveur, ou date déjà lue par Newtonsoft).</summary>
    public static class TileScreenDates
    {
        private static readonly string[] LocalFormats =
        {
            "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd",
        };

        /// <summary>
        /// « AAAA-MM-JJ HH:MM » ou « AAAA-MM-JJ » : l'heure de la boutique, gardée telle quelle. Une date avec fuseau
        /// (« 2026-12-11T14:30:00+00:00 ») est ramenée à l'heure du téléphone.
        /// </summary>
        public static DateTime? Parse(JToken? token)
        {
            switch (token)
            {
                case JValue { Value: DateTime dateTime }:
                    return dateTime.Kind == DateTimeKind.Utc ? dateTime.ToLocalTime() : dateTime;
                case JValue { Value: DateTimeOffset offset }:
                    return offset.LocalDateTime;
                case JValue { Type: JTokenType.String } value:
                    var text = value.Value<string>()?.Trim();
                    if (string.IsNullOrEmpty(text))
                        return null;
                    if (DateTime.TryParseExact(text, LocalFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
                        return local;
                    if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
                        return parsed.LocalDateTime;
                    return null;
                default:
                    return null;
            }
        }

        /// <summary>« 11 décembre 2026 à 14 h 30 ».</summary>
        public static string DateTimeText(DateTime date) => FrenchDate.Format(date, "d MMMM yyyy 'à' H' h 'mm");

        /// <summary>« 11 décembre 2026 ».</summary>
        public static string DayText(DateTime date) => FrenchDate.Format(date, "d MMMM yyyy");

        /// <summary>Booléen lu au plus juste : true, 1 ou « 1 », « true ».</summary>
        public static bool? Bool(JToken? token) => token switch
        {
            JValue { Type: JTokenType.Boolean } value => value.Value<bool>(),
            JValue { Type: JTokenType.Integer } value => value.Value<long>() != 0,
            JValue { Type: JTokenType.String } value => value.Value<string>() switch
            {
                "1" or "true" => true,
                "0" or "false" => false,
                _ => null,
            },
            _ => null,
        };
    }

    /// <summary>
    /// Commande en ligne à expédier ou en route (GET /api/site/commandes/a-traiter, écran « Commandes à expédier ») :
    /// { id, reference, date « AAAA-MM-JJ HH:MM », statusId, status, totalCents, customer, email, shippedAt } ; customer et email
    /// peuvent être nuls.
    /// </summary>
    public sealed class OrderToShip
    {
        public int Id { get; init; }
        public string? Reference { get; init; }
        public DateTime? Date { get; init; }
        public int? StatusId { get; init; }
        public string? Status { get; init; }
        public long TotalCents { get; init; }
        public string? Customer { get; init; }
        public string? Email { get; init; }
        public DateTime? ShippedAt { get; init; }

        /// <summary>Devise des montants (celle de la réponse si elle la donne) ; nulle : la devise du site déjà connue.</summary>
        public string? Currency { get; init; }

        public string ReferenceText => !string.IsNullOrWhiteSpace(Reference) ? Reference! : $"Commande n° {Id}";

        public string DateText => Date is { } date ? TileScreenDates.DateTimeText(date) : string.Empty;

        public bool HasDateText => DateText.Length > 0;

        public string TotalText => SiteCurrency.FormatCents(TotalCents, null, Currency);

        public bool HasCustomer => !string.IsNullOrWhiteSpace(Customer);

        public bool HasEmail => !string.IsNullOrWhiteSpace(Email);

        public bool HasStatus => !string.IsNullOrWhiteSpace(Status);

        public string ShippedText => ShippedAt is { } date ? $"Expédiée le {TileScreenDates.DateTimeText(date)}" : string.Empty;

        public bool HasShippedText => ShippedText.Length > 0;

        public static OrderToShip Read(JObject item, string? currency = null) => new()
        {
            Id = InvoiceExtraction.Int(item["id"]) ?? 0,
            Reference = InvoiceExtraction.Text(item["reference"]),
            Date = TileScreenDates.Parse(item["date"]),
            StatusId = InvoiceExtraction.Int(item["statusId"]),
            Status = InvoiceExtraction.Text(item["status"]),
            TotalCents = InvoiceExtraction.Long(item["totalCents"]) ?? 0,
            Customer = InvoiceExtraction.Text(item["customer"]),
            Email = InvoiceExtraction.Text(item["email"]),
            ShippedAt = TileScreenDates.Parse(item["shippedAt"]),
            Currency = currency,
        };
    }

    /// <summary>
    /// Réponse de GET /api/site/commandes/a-traiter?limit=100 : { toShip[], toCapture[], incomplete[], inTransit[],
    /// counts { toShip, toCapture, incomplete, inTransit, total }, readOnly? }. L'écran ne montre que toShip et inTransit.
    /// </summary>
    public sealed class OrdersToShipList
    {
        public const int Limit = 100;

        public List<OrderToShip> ToShip { get; init; } = new();
        public List<OrderToShip> InTransit { get; init; } = new();

        /// <summary>Totaux du serveur (au-delà de la limite) ; à défaut, le nombre de lignes reçues.</summary>
        public int ToShipCount { get; init; }
        public int InTransitCount { get; init; }

        /// <summary>readOnly : directeur de groupe entré dans la boutique, aucun geste.</summary>
        public bool ReadOnly { get; init; }

        public static OrdersToShipList Read(JToken? json)
        {
            if (json is not JObject root)
                return new OrdersToShipList();

            var currency = InvoiceExtraction.Text(root["siteCurrency"]) ?? InvoiceExtraction.Text(root["currency"]);
            var toShip = Rows(root["toShip"], currency);
            var inTransit = Rows(root["inTransit"], currency);
            var counts = root["counts"] as JObject;
            return new OrdersToShipList
            {
                ToShip = toShip,
                InTransit = inTransit,
                ToShipCount = Math.Max(InvoiceExtraction.Int(counts?["toShip"]) ?? 0, toShip.Count),
                InTransitCount = Math.Max(InvoiceExtraction.Int(counts?["inTransit"]) ?? 0, inTransit.Count),
                ReadOnly = TileScreenDates.Bool(root["readOnly"]) == true,
            };
        }

        private static List<OrderToShip> Rows(JToken? token, string? currency) =>
            (token as JArray)?.OfType<JObject>()
                .Select(item => OrderToShip.Read(item, currency))
                .Where(order => order.Id > 0)
                .ToList() ?? new List<OrderToShip>();
    }

    /// <summary>Réponse de POST …/expedier : { shipped: true, notified, trackingUrl, sheet }.</summary>
    public sealed class OrderShipResult
    {
        public bool Shipped { get; init; }
        public bool Notified { get; init; }
        public string? TrackingUrl { get; init; }

        public static OrderShipResult Read(JToken? json) => json is JObject root
            ? new OrderShipResult
            {
                Shipped = TileScreenDates.Bool(root["shipped"]) ?? true,
                Notified = TileScreenDates.Bool(root["notified"]) == true,
                TrackingUrl = InvoiceExtraction.Text(root["trackingUrl"]),
            }
            : new OrderShipResult { Shipped = true };

        public string Message => Notified
            ? "Commande marquée expédiée. Le client est prévenu."
            : "Commande marquée expédiée.";
    }

    /// <summary>Saisie du formulaire « Marquer expédiée », vérifiée avant l'envoi (mêmes limites que le serveur).</summary>
    public sealed class ShipFormInput
    {
        public const int CarrierMax = 100;
        public const int TrackingNumberMax = 100;
        public const int TrackingUrlMax = 500;

        public string? Carrier { get; init; }
        public string? TrackingNumber { get; init; }
        public string? TrackingUrl { get; init; }
        public bool Notify { get; init; } = true;

        /// <summary>Erreurs par champ (carrier, trackingNumber, trackingUrl) ; vide si la saisie est bonne.</summary>
        public Dictionary<string, string> Validate()
        {
            var errors = new Dictionary<string, string>();
            var carrier = Carrier?.Trim() ?? string.Empty;
            if (carrier.Length == 0)
                errors["carrier"] = "Indiquez le transporteur.";
            else if (carrier.Length > CarrierMax)
                errors["carrier"] = $"{CarrierMax} caractères au plus.";

            if ((TrackingNumber?.Trim().Length ?? 0) > TrackingNumberMax)
                errors["trackingNumber"] = $"{TrackingNumberMax} caractères au plus.";

            var url = TrackingUrl?.Trim() ?? string.Empty;
            if (url.Length > TrackingUrlMax)
                errors["trackingUrl"] = $"{TrackingUrlMax} caractères au plus.";
            else if (url.Length > 0 && !IsHttpUrl(url))
                errors["trackingUrl"] = "Saisissez une adresse qui commence par http:// ou https://.";

            return errors;
        }

        /// <summary>Corps de la demande : les champs facultatifs vides ne partent pas.</summary>
        public Dictionary<string, object> Body()
        {
            var body = new Dictionary<string, object> { ["carrier"] = Carrier?.Trim() ?? string.Empty };
            if (!string.IsNullOrWhiteSpace(TrackingNumber))
                body["trackingNumber"] = TrackingNumber.Trim();
            if (!string.IsNullOrWhiteSpace(TrackingUrl))
                body["trackingUrl"] = TrackingUrl.Trim();
            body["notify"] = Notify;
            return body;
        }

        public static bool IsHttpUrl(string text) =>
            Uri.TryCreate(text, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && !string.IsNullOrEmpty(uri.Host);
    }

    /// <summary>Ce que l'écran fait après un refus du serveur.</summary>
    public enum TileActionOutcome
    {
        /// <summary>Le message est montré ; rien d'autre.</summary>
        Message,
        /// <summary>Le message est montré, puis la liste est relue (409, élément disparu).</summary>
        Reload,
        /// <summary>403 : l'écran passe en lecture seule.</summary>
        ReadOnly,
        /// <summary>422 : les messages vont sous les champs.</summary>
        Validation,
    }

    /// <summary>Refus traduit pour le gérant.</summary>
    public sealed class TileActionRefusal
    {
        public string Code { get; init; } = string.Empty;
        public string Message { get; init; } = string.Empty;
        public TileActionOutcome Outcome { get; init; }

        /// <summary>422 : message par champ (chemin du serveur → message).</summary>
        public Dictionary<string, string> FieldErrors { get; init; } = new();
    }

    /// <summary>Codes d'erreur des gestes « Marquer expédiée » et « Marquer livrée », en français.</summary>
    public static class OrderShippingErrors
    {
        public const string ReadOnlyText = "Lecture seule : vous ne pouvez pas modifier les commandes de cette boutique.";

        public static string? MessageFor(string? code, int? retryAfterSeconds = null) => code switch
        {
            "ORDER_NOT_FOUND" => "Cette commande n'existe plus.",
            "COUNTER_SALE" => "C'est une vente au comptoir : il n'y a rien à expédier.",
            "ORDER_CANCELLED" => "Cette commande a été annulée.",
            "ALREADY_SHIPPED" => "Cette commande est déjà marquée expédiée.",
            "ORDER_UNPAID" => "Cette commande n'est pas payée : elle ne peut pas être expédiée.",
            "STATUS_NOT_SHIPPABLE" => "L'état de cette commande ne permet pas de l'expédier.",
            "NOT_SHIPPED" => "Cette commande n'a pas encore été expédiée : elle ne peut pas être marquée livrée.",
            "ORDER_BUSY" => "Cette commande est en cours de modification : réessayez dans un instant.",
            "RATE_LIMITED" => $"Trop de tentatives. Veuillez patienter {retryAfterSeconds ?? 60} secondes.",
            "MODE_FORBIDDEN" or "FORBIDDEN" => ReadOnlyText,
            "VALIDATION_FAILED" => "Vérifiez les champs signalés.",
            _ => null,
        };

        public static TileActionRefusal From(ApiException exception)
        {
            var error = exception.ApiError;
            var code = error.Code ?? string.Empty;
            var status = (int?)exception.StatusCode;
            var message = MessageFor(code, error.RetryAfterSeconds) ?? error.Message;

            if (status == (int)HttpStatusCode.Forbidden || code is "MODE_FORBIDDEN" or "FORBIDDEN")
                return new TileActionRefusal { Code = code, Message = ReadOnlyText, Outcome = TileActionOutcome.ReadOnly };

            if (status == 422 || code == "VALIDATION_FAILED")
            {
                var fields = new Dictionary<string, string>();
                foreach (var item in error.Errors)
                {
                    var key = FieldKey(item.Path);
                    if (!fields.ContainsKey(key))
                        fields[key] = item.Message;
                }
                return new TileActionRefusal { Code = code, Message = message, Outcome = TileActionOutcome.Validation, FieldErrors = fields };
            }

            var reload = status == (int)HttpStatusCode.Conflict || status == (int)HttpStatusCode.NotFound;
            return new TileActionRefusal { Code = code, Message = message, Outcome = reload ? TileActionOutcome.Reload : TileActionOutcome.Message };
        }

        /// <summary>Chemin d'un champ du serveur (« carrier », « [trackingUrl] », « body.trackingUrl ») ramené au nom du champ ; sinon « general ».</summary>
        public static string FieldKey(string? path)
        {
            var name = (path ?? string.Empty).Trim().Trim('[', ']');
            var dot = name.LastIndexOf('.');
            if (dot >= 0)
                name = name[(dot + 1)..];
            return name switch
            {
                "carrier" => "carrier",
                "trackingNumber" => "trackingNumber",
                "trackingUrl" => "trackingUrl",
                _ => "general",
            };
        }
    }
}
