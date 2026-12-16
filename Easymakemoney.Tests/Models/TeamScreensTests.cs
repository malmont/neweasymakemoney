using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Services;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Utilities;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;
using static Easymakemoney.Tests.Models.TileScreensTests;

namespace Easymakemoney.Tests.Models;

/// <summary>Écrans Équipe : lecture des réponses (sans conversion des dates), textes et traduction des refus.</summary>
public class TeamScreensTests
{
    private static JToken Root(string json) => TeamJson.Parse(json).Root!;

    // ── Lecture brute ──────────────────────────────────────────────────────

    [Fact]
    public void TeamJson_KeepsDatesAsTheServerWroteThem()
    {
        var root = (JObject)Root("""{ "date": "2026-12-07", "at": "2026-12-07T08:58:00-05:00", "time": "08:58" }""");

        Assert.Equal(JTokenType.String, root["date"]!.Type);
        Assert.Equal("2026-12-07T08:58:00-05:00", root.Value<string>("at"));
        Assert.Equal("8 décembre à 8 h 58", TeamTime.Instant("2026-12-08T08:58:00-05:00"));
        Assert.Null(TeamJson.Parse("null").Root);
    }

    [Theory]
    [InlineData(0, "0 min")]
    [InlineData(45, "45 min")]
    [InlineData(60, "1 h")]
    [InlineData(450, "7 h 30")]
    [InlineData(2405, "40 h 05")]
    public void Duration(int minutes, string expected) => Assert.Equal(expected, TeamTime.Duration(minutes));

    [Fact]
    public void Weeks_AndDays()
    {
        Assert.Equal(new DateTime(2026, 12, 7), TeamTime.Monday(new DateTime(2026, 12, 13)));
        Assert.Equal(new DateTime(2026, 12, 7), TeamTime.Monday(new DateTime(2026, 12, 7)));
        Assert.Equal("Semaine du 7 au 13 décembre 2026", TeamTime.WeekTitle(new DateTime(2026, 12, 7)));
        Assert.Equal("Semaine du 28 décembre 2026 au 3 janvier 2027", TeamTime.WeekTitle(new DateTime(2026, 12, 28)));
        Assert.Equal("mardi 1er décembre", TeamTime.DayLabel(new DateTime(2026, 12, 1)));
        Assert.Null(TeamTime.Day("hier"));
        Assert.True(TeamTime.IsTime("08:30"));
        Assert.False(TeamTime.IsTime("8h30"));
        Assert.False(TeamTime.IsTime("25:00"));
    }

    // ── Feuilles ──────────────────────────────────────────────────────────

    private const string TimesheetsJson = """
    {
      "from": "2026-12-07", "to": "2026-12-13",
      "members": [
        { "memberId": 3, "firstName": "Léa", "left": false,
          "days": [
            { "date": "2026-12-07", "planned": { "start": "09:00", "end": "17:00", "minutes": 450, "breakMinutes": 30 },
              "worked": { "firstIn": "09:12", "lastOut": "17:00", "minutes": 438, "breakMinutes": 30 },
              "lateMinutes": 12, "earlyLeaveMinutes": 0, "flags": ["late"] },
            { "date": "2026-12-08", "planned": null, "worked": null, "lateMinutes": 0, "earlyLeaveMinutes": 0, "flags": ["toFix", "breakNotClocked"] }
          ],
          "totals": { "plannedMinutes": 900, "workedMinutes": 438, "lateCount": 1, "lateMinutes": 12, "absentDays": 1, "toFixDays": 1 },
          "validations": [
            { "validationId": 1, "from": "2026-11-30", "to": "2026-12-06", "workedMinutes": 2100, "validatedAt": "2026-12-07T10:00:00-05:00", "state": "validated" },
            { "validationId": 2, "from": "2026-12-07", "to": "2026-12-13", "workedMinutes": 438, "validatedAt": "2026-12-14T09:05:00-05:00", "state": "validated" }
          ] },
        { "memberId": 4, "firstName": "Marc", "left": true, "days": [], "totals": {},
          "validations": [ { "validationId": 5, "from": "2026-12-07", "to": "2026-12-13", "validatedAt": "2026-12-14T09:05:00-05:00", "state": "lost", "lostReason": "correction" } ] },
        { "memberId": 6, "firstName": "Zoé", "left": false, "days": [], "totals": {},
          "validations": [ { "validationId": 6, "from": "2026-12-07", "to": "2026-12-13", "validatedAt": "2026-12-14T09:05:00-05:00", "state": "stale", "lostReason": "stale" } ] }
      ]
    }
    """;

