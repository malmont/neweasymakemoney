using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Services;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.ViewModels.Lists;
using Xunit;
using static Easymakemoney.Tests.Models.TileScreensTests;

namespace Easymakemoney.Tests.ViewModels;

/// <summary>Écrans « Invitations du groupe » et « Messages des abonnés ».</summary>
public class GroupInvitationsAndSubscriberMessagesViewModelTests
{
    private sealed class FakeGroup : IGroupInvitationService
    {
        public List<GroupInvitation> Invitations { get; set; } = new()
        {
            new GroupInvitation { Id = 4, Group = "Groupe Nord", Consent = "Texte", ConsentVersion = "v1", SameCompanyConsent = "Même", SameCompanyConsentVersion = 2 },
        };
        public GroupSameCompany SameCompany { get; set; } = new();
        public Exception? LoadError { get; set; }
        public Exception? ActionError { get; set; }
        public int Loads { get; private set; }
        public List<string> Calls { get; } = new();

        public Task<List<GroupInvitation>> GetInvitationsAsync()
        {
            Loads++;
            return LoadError != null ? Task.FromException<List<GroupInvitation>>(LoadError) : Task.FromResult(Invitations);
        }

        public Task<GroupSameCompany> GetSameCompanyAsync() => Task.FromResult(SameCompany);

        public Task AcceptAsync(GroupInvitation invitation, bool sameCompany) => Call($"accept {invitation.Id} {sameCompany}");
        public Task RefuseAsync(int invitationId) => Call($"refuse {invitationId}");
        public Task ConfirmSameCompanyAsync(SameCompanyRequest request) => Call($"confirm {request.Id}");
        public Task RefuseSameCompanyAsync(int requestId) => Call($"refuse-same {requestId}");
        public Task RemoveSameCompanyAsync() => Call("remove");

