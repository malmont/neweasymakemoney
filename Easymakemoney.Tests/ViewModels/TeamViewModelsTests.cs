using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Services;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.ViewModels.Lists;
using Xunit;
using static Easymakemoney.Tests.Models.TileScreensTests;

namespace Easymakemoney.Tests.ViewModels;

/// <summary>Écrans Équipe : feuilles, pointages, planning, courriels du planning.</summary>
public class TeamViewModelsTests
{
    private static readonly DateTime Wednesday = new(2026, 12, 16);

    private sealed class FakeTeam : ITeamScheduleService
    {
        public TeamTimesheets Sheets { get; set; } = new()
        {
            Members = new() { new TimesheetMember { MemberId = 3, FirstName = "Léa" } },
        };
        public List<ClockSheetDay> Clock { get; set; } = new()
        {
            new ClockSheetDay { MemberId = 3, FirstName = "Léa", Date = new DateTime(2026, 12, 8), Consistent = true, Events = new() { new ClockEvent { Id = 70, Kind = "in", Time = "09:12" } } },
            new ClockSheetDay { MemberId = 4, FirstName = "Marc", Date = new DateTime(2026, 12, 8), Consistent = false },
        };
        public PlanningWeek Week { get; set; } = new() { WeekStart = new DateTime(2026, 12, 14), Status = "draft", Revision = null };
        public PlanningMails Mails { get; set; } = new()
        {
            WeekStart = new DateTime(2026, 12, 14),
            Revision = 2,
            Members = new()
            {
                new PlanningMail { MemberId = 3, FirstName = "Léa", LastStatus = "failed" },
                new PlanningMail { MemberId = 4, FirstName = "Marc", LastStatus = "sent" },
            },
        };
        public Exception? LoadError { get; set; }
        public Exception? ActionError { get; set; }
        public int Loads { get; private set; }
        public List<string> Calls { get; } = new();
        public List<DateTime?> WeeksRead { get; } = new();
        public List<DateTime> DaysRead { get; } = new();

        private Task<T> Load<T>(T value)
        {
            Loads++;
            return LoadError != null ? Task.FromException<T>(LoadError) : Task.FromResult(value);
        }

        private Task<T> Act<T>(string call, T value)
        {
            Calls.Add(call);
            return ActionError != null ? Task.FromException<T>(ActionError) : Task.FromResult(value);
        }

        public Task<TeamTimesheets> GetTimesheetsAsync(DateTime monday)
        {
            WeeksRead.Add(monday);
            return Load(Sheets);
        }

        public Task<int> ValidateWeekAsync(DateTime monday) => Act($"valider {TeamTime.Iso(monday)}", 2);

        public Task<List<ClockSheetDay>> GetClockAsync(DateTime day)
        {
            DaysRead.Add(day);
            return Load(Clock);
        }

        public Task CorrectClockAsync(int clockId, string at, string reason) => Act($"corriger {clockId} {at} {reason}", 0);
        public Task CancelClockAsync(int clockId, string reason) => Act($"annuler {clockId} {reason}", 0);
        public Task AddMissingClockAsync(int memberId, string kind, string at, string reason) => Act($"oubli {memberId} {kind} {at} {reason}", 0);

        public Task<PlanningWeek> GetWeekAsync(DateTime? monday)
        {
            WeeksRead.Add(monday);
            return Load(Week);
        }

        public Task<string> PublishWeekAsync(DateTime weekStart, int revision) =>
            Act($"publier {TeamTime.Iso(weekStart)} {revision}", "Planning publié : 3 courriels programmés.");

        public Task<PlanningMails> GetMailsAsync(DateTime monday)
        {
            WeeksRead.Add(monday);
            return Load(Mails);
        }

        public Task ResendMailAsync(int memberId, DateTime weekStart) => Act($"renvoyer {memberId} {TeamTime.Iso(weekStart)}", 0);
    }

    private static T Create<T>(FakeTeam service, FakeDialogService dialogs, List<string>? routes = null) where T : TeamScreenViewModel
    {
        var vm = (T)Activator.CreateInstance(typeof(T), service, dialogs)!;
        vm.Today = () => Wednesday;
        if (routes != null)
            vm.NavigateAsync = route => { routes.Add(route); return Task.CompletedTask; };
        return vm;
    }

    // ── Règles communes ───────────────────────────────────────────────────