    [Fact]
    public void Timesheets_Read()
    {
        var sheets = TeamTimesheets.Read(Root(TimesheetsJson));
        var lea = sheets.Members[0];

        Assert.Equal(new DateTime(2026, 12, 7), sheets.From);
        Assert.Equal("Léa", lea.NameText);
        Assert.Equal("Prévu 15 h · Pointé 7 h 18", lea.TotalsText);
        Assert.Equal("1 retard (12 min) · 1 jour d'absence · 1 jour à corriger", lea.DetailsText);
        Assert.Equal("Validée le 14 décembre à 9 h 05", lea.ValidationText(new DateTime(2026, 12, 7)));
        Assert.Equal("Semaine non validée", lea.ValidationText(new DateTime(2026, 12, 14)));

        var monday = lea.Days[0];
        Assert.Equal("lun. 7", monday.DayText);
        Assert.Equal("Prévu 09:00–17:00", monday.PlannedText);
        Assert.Equal("Pointé 09:12–17:00 · 7 h 18", monday.WorkedText);
        Assert.Equal("Retard", monday.FlagsText);

        var tuesday = lea.Days[1];
        Assert.Equal("Rien de prévu", tuesday.PlannedText);
        Assert.False(tuesday.HasWorked);
        Assert.Equal("À corriger · Pause non pointée", tuesday.FlagsText);
        Assert.True(tuesday.IsToFix);
    }

    [Fact]
    public void Timesheets_LeftMember_LostValidation_EmptyTotals()
    {
        var marc = TeamTimesheets.Read(Root(TimesheetsJson)).Members[1];

        Assert.Equal("Marc (a quitté l'équipe)", marc.NameText);
        Assert.Equal("Prévu 0 min · Pointé 0 min", marc.TotalsText);
        Assert.False(marc.HasDetails);
        Assert.Equal("Validation à refaire (pointages modifiés)", marc.ValidationText(new DateTime(2026, 12, 7)));
    }

    [Fact]
    public void Timesheets_StaleValidation_IsToRedoToo()
    {
        var sheets = TeamTimesheets.Read(Root(TimesheetsJson));
        var zoe = sheets.Members[2];

        Assert.Equal("stale", zoe.Validations.Single().State);
        Assert.True(zoe.Validations.Single().IsToRedo);
        Assert.Equal(TimesheetMember.ToRedoText, zoe.ValidationText(new DateTime(2026, 12, 7)));
        Assert.True(sheets.Members[0].Validations[1].IsValidated);
    }

    [Theory]
    [InlineData("late", "Retard")]
    [InlineData("earlyLeave", "Départ anticipé")]
    [InlineData("absent", "Absent")]
    [InlineData("unplanned", "Non prévu")]
    [InlineData("toFix", "À corriger")]
    [InlineData("breakNotClocked", "Pause non pointée")]
    public void Timesheets_FlagsInFrench(string flag, string label) => Assert.Equal(label, TimesheetDay.FlagLabel(flag));

    [Fact]
    public void Timesheets_ToFix_NamesAndDays()
    {
        var body = JObject.Parse("""{ "error": "TIMESHEET_TO_FIX", "members": [ { "firstName": "Léa", "days": ["2026-12-09", "2026-12-08"] }, { "firstName": "Marc", "days": 2 } ] }""");

        Assert.Equal("À corriger d'abord : Léa (mer. 9, mar. 8), Marc (2 jours).", TeamTimesheets.ToFixText(body));
        Assert.Equal(new DateTime(2026, 12, 8), TeamTimesheets.FirstDayToFix(body));
        Assert.Equal("Des pointages sont à corriger d'abord.", TeamTimesheets.ToFixText(null));
    }

