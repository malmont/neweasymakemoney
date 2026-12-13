using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Api;
using Easymakemoney.Services;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Lists;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests.ViewModels;

/// <summary>Écran « Alertes » et vignettes du lot NOTIF-VIGNETTES (contrat : docs/contrat-notif-vignettes.md).</summary>
public class AlertsViewModelTests
{
    private sealed class FakeTiles : IHomeTilesService
    {
        public List<HomeTile> Result { get; set; } = new();
        public Queue<Exception> Exceptions { get; } = new();
        public List<int?> Limits { get; } = new();
        public List<string> Dismissed { get; } = new();
        public Exception? DismissError { get; set; }

        public Task<List<HomeTile>> GetTilesAsync(string locale)
        {
            Limits.Add(null);
            return Answer();
        }

        public Task<List<HomeTile>> GetTilesAsync(string locale, int limit)
        {
            Limits.Add(limit);
            return Answer();
        }

        private Task<List<HomeTile>> Answer() =>
            Exceptions.Count > 0 ? Task.FromException<List<HomeTile>>(Exceptions.Dequeue()) : Task.FromResult(Result);

        public Task DismissAsync(string tileId)
        {
            if (DismissError != null)
                return Task.FromException(DismissError);
            Dismissed.Add(tileId);
            return Task.CompletedTask;
        }
    }

    private const string Json = """
    [
      { "id": "orders-to-ship", "kind": "alert", "severity": "followup", "priority": 50, "title": "Commandes à expédier", "text": "3 commandes attendent.",
        "action": { "screen": "commandes.a_expedier", "params": [] }, "sources": [], "dismissible": true, "figures": [] },
      { "id": "email-down", "kind": "alert", "severity": "indispensable", "priority": 100, "title": "Courriels en panne", "text": "Vos courriels ne partent plus.",
        "action": { "screen": "courriels.envoi", "params": [] }, "sources": [], "dismissible": false, "figures": [] },
      { "id": "pos-health", "kind": "alert", "severity": "urgent", "priority": 90, "title": "Caisse", "text": "La caisse ne répond plus.",
        "action": { "screen": "caisse.sante", "params": [] }, "sources": [], "dismissible": true, "figures": { "code": "OFFLINE", "level": "critical", "since": "2026-12-11" } },
      { "id": "group-transfers", "kind": "alert", "severity": "indispensable", "priority": 80, "title": "Transferts", "text": "2 transferts à traiter.",
        "action": { "screen": "groupe.transferts", "params": {} }, "sources": [], "dismissible": true, "figures": [] },
      { "id": "low-stock", "kind": "alert", "priority": 40, "title": "Stock bas", "text": "2 articles vont manquer.",
        "action": { "screen": "stock.low", "params": [] }, "sources": [], "dismissible": true, "figures": [] }
    ]
    """;

    private readonly FakeTiles _service = new() { Result = JsonConvert.DeserializeObject<List<HomeTile>>(Json)! };
    private readonly FakeDialogService _dialogs = new();
    private readonly List<string> _opened = new();

    private AlertsViewModel Create() => new(_service, _dialogs)
    {
        OpenScreenAsync = tile =>
        {
            _opened.Add(tile.id);
            return Task.FromResult(true);
        },
    };

    [Fact]
    public async Task Load_AsksTheLongList_AndSortsByPriority()
    {
        var viewModel = Create();

        await viewModel.LoadAsync();

        Assert.Equal(new int?[] { 20 }, _service.Limits);
        Assert.Equal(new[] { "email-down", "pos-health", "group-transfers", "orders-to-ship", "low-stock" }, viewModel.Tiles.Select(tile => tile.id));
        Assert.Equal("5 alertes", viewModel.CountText);
        Assert.False(viewModel.HasNotice);
    }

    [Fact]
    public async Task Load_Empty_ShowsTheEmptyNotice()
    {
        _service.Result = new();
        var viewModel = Create();

        await viewModel.LoadAsync();

        Assert.Empty(viewModel.Tiles);
        Assert.Equal(AlertsViewModel.EmptyText, viewModel.Notice);
        Assert.Equal(string.Empty, viewModel.CountText);
    }

