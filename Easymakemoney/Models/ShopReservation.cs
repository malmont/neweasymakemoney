using System.Globalization;
using System.Net;
using Easymakemoney.Services.Api;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Models
{
    /// <summary>
    /// Réservation de la boutique (GET /api/site/reservations-boutique?status=pending) : { id, serviceId, serviceName, forfaitName,
    /// date, slot « HH:MM », guests, clientName, clientEmail, clientPhone, notes, status, createdAt }. clientEmail, clientPhone et notes
    /// peuvent manquer ou être nuls : l'écran ne montre que ce qui est présent.
    /// </summary>
    public sealed class ShopReservation
    {
        public int Id { get; init; }
        public int? ServiceId { get; init; }
        public string? ServiceName { get; init; }
        public string? ForfaitName { get; init; }
        public DateTime? Date { get; init; }
        public string? Slot { get; init; }
        public int? Guests { get; init; }
        public string? ClientName { get; init; }
        public string? ClientEmail { get; init; }
        public string? ClientPhone { get; init; }
        public string? Notes { get; init; }
        public string? Status { get; init; }
        public DateTime? CreatedAt { get; init; }

        public string TitleText => !string.IsNullOrWhiteSpace(ServiceName) ? ServiceName! : $"Réservation n° {Id}";

        public bool HasForfait => !string.IsNullOrWhiteSpace(ForfaitName);

        /// <summary>« Le 12 décembre 2026 à 14 h 30 » ; sans date ni créneau : vide.</summary>
        public string WhenText
        {
            get
            {
                var slot = SlotText(Slot);
                if (Date is { } date)
                    return slot.Length > 0 ? $"Le {TileScreenDates.DayText(date)} à {slot}" : $"Le {TileScreenDates.DayText(date)}";
                return slot.Length > 0 ? $"À {slot}" : string.Empty;
            }
        }

        public bool HasWhenText => WhenText.Length > 0;

        public string GuestsText => Guests is int count && count > 0 ?(count == 1 ? "1 personne" : $"{count} personnes") : string.Empty;

        public bool HasGuests => GuestsText.Length > 0;

        public bool HasClientName => !string.IsNullOrWhiteSpace(ClientName);
        public bool HasClientEmail => !string.IsNullOrWhiteSpace(ClientEmail);
        public bool HasClientPhone => !string.IsNullOrWhiteSpace(ClientPhone);
        public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);

        public string CreatedText => CreatedAt is { } date ? $"Demandée le {TileScreenDates.DateTimeText(date)}" : string.Empty;

        public bool HasCreatedText => CreatedText.Length > 0;

        /// <summary>« 14:30 » → « 14 h 30 » ; un créneau illisible est gardé tel quel.</summary>
        public static string SlotText(string? slot)
        {
            if (string.IsNullOrWhiteSpace(slot))
                return string.Empty;
            var text = slot.Trim();
            return TimeSpan.TryParseExact(text, new[] { @"hh\:mm", @"h\:mm", @"hh\:mm\:ss" }, CultureInfo.InvariantCulture, out var time)
                ? $"{time.Hours} h {time.Minutes:00}"
                : text;
        }

        public static ShopReservation Read(JObject item) => new()
        {
            Id = InvoiceExtraction.Int(item["id"]) ?? 0,
            ServiceId = InvoiceExtraction.Int(item["serviceId"]),
            ServiceName = InvoiceExtraction.Text(item["serviceName"]),
            ForfaitName = InvoiceExtraction.Text(item["forfaitName"]),
            Date = TileScreenDates.Parse(item["date"]),
            Slot = SlotValue(item["slot"]),
            Guests = InvoiceExtraction.Int(item["guests"]),
            ClientName = InvoiceExtraction.Text(item["clientName"]),
            ClientEmail = InvoiceExtraction.Text(item["clientEmail"]),
            ClientPhone = InvoiceExtraction.Text(item["clientPhone"]),
            Notes = InvoiceExtraction.Text(item["notes"]),
            Status = InvoiceExtraction.Text(item["status"]),
            CreatedAt = TileScreenDates.Parse(item["createdAt"]),
        };

        /// <summary>Le créneau « 14:30 » : une date déjà lue par Newtonsoft redevient « HH:mm ».</summary>
        private static string? SlotValue(JToken? token) => token is JValue { Value: DateTime time }
            ? time.ToString("HH:mm", CultureInfo.InvariantCulture)
            : InvoiceExtraction.Text(token);
    }

    /// <summary>Réponse de GET /api/site/reservations-boutique?status=pending&amp;limit=50 : { items[], total }.</summary>
    public sealed class ShopReservationList
    {
        public const int Limit = 50;

        public List<ShopReservation> Items { get; init; } = new();
        public int Total { get; init; }

        public static ShopReservationList Read(JToken? json)
        {
            var items = json switch
            {
                JObject root => root["items"] as JArray,
                JArray array => array,
                _ => null,
            };
            var list = items?.OfType<JObject>().Select(ShopReservation.Read).Where(reservation => reservation.Id > 0).ToList()
                ?? new List<ShopReservation>();
            var total = json is JObject withTotal ? InvoiceExtraction.Int(withTotal["total"]) ?? 0 : 0;
            return new ShopReservationList { Items = list, Total = Math.Max(total, list.Count) };
        }
    }

    /// <summary>Réponse de POST …/confirmer et …/annuler : { reservation, changed, emailRequested }.</summary>
    public sealed class ShopReservationChange
    {
        public bool Changed { get; init; } = true;
        public bool EmailRequested { get; init; }

        public static ShopReservationChange Read(JToken? json) => json is JObject root
            ? new ShopReservationChange
            {
                Changed = TileScreenDates.Bool(root["changed"]) ?? true,
                EmailRequested = TileScreenDates.Bool(root["emailRequested"]) == true,
            }
            : new ShopReservationChange();

        public string Message(bool accepted)
        {
            if (!Changed)
                return accepted ? "Cette réservation était déjà acceptée." : "Cette réservation était déjà refusée.";
            var done = accepted ? "Réservation acceptée." : "Réservation refusée.";
            return EmailRequested ? $"{done} Le client va recevoir un courriel." : done;
        }
    }

    /// <summary>Codes d'erreur des gestes « Accepter » et « Refuser », en français.</summary>
    public static class ShopReservationErrors
    {
        public const string ReadOnlyText = "Lecture seule : vous ne pouvez pas modifier les réservations de cette boutique.";

        public static string? MessageFor(string? code, int? retryAfterSeconds = null) => code switch
        {
            "RESERVATION_NOT_FOUND" => "Cette réservation n'existe plus.",
            "RESERVATION_CANCELLED" => "Cette réservation a déjà été annulée.",
            "MODE_FORBIDDEN" => ReadOnlyText,
            "RATE_LIMITED" => $"Trop de tentatives. Veuillez patienter {retryAfterSeconds ?? 60} secondes.",
            _ => null,
        };

        public static TileActionRefusal From(ApiException exception)
        {
            var error = exception.ApiError;
            var code = error.Code ?? string.Empty;
            var status = (int?)exception.StatusCode;
            if (code == "MODE_FORBIDDEN")
                return new TileActionRefusal { Code = code, Message = ReadOnlyText, Outcome = TileActionOutcome.ReadOnly };

            var message = MessageFor(code, error.RetryAfterSeconds) ?? error.Message;
            var reload = status == (int)HttpStatusCode.Conflict || status == (int)HttpStatusCode.NotFound;
            return new TileActionRefusal { Code = code, Message = message, Outcome = reload ? TileActionOutcome.Reload : TileActionOutcome.Message };
        }
    }
}