    [Fact]
    public void Timesheets_ValidatedCount()
    {
        Assert.Equal(2, TeamTimesheets.ValidatedCount(Root("""{ "validated": [ { "memberId": 3, "workedMinutes": 438, "normalMinutes": 438, "overtimeMinutes": 0 }, { "memberId": 4 } ] }""")));
        Assert.Equal(0, TeamTimesheets.ValidatedCount(null));
    }

    // ── Pointages ─────────────────────────────────────────────────────────

    private const string ClockJson = """
    {
      "from": "2026-12-08", "to": "2026-12-08", "timezone": "America/Toronto",
      "members": [
        { "memberId": 3, "firstName": "Léa",
          "days": [ { "date": "2026-12-08",
            "events": [
              { "id": 70, "kind": "in", "at": "2026-12-08T09:12:00-05:00", "time": "09:12", "added": false, "corrected": true, "cancelled": false, "originalTime": "09:25" },
              { "id": 71, "kind": "break_start", "at": "2026-12-08T12:00:00-05:00", "time": "12:00", "added": true, "corrected": false, "cancelled": false },
              { "id": 72, "kind": "out", "at": "2026-12-08T12:01:00-05:00", "time": "12:01", "source": "terminal", "added": false, "corrected": false, "cancelled": true, "reason": "Doublon" }
            ], "consistent": false } ] },
        { "memberId": 4, "firstName": "Marc", "days": [ { "date": "2026-12-08", "consistent": true, "events": [] } ] }
      ]
    }
    """;

    [Fact]
    public void Clock_Read()
    {
        var sheets = TeamClock.Read(Root(ClockJson));

        Assert.Equal(2, sheets.Count);
        var lea = sheets[0];
        Assert.True(lea.IsToFix);
        Assert.Equal(new DateTime(2026, 12, 8), lea.Date);
        Assert.Equal(new[] { 70, 71, 72 }, lea.Events.Select(clock => clock.Id));
        Assert.Equal("Arrivée", lea.Events[0].KindText);
        Assert.Equal("09:12", lea.Events[0].TimeText);
        Assert.Equal("Corrigé (avant 09:25)", lea.Events[0].StateText);
        Assert.Equal("Ajouté après coup", lea.Events[1].StateText);
        Assert.False(lea.Events[2].CanEdit);
        Assert.Equal("Annulé", lea.Events[2].StateText);
        Assert.False(sheets[1].IsToFix);
        Assert.True(sheets[1].HasNoEvent);
    }

    [Fact]
    public void Clock_ReadsOnlyTheConfirmedShape()
    {
        // La liste s'appelle events, et consistent est porté par le jour : les autres formes ne sont plus lues.
        var otherName = TeamClock.Read(Root("""{ "members": [ { "memberId": 3, "firstName": "Léa", "days": [ { "date": "2026-12-08", "clocks": [ { "id": 9, "kind": "out" } ], "consistent": true } ] } ] }"""));
        var byDay = TeamClock.Read(Root("""{ "days": [ { "date": "2026-12-08", "members": [ { "memberId": 5, "firstName": "Zoé", "events": [] } ] } ] }"""));
        var noConsistent = TeamClock.Read(Root("""{ "members": [ { "memberId": 3, "firstName": "Léa", "days": [ { "date": "2026-12-08", "events": [] } ] } ] }"""));

        Assert.Empty(otherName.Single().Events);
        Assert.Empty(byDay);
        Assert.False(noConsistent.Single().IsToFix);
        Assert.Empty(TeamClock.Read(Root("{}")));
    }

    [Theory]
    [InlineData(null, "Indiquez le motif.")]
    [InlineData("ok", "3 caractères au moins.")]
    [InlineData("Oubli", "")]
    public void Clock_Reason(string? reason, string expected) => Assert.Equal(expected, TeamClockRules.ValidateReason(reason));

    [Fact]
    public void Clock_Reason_200AtMost_AndAt()
    {
        Assert.Equal(string.Empty, TeamClockRules.ValidateReason(new string('a', 200)));
        Assert.Equal("200 caractères au plus.", TeamClockRules.ValidateReason(new string('a', 201)));
        Assert.Equal("2026-12-08T09:05", TeamClockRules.At(new DateTime(2026, 12, 8), " 09:05 "));
        Assert.Equal(new[] { "Arrivée", "Départ", "Début de pause", "Fin de pause" }, TeamClockRules.KindLabels);
    }

