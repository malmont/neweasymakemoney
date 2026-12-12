using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Services;
using Easymakemoney.Tests.Fakes;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;
using static Easymakemoney.Tests.Models.TileScreensTests;

namespace Easymakemoney.Tests.Models;

/// <summary>Lecture des réponses et traduction des refus : « Invitations du groupe » et « Messages des abonnés ».</summary>
public class GroupInvitationsAndSubscriberMessagesTests
{
    private static JObject Parse(string json) => JsonConvert.DeserializeObject<JObject>(json)!;

    // ── Invitations du groupe ───────────────────────────────────────────────

    private const string Consent = "Article 1 — Le siège peut voir vos ventes.\n\nArticle 2 — Vous pouvez quitter le groupe à tout moment.  ";

    private static readonly string InvitationsJson = $$"""
    {
      "invitations": [
        { "id": 4, "group": "Groupe Nord", "head": "Claire Dubé", "expiresAt": "2026-12-20T18:00:00+00:00",
          "consent": {{JsonConvert.ToString(Consent)}}, "consentVersion": "2026-11-v3",
          "sameCompanyConsent": "Nous sommes la même entreprise.", "sameCompanyConsentVersion": 2 },
        { "id": 5, "group": { "id": 9, "name": "Groupe Sud" }, "head": { "firstName": "Marc", "lastName": "Roy" },
          "consent": "Texte", "consentVersion": 7, "sameCompanyConsent": null },
        { "id": 0, "group": "Sans id" }
      ]
    }
    """;

    [Fact]
    public void Invitations_ReadEverything_AndKeepTheConsentWhole()
    {
        var invitations = GroupInvitation.ReadList(Parse(InvitationsJson));

        Assert.Equal(new[] { 4, 5 }, invitations.Select(invitation => invitation.Id));
        var first = invitations[0];
        Assert.Equal("Groupe Nord", first.GroupText);
        Assert.Equal("Directeur : Claire Dubé", first.HeadText);
        Assert.True(first.HasExpires);
        Assert.Equal(Consent, first.Consent);
        Assert.True(first.HasSameCompanyConsent);
    }

    [Fact]
    public void Invitations_GroupAndHeadAsObjects_AreNamed()
    {
        var second = GroupInvitation.ReadList(Parse(InvitationsJson))[1];

        Assert.Equal("Groupe Sud", second.GroupText);
        Assert.Equal("Directeur : Marc Roy", second.HeadText);
        Assert.False(second.HasExpires);
        Assert.False(second.HasSameCompanyConsent);
    }

    [Fact]
    public void Invitations_MissingFields_AreTolerated()
    {
        var invitation = GroupInvitation.ReadList(Parse("""{ "invitations": [ { "id": 8 } ] }""")).Single();

        Assert.Equal("Groupe de boutiques", invitation.GroupText);
        Assert.False(invitation.HasHead);
        Assert.False(invitation.HasConsent);
        Assert.Empty(GroupInvitation.ReadList(Parse("{}")));
        Assert.Empty(GroupInvitation.ReadList(null));
    }

    [Fact]
    public void Invitations_AcceptBody_SendsTheVersionsBackAsServed()
    {
        var invitations = GroupInvitation.ReadList(Parse(InvitationsJson));

        Assert.Equal("""{"consent":"2026-11-v3"}""", invitations[0].AcceptBody(sameCompany: false).ToString(Formatting.None));
        Assert.Equal("""{"consent":"2026-11-v3","sameCompany":true,"sameCompanyConsent":2}""", invitations[0].AcceptBody(sameCompany: true).ToString(Formatting.None));
        // Sans texte « même entreprise », la case ne peut rien envoyer.
        Assert.Equal("""{"consent":7}""", invitations[1].AcceptBody(sameCompany: true).ToString(Formatting.None));
    }

    [Fact]
    public void SameCompany_WithRequest()
    {
        var state = GroupSameCompany.Read(Parse("""
            { "sameCompany": false, "since": null,
              "request": { "id": 12, "group": "Groupe Nord", "head": "Claire", "expiresAt": "2026-12-30T00:00:00+00:00",
                           "consent": "Ligne 1\nLigne 2", "consentVersion": "sc-1" } }
            """));

        Assert.False(state.SameCompany);
        Assert.Equal(12, state.Request!.Id);
        Assert.Equal("Ligne 1\nLigne 2", state.Request.Consent);
        Assert.Equal("""{"consent":"sc-1"}""", state.Request.ConfirmBody().ToString(Formatting.None));
    }

