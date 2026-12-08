using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Api;
using Easymakemoney.Services;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.ViewModels.Lists;
using Newtonsoft.Json;
using Xunit;

namespace Easymakemoney.Tests.ViewModels;

/// <summary>« Qui est là » (lot PREV-M) : les présents en lecture seule, sans coordonnées ni salaires.</summary>
public class TeamPresenceViewModelTests
{
    private const string PresentsJson = """
    {
      "at": "2026-12-07T15:02:00-04:00",
      "presents": [
        { "memberId": 4, "firstName": "Lina", "since": "2026-12-07T08:58:00-04:00", "onBreak": false },
        { "memberId": 9, "firstName": " Marc ", "since": "2026-12-07T13:30:00-04:00", "onBreak": true },
        { "memberId": null, "firstName": null, "since": null, "onBreak": false }
      ]
    }
    """;

    private sealed class FakeTeamPresenceService : ITeamPresenceService
    {
        public TeamPresents Result { get; set; } = new();
        public Queue<Exception> Exceptions { get; } = new();
        public int Calls { get; private set; }

        public Task<TeamPresents> GetPresentsAsync()
        {
            Calls++;
            if (Exceptions.Count > 0)
                throw Exceptions.Dequeue();
            return Task.FromResult(Result);
        }
    }

    private readonly FakeTeamPresenceService _service = new();
    private readonly FakeDialogService _dialog = new();

    private TeamPresenceViewModel Create() => new(_service, _dialog);

    [Fact]
    public async Task Load_ShowsThePresents_WithTheStoreTime()
    {
        _service.Result = JsonConvert.DeserializeObject<TeamPresents>(PresentsJson)!;
        var vm = Create();

        await vm.LoadAsync();

        Assert.Equal(3, vm.Presents.Count);
        Assert.Equal("3 personnes pointées", vm.CountText);
        Assert.False(vm.HasNotice);
        Assert.Equal("Lina", vm.Presents[0].Name);
        Assert.Equal("Arrivé à 08:58", vm.Presents[0].SinceText);
        Assert.Equal("Présent", vm.Presents[0].StateText);
        Assert.Equal("Marc", vm.Presents[1].Name);
        Assert.Equal("En pause", vm.Presents[1].StateText);
        Assert.Equal("Sans prénom", vm.Presents[2].Name);
        Assert.False(vm.Presents[2].HasSince);
    }

    [Fact]
    public async Task Load_Nobody_SaysSo()
    {
        _service.Result = new TeamPresents();
        var vm = Create();

        await vm.LoadAsync();

        Assert.Empty(vm.Presents);
        Assert.Equal(TeamPresenceViewModel.EmptyText, vm.Notice);
        Assert.Equal(string.Empty, vm.CountText);
    }

    [Fact]
    public async Task Load_OnePerson_Singular()
    {
        _service.Result = new TeamPresents { presents = new() { new TeamPresent { firstName = "Lina" } } };
        var vm = Create();

        await vm.LoadAsync();

        Assert.Equal("1 personne pointée", vm.CountText);
    }

    [Fact]
    public async Task Load_ModuleInactive_ExplainsQuietly()
    {
        _service.Exceptions.Enqueue(new ApiException(new ApiError { Code = "MODULE_INACTIVE", Message = "x" }, HttpStatusCode.Forbidden));
        var vm = Create();

        await vm.LoadAsync();

        Assert.Equal(TeamPresenceViewModel.ModuleInactiveText, vm.Notice);
        Assert.Empty(_dialog.ShownErrors);
    }

    [Fact]
    public async Task Load_Forbidden_ExplainsQuietly()
    {
        _service.Exceptions.Enqueue(new ApiException(new ApiError { Code = "FORBIDDEN", Message = "x" }, HttpStatusCode.Forbidden));
        var vm = Create();

        await vm.LoadAsync();

        Assert.Equal(TeamPresenceViewModel.ForbiddenText, vm.Notice);
        Assert.Empty(_dialog.ShownErrors);
    }

    [Fact]
    public async Task Load_Offline_ClearsTheOldList()
    {
        _service.Result = JsonConvert.DeserializeObject<TeamPresents>(PresentsJson)!;
        var vm = Create();
        await vm.LoadAsync();
        _service.Exceptions.Enqueue(ApiException.NoConnection());

        await vm.RefreshCommand.ExecuteAsync(null);

        Assert.Empty(vm.Presents);
        Assert.Equal(TeamPresenceViewModel.OfflineText, vm.Notice);
        Assert.Equal(string.Empty, vm.CountText);
        Assert.Equal(2, _service.Calls);
    }

    [Fact]
    public async Task Load_UnexpectedError_IsShown()
    {
        _service.Exceptions.Enqueue(new InvalidOperationException("boom"));
        var vm = Create();

        await vm.LoadAsync();

        Assert.Single(_dialog.ShownErrors);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public void Model_HasNoContactOrPayFields()
    {
        var names = typeof(TeamPresent).GetProperties().Select(p => p.Name.ToLowerInvariant()).ToList();
        foreach (var forbidden in new[] { "email", "phone", "rate", "gross", "salary", "reason", "code", "pin" })
            Assert.DoesNotContain(names, name => name.Contains(forbidden));
    }
}