    [Fact]
    public async Task ModuleInactive_SaysSo()
    {
        var dialogs = new FakeDialogService();
        var vm = Create<TeamTimesheetsViewModel>(new FakeTeam { LoadError = Api(HttpStatusCode.Forbidden, """{ "error": "Forbidden", "code": "MODULE_INACTIVE" }""") }, dialogs);

        await vm.LoadAsync();

        Assert.Equal("Module Équipe non activé.", vm.Notice);
        Assert.Empty(dialogs.ShownErrors);
    }

    [Fact]
    public async Task ModeForbidden_OnAnAction_IsReadOnly()
    {
        var service = new FakeTeam { ActionError = Api(HttpStatusCode.Forbidden, """{ "code": "MODE_FORBIDDEN" }""") };
        var vm = Create<TeamMailsViewModel>(service, new FakeDialogService());
        await vm.LoadAsync();

        await vm.ResendCommand.ExecuteAsync(vm.Members[0]);
        await vm.ResendCommand.ExecuteAsync(vm.Members[0]);

        Assert.True(vm.IsReadOnly);
        Assert.False(vm.CanWrite);
        Assert.Single(service.Calls);
    }

    // ── Feuilles ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Timesheets_CurrentWeek_NotFinished_CannotValidate()
    {
        var service = new FakeTeam();
        var vm = Create<TeamTimesheetsViewModel>(service, new FakeDialogService());
        vm.SetWeek(null);

        await vm.LoadAsync();
        await vm.ValidateWeekCommand.ExecuteAsync(null);

        Assert.Equal(new DateTime(2026, 12, 14), vm.Monday);
        Assert.Equal("Semaine du 14 au 20 décembre 2026", vm.WeekTitle);
        Assert.False(vm.IsWeekFinished);
        Assert.False(vm.CanValidate);
        Assert.Empty(service.Calls);
    }

    [Fact]
    public async Task Timesheets_PreviousWeek_Validates_AfterConfirmation()
    {
        var service = new FakeTeam();
        var dialogs = new FakeDialogService();
        var vm = Create<TeamTimesheetsViewModel>(service, dialogs);
        vm.SetWeek("2026-12-16");
        await vm.LoadAsync();
        await vm.PreviousWeekCommand.ExecuteAsync(null);

        await vm.ValidateWeekCommand.ExecuteAsync(null);

        Assert.Equal(new DateTime(2026, 12, 7), vm.Monday);
        Assert.True(vm.CanValidate);
        Assert.Equal(new[] { "valider 2026-12-07" }, service.Calls);
        Assert.Equal("Valider la semaine", dialogs.ConfirmCalls.Single().Title);
        Assert.Equal(new[] { "Semaine validée pour 2 employés." }, dialogs.ShownInfos);
        Assert.Equal(3, service.Loads);
    }

    [Fact]
    public async Task Timesheets_ToFix_OffersTheClockScreen()
    {
        var service = new FakeTeam
        {
            ActionError = Api(HttpStatusCode.Conflict, """{ "error": "TIMESHEET_TO_FIX", "members": [ { "firstName": "Léa", "days": ["2026-12-09"] } ] }"""),
        };
        var dialogs = new FakeDialogService();
        var routes = new List<string>();
        var vm = Create<TeamTimesheetsViewModel>(service, dialogs, routes);
        vm.SetWeek("2026-12-07");
        await vm.LoadAsync();

        await vm.ValidateWeekCommand.ExecuteAsync(null);

        Assert.Equal("À corriger d'abord : Léa (mer. 9).", dialogs.ConfirmCalls[1].Message);
        Assert.Equal("Voir les pointages", dialogs.ConfirmCalls[1].Accept);
        Assert.Equal(new[] { "TeamClockPage?Date=2026-12-09" }, routes);
    }

    [Fact]
    public async Task Timesheets_OpenSubScreens()
    {
        var routes = new List<string>();
        var vm = Create<TeamTimesheetsViewModel>(new FakeTeam(), new FakeDialogService(), routes);
        vm.SetWeek("2026-12-14");

        await vm.OpenClockCommand.ExecuteAsync(null);
        await vm.OpenPlanningCommand.ExecuteAsync(null);
        await vm.OpenMailsCommand.ExecuteAsync(null);
        await vm.OpenDayCommand.ExecuteAsync(new TimesheetDay { Date = new DateTime(2026, 12, 15) });

        Assert.Equal(new[]
        {
            "TeamClockPage?Date=2026-12-16",
            "TeamPlanningPage?Week=2026-12-14",
            "TeamMailsPage?Week=2026-12-14",
            "TeamClockPage?Date=2026-12-15",
        }, routes);
    }