    [Fact]
    public void SameCompany_Linked_WithoutRequest()
    {
        var state = GroupSameCompany.Read(Parse("""{ "sameCompany": true, "since": "2026-10-05T09:00:00+00:00", "request": null }"""));

        Assert.True(state.SameCompany);
        Assert.Null(state.Request);
        Assert.StartsWith("Lié depuis le ", state.SinceText);
        Assert.Contains("octobre 2026", state.SinceText);
        Assert.Equal("Lié", GroupSameCompany.Read(Parse("""{ "sameCompany": true }""")).SinceText);
        Assert.False(GroupSameCompany.Read(null).SameCompany);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "GROUP_INVITATION_NOT_FOUND", "Cette invitation n'existe plus.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.NotFound, "SAME_COMPANY_REQUEST_NOT_FOUND", "Cette demande n'existe plus.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.Conflict, "GROUP_ALREADY_MEMBER", "Votre boutique fait déjà partie d'un groupe.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.Conflict, "GROUP_SHOP_LIMIT", "Ce groupe a atteint son nombre maximal de boutiques.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.Conflict, "SAME_COMPANY_NOT_SET", "Votre boutique n'est pas liée au siège : il n'y a rien à retirer.", TileActionOutcome.Reload)]
    [InlineData(HttpStatusCode.UnprocessableEntity, "GROUP_CONSENT_REQUIRED", "Cochez « J'ai lu et j'accepte » pour continuer.", TileActionOutcome.Validation)]
    [InlineData(HttpStatusCode.Forbidden, "GROUP_FORBIDDEN", "Réservé au gérant de la boutique.", TileActionOutcome.ReadOnly)]
    [InlineData(HttpStatusCode.Forbidden, "MODE_FORBIDDEN", "Réservé au gérant de la boutique.", TileActionOutcome.ReadOnly)]
    public void GroupErrors_AreTranslated(HttpStatusCode status, string code, string message, TileActionOutcome outcome)
    {
        var refusal = GroupInvitationErrors.From(Api(status, $$"""{ "error": "{{code}}", "message": "Server text" }"""));

        Assert.Equal(message, refusal.Message);
        Assert.Equal(outcome, refusal.Outcome);
    }

    [Fact]
    public async Task GroupService_Routes()
    {
        var http = new FakeHttpService { ResultToReturn = Parse(InvitationsJson) };
        var service = new GroupInvitationService(http);

        var invitations = await service.GetInvitationsAsync();
        await service.AcceptAsync(invitations[0], sameCompany: true);
        await service.RefuseAsync(5);
        await service.GetSameCompanyAsync();
        await service.ConfirmSameCompanyAsync(new SameCompanyRequest { Id = 12, ConsentVersion = "sc-1" });
        await service.RefuseSameCompanyAsync(12);
        await service.RemoveSameCompanyAsync();

        Assert.Equal(new[] { "site/group-invitations?locale=fr", "site/group-same-company?locale=fr" }, http.RequestedUrls);
        Assert.Equal(new[]
        {
            "site/group-invitations/4/accept?locale=fr",
            "site/group-invitations/5/refuse",
            "site/group-same-company/12/confirm",
            "site/group-same-company/12/refuse",
        }, http.PostedAuthData.Select(post => post.Url));
        Assert.Equal("""{"consent":"2026-11-v3","sameCompany":true,"sameCompanyConsent":2}""", JsonConvert.SerializeObject(http.PostedAuthData[0].Data));
        Assert.Null(http.PostedAuthData[1].Data);
        Assert.Equal("""{"consent":"sc-1"}""", JsonConvert.SerializeObject(http.PostedAuthData[2].Data));
        Assert.Equal(new[] { "site/group-same-company" }, http.DeletedUrls);
    }

    // ── Messages des abonnés ────────────────────────────────────────────────

    [Fact]
    public void Threads_ReadList()
    {
        var threads = SubscriberThread.ReadList(Parse("""
            { "threads": [
              { "subscriptionId": 21, "plan": "Yoga illimité", "unread": 2, "lastAt": "2026-12-11T15:00:00+00:00", "customer": "Anne Roy" },
              { "subscriptionId": 22, "plan": { "name": "Panier bio" }, "unread": 0, "lastAt": null, "customer": null },
              { "subscriptionId": 0 } ] }
            """));

        Assert.Equal(new[] { 21, 22 }, threads.Select(thread => thread.SubscriptionId));
        Assert.Equal("Anne Roy", threads[0].CustomerText);
        Assert.Equal("2 non lus", threads[0].UnreadText);
        Assert.True(threads[0].HasLast);
        Assert.Equal("Abonnement n° 22", threads[1].CustomerText);
        Assert.Equal("Panier bio", threads[1].Plan);
        Assert.False(threads[1].HasUnread);
        Assert.False(threads[1].HasLast);
    }

    [Fact]
    public void Messages_ReadList_AtomDates_AndAuthors()
    {
        var messages = SubscriberMessage.ReadList(Parse("""
            { "messages": [
              { "id": 103, "author": "shop", "authorName": "Boutique Lumière", "body": "Bonjour !\nÀ demain.", "occurrenceId": null,
                "createdAt": "2026-12-11T15:00:00+00:00", "read": true },
              { "id": 101, "author": "customer", "authorName": null, "body": "Je serai en retard.", "occurrenceId": 55,
                "createdAt": "2026-12-11T14:00:00+00:00", "read": false } ] }
            """));

        var ordered = SubscriberMessage.Chronological(messages).ToList();
        Assert.Equal(new[] { 101, 103 }, ordered.Select(message => message.Id));
        Assert.True(ordered[0].IsFromSubscriber);
        Assert.Equal("Abonné", ordered[0].AuthorText);
        Assert.Equal(55, ordered[0].OccurrenceId);
        Assert.True(ordered[1].IsFromShop);
        Assert.Equal("Boutique Lumière", ordered[1].AuthorText);
        Assert.Equal("Bonjour !\nÀ demain.", ordered[1].Body);
        Assert.Equal(new DateTimeOffset(2026, 12, 11, 15, 0, 0, TimeSpan.Zero).LocalDateTime, ordered[1].CreatedAt);
    }

    [Fact]
    public void Messages_MissingFields_AreTolerated()
    {
        var message = SubscriberMessage.ReadList(Parse("""{ "messages": [ { "id": 1 } ] }""")).Single();

        Assert.Equal(string.Empty, message.Body);
        Assert.Equal(string.Empty, message.DateText);
        Assert.Equal("Boutique", message.AuthorText);
        Assert.Empty(SubscriberMessage.ReadList(Parse("{}")));
    }

    [Fact]
    public void Reply_Result()
    {
        var emailed = SubscriberReplyResult.Read(Parse("""{ "message": { "id": 104, "author": "shop", "body": "Merci" }, "emailed": true }"""));
        var quiet = SubscriberReplyResult.Read(Parse("""{ "message": { "id": 105, "body": "Encore" }, "emailed": false }"""));

        Assert.Equal(104, emailed.Message!.Id);
        Assert.Equal("L'abonné est prévenu par courriel.", emailed.Notice);
        Assert.Equal("Courriel déjà envoyé dans l'heure.", quiet.Notice);
        Assert.Null(SubscriberReplyResult.Read(null).Message);
    }

    [Theory]
    [InlineData(null, "Écrivez votre réponse.")]
    [InlineData("   ", "Écrivez votre réponse.")]
    [InlineData("Bonjour", "")]
    public void Reply_Validation(string? body, string expected)
    {
        Assert.Equal(expected, SubscriberMessageErrors.ValidateBody(body));
    }

    [Fact]
    public void Reply_Validation_2000CharactersAtMost()
    {
        Assert.Equal(string.Empty, SubscriberMessageErrors.ValidateBody(new string('a', 2000)));
        Assert.Equal("2000 caractères au plus (2001 saisis).", SubscriberMessageErrors.ValidateBody(new string('a', 2001)));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "SUBSCRIPTION_NOT_FOUND", "Cet abonnement n'existe plus.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "BODY_REQUIRED", "Écrivez votre réponse.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "BODY_TOO_LONG", "Votre réponse dépasse 2000 caractères.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "BEFORE_INVALID", "Les messages plus anciens n'ont pas pu être chargés. Actualisez le fil.")]
    [InlineData(HttpStatusCode.Forbidden, "MODE_FORBIDDEN", "Réservé au gérant de la boutique.")]
    [InlineData(HttpStatusCode.Forbidden, "FORBIDDEN", "Réservé au gérant de la boutique.")]
    public void MessageErrors_AreTranslated(HttpStatusCode status, string code, string message)
    {
        Assert.Equal(message, SubscriberMessageErrors.Message(Api(status, $$"""{ "error": "{{code}}", "message": "Server text" }""")));
    }

    [Fact]
    public async Task MessageService_Routes()
    {
        var http = new FakeHttpService { ResultToReturn = Parse("""{ "threads": [], "messages": [] }""") };
        var service = new SubscriberMessageService(http);

        await service.GetThreadsAsync();
        await service.GetMessagesAsync(21);
        await service.GetMessagesAsync(21, beforeId: 101);
        await service.ReplyAsync(21, "Merci");

        Assert.Equal(new[] { "site/abonnements/fils?locale=fr", "site/abonnements/21/fil", "site/abonnements/21/fil?before=101" }, http.RequestedUrls);
        Assert.Equal("site/abonnements/21/fil", http.PostedAuthData.Single().Url);
        Assert.Equal("""{"body":"Merci"}""", JsonConvert.SerializeObject(http.PostedAuthData.Single().Data));
    }
}