    [Fact]
    public void Clock_FieldErrors_InFrench()
    {
        var error = Api(HttpStatusCode.UnprocessableEntity, """{ "error": "VALIDATION_FAILED", "fields": { "reason": "TOO_SHORT", "at": "NONEXISTENT_TIME" } }""");

        var fields = TeamErrors.FieldErrors(error);

        Assert.Equal("3 caractères au moins.", fields["reason"]);
        Assert.Equal("Cette heure n'existe pas ce jour-là (changement d'heure).", fields["at"]);
    }

    [Theory]
    [InlineData("reason", "REQUIRED", "Indiquez le motif.")]
    [InlineData("reason", "TOO_LONG", "200 caractères au plus.")]
    [InlineData("at", "INVALID_DATETIME", "Heure invalide : écrivez-la au format HH:MM.")]
    [InlineData("at", "IN_FUTURE", "L'heure ne peut pas être dans le futur.")]
    public void Clock_FieldMessages(string field, string code, string expected) => Assert.Equal(expected, TeamErrors.FieldMessage(field, code));

    // ── Planning ──────────────────────────────────────────────────────────

    private const string WeekJson = """
    {
      "weekStart": "2026-12-14", "weekEnd": "2026-12-20", "status": "published", "revision": 3,
      "publishedAt": "2026-12-10T16:30:00-05:00", "pendingChanges": 2,
      "shifts": [
        { "id": 2, "firstName": "Léa", "type": { "label": "Vente" }, "date": "2026-12-14", "start": "13:00", "end": "21:00", "endsNextDay": false, "breakMinutes": 30, "workedMinutes": 450 },
        { "id": 1, "firstName": "Marc", "type": { "label": "Réserve" }, "date": "2026-12-14", "start": "09:00", "end": "17:00", "breakMinutes": 0, "workedMinutes": 480 },
        { "id": 3, "firstName": "Zoé", "type": null, "date": "2026-12-19", "start": "22:00", "end": "02:00", "endsNextDay": true }
      ]
    }
    """;

    [Fact]
    public void Planning_Read_ByDay()
    {
        var week = PlanningWeek.Read(Root(WeekJson));
        var days = week.Days();

        Assert.Equal("Publié le 10 décembre à 16 h 30", week.StatusText);
        Assert.Equal("2 changements non publiés", week.PendingText);
        Assert.Equal(3, week.PublishRevision);
        Assert.Equal(7, days.Count);
        Assert.Equal("lundi 14 décembre", days[0].DayText);
        Assert.Equal(new[] { "Marc", "Léa" }, days[0].Shifts.Select(shift => shift.NameText));
        Assert.Equal("Vente · 7 h 30 · pause 30 min", days[0].Shifts[1].DetailsText);
        Assert.True(days[1].IsEmpty);
        Assert.Equal("22:00–02:00 (lendemain)", days[5].Shifts.Single().HoursText);
    }

    [Fact]
    public void Planning_Draft_NeverPublished_RevisionZero()
    {
        var week = PlanningWeek.Read(Root("""{ "weekStart": "2026-12-14", "weekEnd": "2026-12-20", "status": "draft", "revision": null, "publishedAt": null, "pendingChanges": 0, "shifts": [] }"""));

        Assert.Equal("Brouillon", week.StatusText);
        Assert.False(week.HasPending);
        Assert.Equal(0, week.PublishRevision);
        Assert.Equal("1 changement non publié", PlanningWeek.Read(Root("""{ "pendingChanges": true }""")).PendingText);
    }

    [Fact]
    public void Planning_PublishMessages()
    {
        Assert.Equal("Publié, mais les courriels n'ont pas été programmés.", PlanningWeek.PublishMessage(Root("""{ "weekStart": "2026-12-14", "mail": null }""")));
        Assert.Equal("Planning publié : 4 courriels programmés.", PlanningWeek.PublishMessage(Root("""{ "mail": { "queued": 4, "noEmail": [] } }""")));
        Assert.Equal("Planning publié : 1 courriel programmé.", PlanningWeek.PublishMessage(Root("""{ "mail": { "queued": 1, "noEmail": [] } }""")));
        Assert.Equal("Planning publié : aucun courriel programmé.", PlanningWeek.PublishMessage(Root("""{ "mail": { "queued": 0, "noEmail": [] } }""")));
        Assert.Equal("Planning publié : 2 courriels programmés. Sans adresse : Léa, Marc.",
            PlanningWeek.PublishMessage(Root("""{ "mail": { "queued": 2, "noEmail": [ { "firstName": "Léa" }, { "firstName": "Marc" } ] } }""")));
    }