    // ── Pointages ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Clock_ToFixFirst_AndDayNavigation()
    {
        var service = new FakeTeam();
        var vm = Create<TeamClockViewModel>(service, new FakeDialogService());
        vm.SetDate("2026-12-08");

        await vm.LoadAsync();
        await vm.NextDayCommand.ExecuteAsync(null);

        Assert.Equal("Marc", vm.Sheets[0].FirstName);
        Assert.Equal("1 journée à corriger", vm.ToFixText);
        Assert.Equal(new[] { new DateTime(2026, 12, 8), new DateTime(2026, 12, 9) }, service.DaysRead);
        Assert.Equal("Mercredi 9 décembre 2026", vm.DayTitle);
    }

    [Fact]
    public async Task Clock_Correct_ChecksTheReasonAndTime_ThenSends()
    {
        var service = new FakeTeam();
        var dialogs = new FakeDialogService();
        var vm = Create<TeamClockViewModel>(service, dialogs);
        vm.SetDate("2026-12-08");
        await vm.LoadAsync();

        vm.OpenCorrectCommand.Execute(vm.Sheets[1].Events[0]);
        Assert.Equal("09:12", vm.TimeText);
        vm.TimeText = "9h05";
        vm.Reason = "ok";
        await vm.SubmitCommand.ExecuteAsync(null);
        Assert.Empty(service.Calls);
        Assert.True(vm.HasTimeError);
        Assert.Equal("3 caractères au moins.", vm.ReasonError);

        vm.TimeText = "09:05";
        vm.Reason = "Badge oublié";
        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "corriger 70 2026-12-08T09:05 Badge oublié" }, service.Calls);
        Assert.False(vm.IsFormOpen);
        Assert.Equal(new[] { "Pointage corrigé." }, dialogs.ShownInfos);
        Assert.Equal(TeamClockRules.ValidationLossWarning, vm.ValidationLossWarning);
    }

    [Fact]
    public async Task Clock_Cancel_And_Missing()
    {
        var service = new FakeTeam();
        var vm = Create<TeamClockViewModel>(service, new FakeDialogService());
        vm.SetDate("2026-12-08");
        await vm.LoadAsync();

        vm.OpenCancelCommand.Execute(vm.Sheets[1].Events[0]);
        Assert.False(vm.ShowTime);
        vm.Reason = "Doublon";
        await vm.SubmitCommand.ExecuteAsync(null);

        vm.OpenMissingCommand.Execute(vm.Sheets[0]);
        Assert.True(vm.ShowKind);
        vm.KindIndex = 3;
        vm.TimeText = "12:30";
        vm.Reason = "Pause non pointée";
        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "annuler 70 Doublon", "oubli 4 break_end 2026-12-08T12:30 Pause non pointée" }, service.Calls);
    }

    [Fact]
    public async Task Clock_ServerFields_GoUnderTheFields()
    {
        var service = new FakeTeam { ActionError = Api(HttpStatusCode.UnprocessableEntity, """{ "error": "VALIDATION_FAILED", "fields": { "at": "IN_FUTURE" } }""") };
        var vm = Create<TeamClockViewModel>(service, new FakeDialogService());
        vm.SetDate("2026-12-08");
        await vm.LoadAsync();

        vm.OpenMissingCommand.Execute(vm.Sheets[0]);
        vm.TimeText = "23:00";
        vm.Reason = "Oubli du soir";
        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.True(vm.IsFormOpen);
        Assert.Equal("L'heure ne peut pas être dans le futur.", vm.TimeError);
    }

    [Fact]
    public async Task Clock_EventGone_ClosesAndReloads()
    {
        var service = new FakeTeam { ActionError = Api(HttpStatusCode.NotFound, """{ "code": "CLOCK_EVENT_NOT_FOUND" }""") };
        var dialogs = new FakeDialogService();
        var vm = Create<TeamClockViewModel>(service, dialogs);
        vm.SetDate("2026-12-08");
        await vm.LoadAsync();

        vm.OpenCancelCommand.Execute(vm.Sheets[1].Events[0]);
        vm.Reason = "Doublon";
        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.False(vm.IsFormOpen);
        Assert.Equal(new[] { "Ce pointage n'existe plus." }, dialogs.ShownInfos);
        Assert.Equal(2, service.Loads);
    }

    // ── Planning ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Planning_Current_PublishesTheRealWeek_WithRevisionZero()
    {
        var service = new FakeTeam();
        var dialogs = new FakeDialogService();
        var vm = Create<TeamPlanningViewModel>(service, dialogs);
        vm.SetWeek(null);
        await vm.LoadAsync();

        await vm.PublishCommand.ExecuteAsync(null);

        Assert.Null(service.WeeksRead[0]);
        Assert.Equal(new[] { "publier 2026-12-14 0" }, service.Calls);
        Assert.Equal("Brouillon", vm.StatusText);
        Assert.Equal(7, vm.Days.Count);
        Assert.Equal(new[] { "Planning publié : 3 courriels programmés." }, dialogs.ShownInfos);
        Assert.Equal(new DateTime(2026, 12, 14), service.WeeksRead[1]);
    }

    [Fact]
    public async Task Planning_WeekChanged_Reloads()
    {
        var service = new FakeTeam { ActionError = Api(HttpStatusCode.Conflict, """{ "code": "WEEK_CHANGED" }""") };
        var dialogs = new FakeDialogService();
        var vm = Create<TeamPlanningViewModel>(service, dialogs);
        await vm.LoadAsync();

        await vm.PublishCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "Quelqu'un d'autre a publié ce planning entre-temps : il vient d'être relu." }, dialogs.ShownInfos);
        Assert.Equal(2, service.Loads);
    }

    [Fact]
    public async Task Planning_Unchanged_NothingToPublish()
    {
        var service = new FakeTeam { ActionError = Api(HttpStatusCode.Conflict, """{ "code": "WEEK_UNCHANGED" }""") };
        var dialogs = new FakeDialogService();
        var vm = Create<TeamPlanningViewModel>(service, dialogs);
        await vm.LoadAsync();

        await vm.PublishCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "Rien à publier." }, dialogs.ShownInfos);
        Assert.Equal(1, service.Loads);
    }

    [Fact]
    public async Task Planning_NextWeek_FromTheWeekRead()
    {
        var service = new FakeTeam();
        var vm = Create<TeamPlanningViewModel>(service, new FakeDialogService());
        await vm.LoadAsync();

        await vm.NextWeekCommand.ExecuteAsync(null);

        Assert.Equal(new DateTime(2026, 12, 21), service.WeeksRead[1]);
    }

    // ── Courriels ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Mails_Resend_OnlyWhereAllowed()
    {
        var service = new FakeTeam();
        var dialogs = new FakeDialogService();
        var vm = Create<TeamMailsViewModel>(service, dialogs);
        vm.SetWeek("2026-12-14");
        await vm.LoadAsync();

        await vm.ResendCommand.ExecuteAsync(vm.Members[1]);
        await vm.ResendCommand.ExecuteAsync(vm.Members[0]);

        Assert.Equal(new[] { "renvoyer 3 2026-12-14" }, service.Calls);
        Assert.Equal(new[] { TeamMailsViewModel.ResentText }, dialogs.ShownInfos);
    }

    [Fact]
    public async Task Mails_Capped_SaysTheLimit()
    {
        var service = new FakeTeam { ActionError = Api((HttpStatusCode)429, """{ "code": "TEAM_MAIL_CAPPED" }""") };
        var dialogs = new FakeDialogService();
        var vm = Create<TeamMailsViewModel>(service, dialogs);
        await vm.LoadAsync();

        await vm.ResendCommand.ExecuteAsync(vm.Members[0]);

        Assert.Equal(new[] { "Limite atteinte : 3 envois par employé et par jour." }, dialogs.ShownInfos);
        Assert.Equal(new DateTime(2026, 12, 14), service.WeeksRead[0]);
    }

    [Fact]
    public async Task Mails_NeverPublished_SaysSo()
    {
        var service = new FakeTeam { Mails = new PlanningMails { WeekStart = new DateTime(2026, 12, 21), Revision = 0 } };
        var vm = Create<TeamMailsViewModel>(service, new FakeDialogService());
        vm.SetWeek("2026-12-21");

        await vm.LoadAsync();

        Assert.True(vm.IsNotPublished);
        Assert.False(vm.IsEmpty);
        Assert.Equal("Semaine pas encore publiée.", vm.NotPublishedText);
        Assert.Empty(vm.Members);
    }
}
