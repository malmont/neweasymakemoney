using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Api;
using Easymakemoney.Services;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Utilities;
using Microsoft.Maui.Graphics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>
/// Lecture des réponses et traduction des refus des écrans ouverts depuis les vignettes : « Commandes à expédier »,
/// « Réservations en attente », « Santé de la caisse ».
/// </summary>
public class TileScreensTests
{
    /// <summary>Comme HttpService : la réponse passe par JsonConvert (les dates ISO peuvent devenir des DateTime).</summary>
    private static JObject Parse(string json) => JsonConvert.DeserializeObject<JObject>(json)!;

    internal static ApiException Api(HttpStatusCode status, string json) =>
        new(ApiError.FromHttpResponse(json, status, null), status);

    // ── Commandes à expédier ────────────────────────────────────────────────

    private const string OrdersJson = """
    {
      "toShip": [
        { "id": 12, "reference": "WEB-0012", "date": "2026-12-11 14:30", "statusId": 2, "status": "Payée", "totalCents": 4590,
          "customer": "Léa Martin", "email": "lea@example.com", "shippedAt": null },
        { "id": 13, "reference": null, "date": "2026-12-01 09:05", "statusId": 2, "status": "Payée", "totalCents": 1000,
          "customer": null, "email": null, "shippedAt": null },
        { "id": 0, "reference": "SANS-ID" }
      ],
      "toCapture": [ { "id": 99, "reference": "X" } ],
      "incomplete": [],
      "inTransit": [
        { "id": 7, "reference": "WEB-0007", "date": "2026-12-08 10:00", "statusId": 4, "status": "Expédiée", "totalCents": 2500,
          "customer": "Paul", "email": null, "shippedAt": "2026-12-09 16:45" }
      ],
      "counts": { "toShip": 140, "toCapture": 1, "incomplete": 0, "inTransit": 1, "total": 142 },
      "siteCurrency": "CAD"
    }
    """;

    [Fact]
    public void Orders_ReadsBothSections_AndIgnoresTheOthers()
    {
        var list = OrdersToShipList.Read(Parse(OrdersJson));

        Assert.Equal(new[] { 12, 13 }, list.ToShip.Select(order => order.Id));
        Assert.Equal(new[] { 7 }, list.InTransit.Select(order => order.Id));
        Assert.Equal(140, list.ToShipCount);
        Assert.Equal(1, list.InTransitCount);
        Assert.False(list.ReadOnly);

        var first = list.ToShip[0];
        Assert.Equal("WEB-0012", first.ReferenceText);
        Assert.Equal("11 décembre 2026 à 14 h 30", first.DateText);
        Assert.Equal(4590, first.TotalCents);
        Assert.Equal(SiteCurrency.FormatCents(4590, null, "CAD"), first.TotalText);
        Assert.Equal("Léa Martin", first.Customer);
        Assert.True(first.HasEmail);
        Assert.False(first.HasShippedText);
    }

    [Fact]
    public void Orders_NullCustomerAndEmail_AreHidden()
    {
        var order = OrdersToShipList.Read(Parse(OrdersJson)).ToShip[1];

        Assert.Equal("Commande n° 13", order.ReferenceText);
        Assert.False(order.HasCustomer);
        Assert.False(order.HasEmail);
        Assert.Equal("1er décembre 2026 à 9 h 05", order.DateText);
    }

    [Fact]
    public void Orders_InTransit_ShowsTheShippingDate()
    {
        var order = OrdersToShipList.Read(Parse(OrdersJson)).InTransit.Single();

        Assert.Equal("Expédiée le 9 décembre 2026 à 16 h 45", order.ShippedText);
    }