    [Fact]
    public async Task Load_Offline_ClearsTheListWithoutDialog()
    {
        var viewModel = Create();
        await viewModel.LoadAsync();
        _service.Exceptions.Enqueue(new ApiException(new ApiError { Code = "NO_CONNECTION", Message = "x" }, HttpStatusCode.ServiceUnavailable));

        await viewModel.RefreshCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.Tiles);
        Assert.Equal(AlertsViewModel.OfflineText, viewModel.Notice);
        Assert.Empty(_dialogs.ShownErrors);
    }

    [Fact]
    public async Task Load_OtherError_ShowsItOnce()
    {
        _service.Exceptions.Enqueue(new InvalidOperationException("x"));
        var viewModel = Create();

        await viewModel.LoadAsync();

        Assert.Single(_dialogs.ShownErrors);
        Assert.False(viewModel.HasNotice);
    }

    [Fact]
    public async Task Open_KnownScreen_Navigates()
    {
        var viewModel = Create();
        await viewModel.LoadAsync();

        await viewModel.OpenCommand.ExecuteAsync(viewModel.Tiles.Single(tile => tile.id == "group-transfers"));

        Assert.Equal(new[] { "group-transfers" }, _opened);
        Assert.Empty(_dialogs.ShownInfos);
    }

    [Fact]
    public async Task Open_ScreenMissingFromTheApp_SaysToUseTheWebInsteadOfNavigating()
    {
        var viewModel = Create();
        await viewModel.LoadAsync();

        await viewModel.OpenCommand.ExecuteAsync(viewModel.Tiles.Single(tile => tile.id == "email-down"));

        Assert.Empty(_opened);
        Assert.Equal(new[] { AlertsViewModel.WebOnlyMessage }, _dialogs.ShownInfos);
    }

    [Fact]
    public async Task Dismiss_RemovesTheTile_AndRecounts()
    {
        var viewModel = Create();
        await viewModel.LoadAsync();

        await viewModel.DismissCommand.ExecuteAsync(viewModel.Tiles.Single(tile => tile.id == "low-stock"));

        Assert.Equal(new[] { "low-stock" }, _service.Dismissed);
        Assert.DoesNotContain(viewModel.Tiles, tile => tile.id == "low-stock");
        Assert.Equal("4 alertes", viewModel.CountText);
    }

    [Fact]
    public async Task Dismiss_NotDismissible_DoesNothing()
    {
        var viewModel = Create();
        await viewModel.LoadAsync();

        await viewModel.DismissCommand.ExecuteAsync(viewModel.Tiles.Single(tile => tile.id == "email-down"));

        Assert.Empty(_service.Dismissed);
        Assert.Equal(5, viewModel.Tiles.Count);
    }

    [Fact]
    public async Task Dismiss_Failure_KeepsTheTile_AndSaysSo()
    {
        var viewModel = Create();
        await viewModel.LoadAsync();
        _service.DismissError = new InvalidOperationException("x");

        await viewModel.DismissCommand.ExecuteAsync(viewModel.Tiles.Single(tile => tile.id == "low-stock"));

        Assert.Equal(5, viewModel.Tiles.Count);
        Assert.Equal(new[] { AlertsViewModel.DismissFailedText }, _dialogs.ShownInfos);
    }

    [Fact]
    public void Severity_GivesTheLabel_AndOldServersStillWork()
    {
        var tiles = JsonConvert.DeserializeObject<List<HomeTile>>(Json)!.ToDictionary(tile => tile.id);

        Assert.Equal("Important", tiles["email-down"].KindText);
        Assert.True(tiles["email-down"].IsIndispensable);
        Assert.Equal("Urgent", tiles["pos-health"].KindText);
        Assert.True(tiles["pos-health"].IsUrgent);
        Assert.Equal("Alerte", tiles["orders-to-ship"].KindText);
        Assert.Null(tiles["low-stock"].severity);
        Assert.Equal("Alerte", tiles["low-stock"].KindText);
    }

    [Fact]
    public void WebOnly_FollowsTheScreensTheAppCanOpen()
    {
        var tiles = JsonConvert.DeserializeObject<List<HomeTile>>(Json)!.ToDictionary(tile => tile.id);

        Assert.True(tiles["email-down"].IsWebOnly);
        Assert.False(tiles["pos-health"].IsWebOnly);
        Assert.False(tiles["orders-to-ship"].IsWebOnly);
        Assert.False(tiles["group-transfers"].IsWebOnly);
        Assert.False(tiles["low-stock"].IsWebOnly);
        Assert.False(new HomeTile { id = "info" }.IsWebOnly);
    }

    [Theory]
    [InlineData("groupe.transferts", null, true)]
    [InlineData("pertes.boitiers", null, true)]
    [InlineData("documents.review", """{"documentId":7}""", true)]
    [InlineData("documents.review", "{}", false)]
    [InlineData("periode.budget", """{"periodId":3}""", true)]
    [InlineData("periode.budget", "[]", false)]
    [InlineData("simulateur", null, true)]
    [InlineData("periode", """{"periodId":3}""", true)]
    [InlineData("periode", null, true)]
    [InlineData("periode", "[]", true)]
    [InlineData("preparation", null, true)]
    [InlineData("periode.preparation", """{"periodId":12}""", true)]
    [InlineData("periode.preparation", "[]", true)]
    [InlineData("courriels.envoi", null, false)]
    [InlineData("forfait", null, false)]
    [InlineData("caisse.sante", null, true)]
    [InlineData("commandes.a_expedier", null, true)]
    [InlineData("reservations", """{"status":"pending"}""", true)]
    [InlineData("reservations", "[]", true)]
    [InlineData("reservations", """{"status":"confirmed"}""", false)]
    [InlineData("abonnements.messages", null, true)]
    [InlineData("groupe.invitations", null, true)]
    [InlineData("equipe.feuilles", """{"week":"2026-12-07"}""", true)]
    [InlineData("equipe.feuilles", "[]", true)]
    [InlineData("equipe.pointages", """{"date":"2026-12-08"}""", true)]
    [InlineData("equipe.pointages", null, true)]
    [InlineData("equipe.planning", """{"week":"2026-12-14"}""", true)]
    [InlineData("equipe", """{"week":"2026-12-07"}""", true)]
    [InlineData("taux", null, false)]
    [InlineData(null, null, false)]
    public void CanOpen_MatchesTheNavigator(string? screen, string? parameters, bool expected)
    {
        var token = parameters == null ? null : JToken.Parse(parameters);

        Assert.Equal(expected, ScreenNavigator.CanOpen(screen, token));
    }

    /// <summary>« Préparer une période » est retiré : ses codes d'écran ouvrent « Nouveau plan » avec la période pré-choisie.</summary>
    [Theory]
    [InlineData(12, "PrevProposalsPage?PeriodId=12")]
    [InlineData(0, "PrevProposalsPage")]
    public void NewPlanRoute_OldPreparationCodes_OpenNewPlanWithThePeriod(int periodId, string expected)
    {
        Assert.Equal(expected, ScreenNavigator.NewPlanRoute(periodId));
    }
}