    // ── Courriels ─────────────────────────────────────────────────────────

    [Fact]
    public void Mails_Read()
    {
        var week = PlanningMails.Read(Root("""
            { "weekStart": "2026-12-14", "revision": 3, "members": [
              { "memberId": 3, "firstName": "Léa", "left": false, "lastStatus": "failed", "lastAt": "2026-12-10T16:31:00-05:00", "upToDate": true, "receivedRevision": null },
              { "memberId": 4, "firstName": "Marc", "left": false, "lastStatus": "sent", "lastAt": "2026-12-10T16:31:00-05:00", "upToDate": false },
              { "memberId": 5, "firstName": "Zoé", "left": false, "lastStatus": "sent", "upToDate": true },
              { "memberId": 6, "firstName": "Paul", "left": true, "lastStatus": "failed", "upToDate": false },
              { "memberId": 7, "firstName": "Ana", "lastStatus": "no_email", "upToDate": true },
              { "memberId": 8, "firstName": "Eva", "lastStatus": "capped", "lastAt": null, "receivedRevision": 2 } ] }
            """));
        var mails = week.Members;

        Assert.Equal(new DateTime(2026, 12, 14), week.WeekStart);
        Assert.Equal(3, week.Revision);
        Assert.False(week.IsNeverPublished);
        Assert.Null(mails[0].ReceivedRevision);
        Assert.Equal(2, mails[5].ReceivedRevision);

        Assert.Equal("Échec de l'envoi", mails[0].StatusText);
        Assert.Equal("le 10 décembre à 16 h 31", mails[0].WhenText);
        Assert.True(mails[0].CanResend);
        Assert.True(mails[1].CanResend);
        Assert.Equal("Planning modifié depuis cet envoi", mails[1].UpToDateText);
        Assert.False(mails[2].CanResend);
        Assert.False(mails[3].CanResend);
        Assert.Equal("Sans adresse courriel", mails[4].StatusText);
        Assert.Equal("Limite du jour atteinte", mails[5].StatusText);
        Assert.False(mails[5].HasWhen);
    }

    [Fact]
    public void Mails_NeverPublishedWeek()
    {
        var week = PlanningMails.Read(Root("""{ "weekStart": "2026-12-21", "revision": 0, "members": [] }"""));

        Assert.True(week.IsNeverPublished);
        Assert.Empty(week.Members);
        Assert.Equal("Semaine pas encore publiée.", PlanningMails.NotPublishedText);
        Assert.True(PlanningMails.Read(null).IsNeverPublished);
    }