    [Fact]
    public void Orders_MissingFields_AreTolerated()
    {
        var list = OrdersToShipList.Read(Parse("""{ "toShip": [ { "id": 5 } ], "readOnly": true }"""));

        var order = list.ToShip.Single();
        Assert.Equal("Commande n° 5", order.ReferenceText);
        Assert.Equal(0, order.TotalCents);
        Assert.False(order.HasDateText);
        Assert.Empty(list.InTransit);
        Assert.Equal(1, list.ToShipCount);
        Assert.Equal(0, list.InTransitCount);
        Assert.True(list.ReadOnly);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void Orders_EmptyOrUnexpectedAnswer_GivesEmptyLists(string json)
    {
        var list = OrdersToShipList.Read(JToken.Parse(json));

        Assert.Empty(list.ToShip);
        Assert.Empty(list.InTransit);
        Assert.False(list.ReadOnly);
    }

    [Fact]
    public void ShipResult_ReadsNotified()
    {
        var notified = OrderShipResult.Read(Parse("""{ "shipped": true, "notified": true, "trackingUrl": "https://suivi.test/1", "sheet": {} }"""));
        var silent = OrderShipResult.Read(Parse("""{ "shipped": true, "notified": false, "trackingUrl": null }"""));

        Assert.True(notified.Notified);
        Assert.Equal("https://suivi.test/1", notified.TrackingUrl);
        Assert.Contains("Le client est prévenu", notified.Message);
        Assert.False(silent.Notified);
        Assert.Equal("Commande marquée expédiée.", silent.Message);
    }

    [Fact]
    public void ShipForm_CarrierRequired_AndLimits()
    {
        Assert.Equal("Indiquez le transporteur.", new ShipFormInput { Carrier = "  " }.Validate()["carrier"]);
        Assert.Contains("carrier", new ShipFormInput { Carrier = new string('a', 101) }.Validate().Keys);
        Assert.Contains("trackingNumber", new ShipFormInput { Carrier = "Postes", TrackingNumber = new string('1', 101) }.Validate().Keys);
        Assert.Contains("trackingUrl", new ShipFormInput { Carrier = "Postes", TrackingUrl = "https://a.test/" + new string('x', 490) }.Validate().Keys);
        Assert.Empty(new ShipFormInput { Carrier = new string('a', 100), TrackingNumber = new string('1', 100) }.Validate());
    }

    [Theory]
    [InlineData("https://suivi.test/123", true)]
    [InlineData("http://suivi.test", true)]
    [InlineData("ftp://suivi.test", false)]
    [InlineData("suivi.test/123", false)]
    [InlineData("javascript:alert(1)", false)]
    public void ShipForm_TrackingUrl_MustBeHttp(string url, bool valid)
    {
        var errors = new ShipFormInput { Carrier = "Postes", TrackingUrl = url }.Validate();

        Assert.Equal(valid, !errors.ContainsKey("trackingUrl"));
    }

    [Fact]
    public void ShipForm_Body_LeavesEmptyOptionalFieldsOut()
    {
        var bare = new ShipFormInput { Carrier = " Postes Canada ", TrackingNumber = " ", Notify = true }.Body();
        var full = new ShipFormInput { Carrier = "UPS", TrackingNumber = "1Z", TrackingUrl = "https://ups.test/1Z", Notify = false }.Body();

        Assert.Equal("""{"carrier":"Postes Canada","notify":true}""", JsonConvert.SerializeObject(bare));
        Assert.Equal("""{"carrier":"UPS","trackingNumber":"1Z","trackingUrl":"https://ups.test/1Z","notify":false}""", JsonConvert.SerializeObject(full));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "ORDER_NOT_FOUND", "Cette commande n'existe plus.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.Conflict, "COUNTER_SALE", "C'est une vente au comptoir : il n'y a rien à expédier.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.Conflict, "ORDER_CANCELLED", "Cette commande a été annulée.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.Conflict, "ALREADY_SHIPPED", "Cette commande est déjà marquée expédiée.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.Conflict, "ORDER_UNPAID", "Cette commande n'est pas payée : elle ne peut pas être expédiée.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.Conflict, "STATUS_NOT_SHIPPABLE", "L'état de cette commande ne permet pas de l'expédier.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.Conflict, "NOT_SHIPPED", "Cette commande n'a pas encore été expédiée : elle ne peut pas être marquée livrée.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.Conflict, "ORDER_BUSY", "Cette commande est en cours de modification : réessayez dans un instant.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.Forbidden, "MODE_FORBIDDEN", OrderShippingErrors.ReadOnlyText, TileActionOutcome.ReadOnly)]
    [InlineData(HttpStatusCode.Forbidden, "FORBIDDEN", OrderShippingErrors.ReadOnlyText, TileActionOutcome.ReadOnly)]
    public void OrderErrors_AreTranslated(HttpStatusCode status, string code, string message, TileActionOutcome outcome)
    {
        // Le message anglais éventuel du serveur ne passe pas : le texte français l'emporte.
        var refusal = OrderShippingErrors.From(Api(status, $$"""{ "error": "{{code}}", "message": "Server text" }"""));

        Assert.Equal(code, refusal.Code);
        Assert.Equal(message, refusal.Message);
        Assert.Equal(outcome, refusal.Outcome);
    }