        private Task Call(string call)
        {
            Calls.Add(call);
            return ActionError != null ? Task.FromException(ActionError) : Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Invitations_Empty_SaysSo()
    {
        var vm = new GroupInvitationsViewModel(new FakeGroup { Invitations = new() }, new FakeDialogService());

        await vm.LoadAsync();

        Assert.True(vm.IsInvitationsEmpty);
        Assert.Equal("Aucune invitation.", GroupInvitationsViewModel.EmptyText);
        Assert.True(vm.ShowNoSameCompany);
    }

    [Fact]
    public async Task Accept_WithoutTheBox_SendsNothing()
    {
        var service = new FakeGroup();
        var vm = new GroupInvitationsViewModel(service, new FakeDialogService());
        await vm.LoadAsync();

        await vm.AcceptCommand.ExecuteAsync(vm.Invitations[0]);

        Assert.Empty(service.Calls);
        Assert.Equal(GroupInvitationsViewModel.ConsentRequiredText, vm.Invitations[0].Error);
    }

    [Fact]
    public async Task Accept_WithBothBoxes_SendsSameCompany_ThenReloads()
    {
        var service = new FakeGroup();
        var dialogs = new FakeDialogService();
        var vm = new GroupInvitationsViewModel(service, dialogs);
        await vm.LoadAsync();

        vm.Invitations[0].IsConsentChecked = true;
        vm.Invitations[0].IsSameCompanyChecked = true;
        await vm.AcceptCommand.ExecuteAsync(vm.Invitations[0]);

        Assert.Equal(new[] { "accept 4 True" }, service.Calls);
        Assert.Equal(new[] { GroupInvitationsViewModel.AcceptedText }, dialogs.ShownInfos);
        Assert.Equal(2, service.Loads);
    }

    [Fact]
    public async Task Refuse_AsksFirst()
    {
        var service = new FakeGroup();
        var dialogs = new FakeDialogService { ConfirmResult = false };
        var vm = new GroupInvitationsViewModel(service, dialogs);
        await vm.LoadAsync();

        await vm.RefuseCommand.ExecuteAsync(vm.Invitations[0]);
        dialogs.ConfirmResult = true;
        await vm.RefuseCommand.ExecuteAsync(vm.Invitations[0]);

        Assert.Equal(new[] { "refuse 4" }, service.Calls);
        Assert.Equal(2, dialogs.ConfirmCalls.Count);
    }

    [Fact]
    public async Task Accept_ShopLimit_ShowsTheMessageAndReloads()
    {
        var service = new FakeGroup { ActionError = Api(HttpStatusCode.Conflict, """{ "error": "GROUP_SHOP_LIMIT" }""") };
        var dialogs = new FakeDialogService();
        var vm = new GroupInvitationsViewModel(service, dialogs);
        await vm.LoadAsync();

        vm.Invitations[0].IsConsentChecked = true;
        await vm.AcceptCommand.ExecuteAsync(vm.Invitations[0]);

        Assert.Equal(new[] { "Ce groupe a atteint son nombre maximal de boutiques." }, dialogs.ShownInfos);
        Assert.Equal(2, service.Loads);
    }

    [Fact]
    public async Task Accept_ConsentRequired_ShowsOnTheInvitation()
    {
        var service = new FakeGroup { ActionError = Api(HttpStatusCode.UnprocessableEntity, """{ "error": "GROUP_CONSENT_REQUIRED" }""") };
        var vm = new GroupInvitationsViewModel(service, new FakeDialogService());
        await vm.LoadAsync();

        vm.Invitations[0].IsConsentChecked = true;
        await vm.AcceptCommand.ExecuteAsync(vm.Invitations[0]);

        Assert.Equal("Cochez « J'ai lu et j'accepte » pour continuer.", vm.Invitations[0].Error);
        Assert.Equal(1, service.Loads);
    }

    [Fact]
    public async Task Load_Forbidden_IsForTheShopManager()
    {
        var vm = new GroupInvitationsViewModel(new FakeGroup { LoadError = Api(HttpStatusCode.Forbidden, """{ "error": "GROUP_FORBIDDEN" }""") }, new FakeDialogService());

        await vm.LoadAsync();

        Assert.Equal("Réservé au gérant de la boutique.", vm.Notice);
        Assert.False(vm.ShowContent);
        Assert.False(vm.ShowNoSameCompany);
    }

    [Fact]
    public async Task SameCompany_Request_NeedsTheBox_ThenConfirms()
    {
        var service = new FakeGroup
        {
            SameCompany = new GroupSameCompany { Request = new SameCompanyRequest { Id = 12, Consent = "Texte", ConsentVersion = "sc-1" } },
        };
        var vm = new GroupInvitationsViewModel(service, new FakeDialogService());
        await vm.LoadAsync();

        await vm.ConfirmSameCompanyCommand.ExecuteAsync(null);
        Assert.Empty(service.Calls);
        Assert.True(vm.HasSameCompanyError);

        vm.IsSameCompanyConsentChecked = true;
        await vm.ConfirmSameCompanyCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "confirm 12" }, service.Calls);
        Assert.False(vm.ShowNoSameCompany);
    }

    [Fact]
    public async Task SameCompany_Remove_WarnsAboutRequestedTransfers()
    {
        var service = new FakeGroup { SameCompany = new GroupSameCompany { SameCompany = true, Since = new DateTime(2026, 10, 5) } };
        var dialogs = new FakeDialogService();
        var vm = new GroupInvitationsViewModel(service, dialogs);
        await vm.LoadAsync();

        await vm.RemoveSameCompanyCommand.ExecuteAsync(null);

        Assert.True(vm.IsLinked);
        Assert.Equal("Lié depuis le 5 octobre 2026", vm.LinkedText);
        Assert.Contains("transferts de stock seulement demandés seront annulés", dialogs.ConfirmCalls.Single().Message);
        Assert.Equal(new[] { "remove" }, service.Calls);
    }