    // ── Erreurs ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "MODULE_INACTIVE", "Module Équipe non activé.")]
    [InlineData(HttpStatusCode.Forbidden, "MODE_FORBIDDEN", TeamErrors.ReadOnlyText)]
    [InlineData(HttpStatusCode.Conflict, "TIMESHEET_OVERLAP", "Une partie de cette semaine est déjà validée pour un employé : rien n'a été validé.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "NOT_A_MONDAY", "La semaine doit commencer un lundi.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "NOT_A_SUNDAY", "La semaine doit finir un dimanche.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "NOT_CLOSED", "Cette semaine n'est pas finie : vous pourrez la valider après dimanche.")]
    [InlineData(HttpStatusCode.NotFound, "CLOCK_EVENT_NOT_FOUND", "Ce pointage n'existe plus.")]
    [InlineData(HttpStatusCode.Conflict, "WEEK_CHANGED", "Quelqu'un d'autre a publié ce planning entre-temps : il vient d'être relu.")]
    [InlineData(HttpStatusCode.Conflict, "WEEK_UNCHANGED", "Rien à publier.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "TEAM_MEMBER_NO_EMAIL", "Cet employé n'a pas d'adresse courriel.")]
    [InlineData(HttpStatusCode.Conflict, "WEEK_NOT_PUBLISHED", "Ce planning n'est pas encore publié.")]
    [InlineData(HttpStatusCode.Conflict, "TEAM_MEMBER_LEFT", "Cet employé a quitté l'équipe.")]
    [InlineData((HttpStatusCode)429, "TEAM_MAIL_CAPPED", "Limite atteinte : 3 envois par employé et par jour.")]
    public void Errors_InFrench(HttpStatusCode status, string code, string expected)
    {
        Assert.Equal(expected, TeamErrors.Message(Api(status, $$"""{ "error": "{{code}}", "code": "{{code}}", "message": "Server text" }""")));
    }

    [Fact]
    public void Errors_Reload_OnChangedOrMissing()
    {
        Assert.True(TeamErrors.ShouldReload(Api(HttpStatusCode.Conflict, """{ "code": "WEEK_CHANGED" }""")));
        Assert.True(TeamErrors.ShouldReload(Api(HttpStatusCode.NotFound, """{ "code": "CLOCK_EVENT_NOT_FOUND" }""")));
        Assert.False(TeamErrors.ShouldReload(Api(HttpStatusCode.Conflict, """{ "code": "WEEK_UNCHANGED" }""")));
        Assert.False(TeamErrors.ShouldReload(Api((HttpStatusCode)429, """{ "code": "TEAM_MAIL_CAPPED" }""")));
    }

    // ── Service et navigation ─────────────────────────────────────────────

    [Fact]
    public async Task Service_Routes()
    {
        var http = new FakeHttpService { ResultToReturn = TeamJson.Parse("{}") };
        var service = new TeamScheduleService(http);
        var monday = new DateTime(2026, 12, 7);

        await service.GetTimesheetsAsync(monday);
        await service.ValidateWeekAsync(monday);
        await service.GetClockAsync(new DateTime(2026, 12, 8));
        await service.CorrectClockAsync(70, "2026-12-08T09:05", "Oubli");
        await service.CancelClockAsync(72, "Doublon");
        await service.AddMissingClockAsync(3, "break_end", "2026-12-08T12:30", "Oubli");
        await service.GetWeekAsync(null);
        await service.GetWeekAsync(new DateTime(2026, 12, 14));
        await service.PublishWeekAsync(new DateTime(2026, 12, 14), 0);
        await service.GetMailsAsync(monday);
        await service.ResendMailAsync(3, monday);

        Assert.Equal(new[]
        {
            "site/equipe/feuilles?du=2026-12-07&au=2026-12-13&locale=fr",
            "site/equipe/pointages?du=2026-12-08&au=2026-12-08",
            "site/equipe/semaines/courante",
            "site/equipe/semaines/2026-12-14",
            "site/equipe/semaines/2026-12-07/courriels",
        }, http.RequestedUrls);
        var posts = http.PostedAuthData.Select(post => (post.Url, JsonConvert.SerializeObject(post.Data))).ToList();
        Assert.Equal(new[]
        {
            ("site/equipe/feuilles/valider", """{"du":"2026-12-07","au":"2026-12-13"}"""),
            ("site/equipe/pointages/70/correction", """{"at":"2026-12-08T09:05","reason":"Oubli"}"""),
            ("site/equipe/pointages/72/correction", """{"cancel":true,"reason":"Doublon"}"""),
            ("site/equipe/pointages/oubli", """{"memberId":3,"kind":"break_end","at":"2026-12-08T12:30","reason":"Oubli"}"""),
            ("site/equipe/semaines/2026-12-14/publier", """{"revision":0}"""),
            ("site/equipe/membres/3/courriel", """{"week":"2026-12-07"}"""),
        }, posts);
    }

    [Theory]
    [InlineData("2026-12-07", "TeamTimesheetsPage?Week=2026-12-07")]
    [InlineData(null, "TeamTimesheetsPage")]
    [InlineData("demain", "TeamTimesheetsPage")]
    public void Navigator_WeekParameter(string? week, string expected) =>
        Assert.Equal(expected, ScreenNavigator.WithParameter("TeamTimesheetsPage", "Week", week));
}