    [Fact]
    public void OrderErrors_RateLimited_SaysHowLongToWait()
    {
        var refusal = OrderShippingErrors.From(Api((HttpStatusCode)429, """{ "error": "RATE_LIMITED", "retryAfter": 30 }"""));

        Assert.Equal("Trop de tentatives. Veuillez patienter 30 secondes.", refusal.Message);
        Assert.Equal(TileActionOutcome.Message, refusal.Outcome);
    }

    [Fact]
    public void OrderErrors_Validation_GoesUnderTheFields()
    {
        var refusal = OrderShippingErrors.From(Api(HttpStatusCode.UnprocessableEntity, """
            { "error": "VALIDATION_FAILED", "errors": [
              { "path": "carrier", "message": "Le transporteur est obligatoire." },
              { "path": "trackingUrl", "message": "Adresse invalide." },
              { "path": "other", "message": "Autre chose." } ] }
            """));

        Assert.Equal(TileActionOutcome.Validation, refusal.Outcome);
        Assert.Equal("Le transporteur est obligatoire.", refusal.FieldErrors["carrier"]);
        Assert.Equal("Adresse invalide.", refusal.FieldErrors["trackingUrl"]);
        Assert.Equal("Autre chose.", refusal.FieldErrors["general"]);
    }

    [Theory]
    [InlineData("carrier", "carrier")]
    [InlineData("[trackingNumber]", "trackingNumber")]
    [InlineData("body.trackingUrl", "trackingUrl")]
    [InlineData("notify", "general")]
    [InlineData(null, "general")]
    public void OrderErrors_FieldKey(string? path, string expected)
    {
        Assert.Equal(expected, OrderShippingErrors.FieldKey(path));
    }

    [Fact]
    public async Task OrdersService_Routes()
    {
        var http = new FakeHttpService { ResultToReturn = Parse(OrdersJson) };
        var service = new OrdersToShipService(http);

        var list = await service.GetAsync();
        await service.ShipAsync(12, new ShipFormInput { Carrier = "Postes" });
        await service.MarkDeliveredAsync(7);

        Assert.Equal(2, list.ToShip.Count);
        Assert.Equal("site/commandes/a-traiter?limit=100", http.RequestedUrls.Single());
        Assert.Equal("site/commandes/12/expedier", http.PostedAuthData[0].Url);
        Assert.Equal("""{"carrier":"Postes","notify":true}""", JsonConvert.SerializeObject(http.PostedAuthData[0].Data));
        Assert.Equal("site/commandes/7/livree", http.PostedAuthData[1].Url);
        Assert.Null(http.PostedAuthData[1].Data);
    }

    // ── Réservations en attente ─────────────────────────────────────────────

    private const string ReservationsJson = """
    {
      "items": [
        { "id": 31, "serviceId": 4, "serviceName": "Massage", "forfaitName": "Forfait duo", "date": "2026-12-14", "slot": "14:30",
          "guests": 2, "clientName": "Anne Roy", "clientEmail": "anne@example.com", "clientPhone": "514 555-0101", "notes": "Allergie aux noix",
          "status": "pending", "createdAt": "2026-12-11T09:15:00+00:00" },
        { "id": 32, "serviceId": 5, "serviceName": "Coupe", "forfaitName": null, "date": "2026-12-15", "slot": "09:00",
          "guests": 1, "clientName": "Marc", "clientEmail": null, "status": "pending", "createdAt": null }
      ],
      "total": 72
    }
    """;