    [Fact]
    public async Task SameCompany_Remove_NotSet_Reloads()
    {
        var service = new FakeGroup
        {
            SameCompany = new GroupSameCompany { SameCompany = true },
            ActionError = Api(HttpStatusCode.Conflict, """{ "error": "SAME_COMPANY_NOT_SET" }"""),
        };
        var dialogs = new FakeDialogService();
        var vm = new GroupInvitationsViewModel(service, dialogs);
        await vm.LoadAsync();

        await vm.RemoveSameCompanyCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "Votre boutique n'est pas liée au siège : il n'y a rien à retirer." }, dialogs.ShownInfos);
        Assert.Equal(2, service.Loads);
    }

    // ── Messages des abonnés ────────────────────────────────────────────────

    private sealed class FakeMessages : ISubscriberMessageService
    {
        public List<SubscriberThread> Threads { get; set; } = new() { new SubscriberThread { SubscriptionId = 21, Customer = "Anne", Unread = 1 } };
        public Queue<List<SubscriberMessage>> Pages { get; } = new();
        public Exception? Error { get; set; }
        public Exception? ReplyError { get; set; }
        public List<(int Id, int? Before)> Reads { get; } = new();
        public List<string> Replies { get; } = new();
        public TaskCompletionSource? Gate { get; set; }
        public bool Emailed { get; set; } = true;

        public Task<List<SubscriberThread>> GetThreadsAsync() =>
            Error != null ? Task.FromException<List<SubscriberThread>>(Error) : Task.FromResult(Threads);

        public Task<List<SubscriberMessage>> GetMessagesAsync(int subscriptionId, int? beforeId = null)
        {
            Reads.Add((subscriptionId, beforeId));
            if (Error != null)
                return Task.FromException<List<SubscriberMessage>>(Error);
            return Task.FromResult(Pages.Count > 0 ? Pages.Dequeue() : new List<SubscriberMessage>());
        }

        public async Task<SubscriberReplyResult> ReplyAsync(int subscriptionId, string body)
        {
            Replies.Add(body);
            if (Gate != null)
                await Gate.Task;
            if (ReplyError != null)
                throw ReplyError;
            return new SubscriberReplyResult { Message = new SubscriberMessage { Id = 900, Author = "shop", Body = body, CreatedAt = DateTime.Now }, Emailed = Emailed };
        }
    }

    private static List<SubscriberMessage> Page(int from, int count) =>
        Enumerable.Range(from, count).Select(id => new SubscriberMessage { Id = id, Body = $"m{id}", CreatedAt = new DateTime(2026, 12, 1).AddMinutes(id) }).ToList();

    [Fact]
    public async Task Threads_Open_GoesToTheThread()
    {
        var routes = new List<string>();
        var vm = new SubscriberThreadsViewModel(new FakeMessages(), new FakeDialogService()) { NavigateAsync = route => { routes.Add(route); return Task.CompletedTask; } };

        await vm.LoadAsync();
        await vm.OpenCommand.ExecuteAsync(vm.Threads[0]);

        Assert.Equal(new[] { "SubscriberThreadPage?SubscriptionId=21" }, routes);
    }

    [Fact]
    public async Task Threads_DirectorGetsTheMessage_NotACrash()
    {
        var dialogs = new FakeDialogService();
        var vm = new SubscriberThreadsViewModel(new FakeMessages { Error = Api(HttpStatusCode.Forbidden, """{ "error": "MODE_FORBIDDEN" }""") }, dialogs);

        await vm.LoadAsync();

        Assert.Equal("Réservé au gérant de la boutique.", vm.Notice);
        Assert.Empty(dialogs.ShownErrors);
    }

    [Fact]
    public async Task Threads_Empty_SaysSo()
    {
        var vm = new SubscriberThreadsViewModel(new FakeMessages { Threads = new() }, new FakeDialogService());

        await vm.LoadAsync();

        Assert.Equal(SubscriberThreadsViewModel.EmptyText, vm.Notice);
    }

    [Fact]
    public async Task Thread_FullPage_OffersOlder_WithTheOldestId()
    {
        var service = new FakeMessages();
        service.Pages.Enqueue(Page(151, 50));
        service.Pages.Enqueue(Page(140, 11));
        var vm = new SubscriberThreadViewModel(service, new FakeDialogService()) { SubscriptionId = 21 };

        await vm.LoadAsync();
        Assert.True(vm.HasOlder);

        await vm.LoadOlderCommand.ExecuteAsync(null);

        Assert.Equal(new (int, int?)[] { (21, null), (21, 151) }, service.Reads);
        Assert.Equal(61, vm.Messages.Count);
        Assert.Equal(140, vm.Messages.First().Id);
        Assert.Equal(200, vm.Messages.Last().Id);
        Assert.False(vm.HasOlder);
    }

    [Fact]
    public async Task Thread_Reply_AddsTheMessage_AndSaysWhetherTheSubscriberIsEmailed()
    {
        var service = new FakeMessages();
        service.Pages.Enqueue(Page(1, 3));
        var vm = new SubscriberThreadViewModel(service, new FakeDialogService()) { SubscriptionId = 21 };
        await vm.LoadAsync();

        vm.ReplyText = "  Merci, à demain  ";
        await vm.SendCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "Merci, à demain" }, service.Replies);
        Assert.Equal(900, vm.Messages.Last().Id);
        Assert.Equal(string.Empty, vm.ReplyText);
        Assert.Equal("L'abonné est prévenu par courriel.", vm.ReplyNotice);

        service.Emailed = false;
        vm.ReplyText = "Encore";
        await vm.SendCommand.ExecuteAsync(null);
        Assert.Equal("Courriel déjà envoyé dans l'heure.", vm.ReplyNotice);
    }

    [Fact]
    public async Task Thread_Reply_EmptyOrTooLong_IsNotSent()
    {
        var service = new FakeMessages();
        var vm = new SubscriberThreadViewModel(service, new FakeDialogService()) { SubscriptionId = 21 };
        await vm.LoadAsync();

        vm.ReplyText = " ";
        await vm.SendCommand.ExecuteAsync(null);
        vm.ReplyText = new string('a', 2001);
        await vm.SendCommand.ExecuteAsync(null);

        Assert.Empty(service.Replies);
        Assert.True(vm.HasReplyError);
    }

    [Fact]
    public async Task Thread_Reply_DoubleTap_SendsOnce()
    {
        var service = new FakeMessages { Gate = new TaskCompletionSource() };
        var vm = new SubscriberThreadViewModel(service, new FakeDialogService()) { SubscriptionId = 21 };
        await vm.LoadAsync();
        vm.ReplyText = "Bonjour";

        var first = vm.SendCommand.ExecuteAsync(null);
        await vm.SendCommand.ExecuteAsync(null);
        service.Gate.SetResult();
        await first;

        Assert.Single(service.Replies);
        Assert.False(vm.IsSending);
    }

    [Fact]
    public async Task Thread_Reply_ServerRefusal_ShowsUnderTheField()
    {
        var service = new FakeMessages { ReplyError = Api(HttpStatusCode.UnprocessableEntity, """{ "error": "BODY_TOO_LONG" }""") };
        var vm = new SubscriberThreadViewModel(service, new FakeDialogService()) { SubscriptionId = 21 };
        await vm.LoadAsync();

        vm.ReplyText = "Bonjour";
        await vm.SendCommand.ExecuteAsync(null);

        Assert.Equal("Votre réponse dépasse 2000 caractères.", vm.ReplyError);
        Assert.Equal("Bonjour", vm.ReplyText);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "MODE_FORBIDDEN", "Réservé au gérant de la boutique.")]
    [InlineData(HttpStatusCode.NotFound, "SUBSCRIPTION_NOT_FOUND", "Cet abonnement n'existe plus.")]
    public async Task Thread_Load_Refused_HidesTheReply(HttpStatusCode status, string code, string message)
    {
        var dialogs = new FakeDialogService();
        var vm = new SubscriberThreadViewModel(new FakeMessages { Error = Api(status, $$"""{ "error": "{{code}}" }""") }, dialogs) { SubscriptionId = 21 };

        await vm.LoadAsync();

        Assert.Equal(message, vm.Notice);
        Assert.False(vm.CanReply);
        Assert.Empty(dialogs.ShownErrors);
    }
}