    [Fact]
    public void Reservations_ReadsItemsAndTotal()
    {
        var list = ShopReservationList.Read(Parse(ReservationsJson));

        Assert.Equal(72, list.Total);
        Assert.Equal(new[] { 31, 32 }, list.Items.Select(item => item.Id));

        var first = list.Items[0];
        Assert.Equal("Massage", first.TitleText);
        Assert.True(first.HasForfait);
        Assert.Equal("Le 14 décembre 2026 à 14 h 30", first.WhenText);
        Assert.Equal("2 personnes", first.GuestsText);
        Assert.True(first.HasClientEmail);
        Assert.True(first.HasClientPhone);
        Assert.True(first.HasNotes);
        Assert.True(first.HasCreatedText);
    }

    [Fact]
    public void Reservations_AbsentOrNullFields_AreHidden()
    {
        var second = ShopReservationList.Read(Parse(ReservationsJson)).Items[1];

        Assert.False(second.HasForfait);
        Assert.False(second.HasClientEmail);
        Assert.False(second.HasClientPhone);
        Assert.False(second.HasNotes);
        Assert.False(second.HasCreatedText);
        Assert.Equal("1 personne", second.GuestsText);
        Assert.Equal("Le 15 décembre 2026 à 9 h 00", second.WhenText);
    }

    [Fact]
    public void Reservations_BareItem_IsTolerated()
    {
        var list = ShopReservationList.Read(Parse("""{ "items": [ { "id": 9 } ] }"""));

        var item = list.Items.Single();
        Assert.Equal("Réservation n° 9", item.TitleText);
        Assert.False(item.HasWhenText);
        Assert.False(item.HasGuests);
        Assert.Equal(1, list.Total);
    }

    [Theory]
    [InlineData("14:30", "14 h 30")]
    [InlineData("9:05", "9 h 05")]
    [InlineData("matin", "matin")]
    [InlineData(null, "")]
    public void Reservations_SlotText(string? slot, string expected)
    {
        Assert.Equal(expected, ShopReservation.SlotText(slot));
    }

    [Fact]
    public void ReservationChange_Messages()
    {
        Assert.Equal("Réservation acceptée. Le client va recevoir un courriel.",
            ShopReservationChange.Read(Parse("""{ "reservation": {}, "changed": true, "emailRequested": true }""")).Message(accepted: true));
        Assert.Equal("Réservation refusée.",
            ShopReservationChange.Read(Parse("""{ "changed": true, "emailRequested": false }""")).Message(accepted: false));
        Assert.Equal("Cette réservation était déjà acceptée.",
            ShopReservationChange.Read(Parse("""{ "changed": false, "emailRequested": false }""")).Message(accepted: true));
        Assert.Equal("Réservation acceptée.", ShopReservationChange.Read(null).Message(accepted: true));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "MODE_FORBIDDEN", ShopReservationErrors.ReadOnlyText, TileActionOutcome.ReadOnly)]
    [InlineData(HttpStatusCode.NotFound, "RESERVATION_NOT_FOUND", "Cette réservation n'existe plus.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.Conflict, "RESERVATION_CANCELLED", "Cette réservation a déjà été annulée.", TileActionOutcome.Reload)]
    public void ReservationErrors_AreTranslated(HttpStatusCode status, string code, string message, TileActionOutcome outcome)
    {
        var refusal = ShopReservationErrors.From(Api(status, $$"""{ "error": "{{code}}", "message": "Server text" }"""));

        Assert.Equal(message, refusal.Message);
        Assert.Equal(outcome, refusal.Outcome);
    }

    [Fact]
    public async Task ReservationService_Routes()
    {
        var http = new FakeHttpService { ResultToReturn = Parse(ReservationsJson) };
        var service = new ShopReservationService(http);

        await service.GetPendingAsync();
        await service.AcceptAsync(31);
        await service.RefuseAsync(32);

        Assert.Equal("site/reservations-boutique?status=pending&limit=50", http.RequestedUrls.Single());
        Assert.Equal(new[] { "site/reservations-boutique/31/confirmer", "site/reservations-boutique/32/annuler" }, http.PostedAuthData.Select(post => post.Url));
        Assert.All(http.PostedAuthData, post => Assert.Null(post.Data));
    }

    // ── Santé de la caisse ──────────────────────────────────────────────────

    private const string HealthJson = """
    {
      "status": "warning",
      "checkedAt": "2026-12-12 08:40",
      "usesTerminal": true,
      "reconcile": { "lastRunAt": "2026-12-12 08:00", "lastOutcome": "ok", "minutesAgo": 40, "stale": true, "staleAfterMinutes": 30 },
      "checks": [
        { "code": "OFFLINE_SALES", "level": "warning", "message": "3 ventes hors ligne à envoyer", "count": 3 },
        { "code": "PRINTER_MISSING", "level": "info", "message": null, "count": null }
      ],
      "extra": "ignoré"
    }
    """;

    [Fact]
    public void Health_ReadsEverything()
    {
        var health = PosHealth.Read(Parse(HealthJson));

        Assert.Equal("Attention", health.StatusText);
        Assert.Equal(Color.FromArgb("#B45309"), health.StatusColor);
        Assert.Equal("Vérifiée le 12 décembre 2026 à 8 h 40", health.CheckedText);
        Assert.True(health.UsesTerminal);
        Assert.Equal("il y a 40 min", health.Reconcile!.WhenText);
        Assert.Equal("En retard (attendu au moins toutes les 30 min)", health.Reconcile.StaleText);
        Assert.Equal("Résultat : réussi", health.Reconcile.OutcomeText);

        Assert.Equal(2, health.Checks.Count);
        Assert.Equal("3 ventes hors ligne à envoyer", health.Checks[0].Text);
        Assert.Equal("Nombre : 3", health.Checks[0].CountText);
        Assert.Equal("Attention", health.Checks[0].LevelText);
        // Sans message : le code.
        Assert.Equal("PRINTER_MISSING", health.Checks[1].Text);
        Assert.False(health.Checks[1].HasCount);
        Assert.Equal("Information", health.Checks[1].LevelText);
    }

    [Fact]
    public void Health_ReducedVersion_OnlyStatusAndChecks()
    {
        var health = PosHealth.Read(Parse("""{ "status": "ok", "checks": [] }"""));

        Assert.Equal("OK", health.StatusText);
        Assert.Equal(Color.FromArgb("#15803D"), health.StatusColor);
        Assert.False(health.HasCheckedText);
        Assert.Null(health.UsesTerminal);
        Assert.Null(health.Reconcile);
        Assert.Empty(health.Checks);
    }

    [Theory]
    [InlineData("ok", "OK")]
    [InlineData("info", "Information")]
    [InlineData("warning", "Attention")]
    [InlineData("critical", "Critique")]
    [InlineData(null, "Inconnu")]
    public void Health_LevelLabels(string? level, string expected)
    {
        Assert.Equal(expected, PosHealth.LevelLabel(level));
    }

    [Theory]
    [InlineData("""{ "minutesAgo": 0 }""", "à l'instant", "")]
    [InlineData("""{ "minutesAgo": 125, "stale": false }""", "il y a 2 h 05", "")]
    [InlineData("""{ "stale": true }""", "aucun pour l'instant", "En retard")]
    [InlineData("""{ "lastRunAt": "2026-12-12 07:00" }""", "le 12 décembre 2026 à 7 h 00", "")]
    public void Health_Reconcile_PartialFields(string json, string when, string stale)
    {
        var reconcile = PosReconcile.Read(Parse(json))!;

        Assert.Equal(when, reconcile.WhenText);
        Assert.Equal(stale, reconcile.StaleText);
        Assert.False(reconcile.HasOutcomeText);
    }

    [Fact]
    public async Task HealthService_Route()
    {
        var http = new FakeHttpService { ResultToReturn = Parse(HealthJson) };

        var health = await new PosHealthService(http).GetAsync();

        Assert.Equal("warning", health.Status);
        Assert.Equal("pos/health", http.RequestedUrls.Single());
    }
}
