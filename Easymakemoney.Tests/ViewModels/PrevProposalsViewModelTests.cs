using System.Globalization;
using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Api;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Lists;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests.ViewModels;

/// <summary>« Nouveau plan » (lots PREV-M, PREV-CLAIR) : périodes choisies, trois scénarios, commentaire de l'IA, choix validé par le gérant.</summary>
[Collection("SiteCurrency")]
public class PrevProposalsViewModelTests : IDisposable
{
    public const string ProposalJson = """
    {
      "notice": "Estimations",
      "base": {},
      "scenarios": [
        {
          "key": "strong",
          "bounds": { "ads": 1.5, "purchases": 1.2, "promotions": true },
          "inputs": { "from": "2026-12-03", "months": 3, "ads": 15000, "trip": { "startsOn": "2027-01-10", "endsOn": "2027-01-14" } },
          "simulation": {
            "from": "2026-12-03", "to": "2027-03-02",
            "months": [
              { "index": 0, "sales": { "central": 100000, "low": 80000, "high": 120000 }, "result": { "central": 20000, "low": 5000, "high": 35000 },
                "treasury": { "central": 500000, "low": 450000, "high": 550000 }, "charges": { "total": 30000, "fixed": 25000 }, "purchases": 40000 },
              { "index": 1, "sales": { "central": 110000, "low": 90000, "high": 130000 }, "result": { "central": 25000, "low": 8000, "high": 40000 },
                "treasury": { "central": 520000, "low": 400000, "high": 600000 }, "charges": { "total": 30000, "fixed": 25000 }, "purchases": 45000 }
            ],
            "caveats": [], "previewHash": "hash-strong"
          }
        },
        {
          "key": "cautious",
          "bounds": { "ads": 0.5, "purchases": 0.8, "promotions": false },
          "inputs": { "from": "2026-12-03", "months": 3, "ads": 5000 },
          "simulation": { "from": "2026-12-03", "to": "2027-03-02", "months": [], "caveats": [], "previewHash": "hash-cautious" }
        }
      ],
      "commentary": { "conversationId": 41, "messageId": 7, "state": "pending" }
    }
    """;

    /// <summary>§ 19.1 : la période en cours (déjà suivie par la v3) et les suivantes, sur 12 mois.</summary>
    public const string PeriodsJson = """
    {
      "today": "2026-12-13", "frequency": "quarterly", "maxPeriods": 4,
      "periods": [
        { "id": 10, "periodKey": "2027-Q2", "name": "Printemps 2027", "from": "2027-03-01", "to": "2027-05-31", "state": "future", "plan": null },
        { "id": 9, "periodKey": "2027-Q1", "name": "Hiver 2026-2027", "from": "2026-12-01", "to": "2027-02-28", "state": "current", "plan": { "planId": 12, "version": 3, "scope": "periods" } },
        { "id": 11, "periodKey": "2027-Q3", "name": "Été 2027", "from": "2027-06-01", "to": "2027-08-31", "state": "future", "plan": { "planId": 12, "version": 3, "scope": "periods" } },
        { "id": 12, "periodKey": "2027-Q4", "name": "Automne 2027", "from": "2027-09-01", "to": "2027-11-30", "state": "future", "plan": null },
        { "id": 13, "periodKey": "2028-Q1", "name": "Hiver 2027-2028", "from": "2027-12-01", "to": "2028-02-29", "state": "future", "plan": null }
      ]
    }
    """;

    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private readonly FakePrevService _service = new();
    private readonly FakePreparationService _preparation = new();
    private readonly FakeDialogService _dialog = new();
    private readonly List<TimeSpan> _delays = new();
    private int _backCalls;

    public PrevProposalsViewModelTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
        SiteCurrency.Reset();
        SiteCurrency.SetCurrency("EUR");
        _service.Proposal = JsonConvert.DeserializeObject<PrevProposalResponse>(ProposalJson)!;
        _service.Periods = JsonConvert.DeserializeObject<PrevPlannable>(PeriodsJson)!;
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    private static ApiException Refusal(string code, HttpStatusCode status, JObject? body = null) =>
        new(new ApiError { Code = code, Message = code, Body = body }, status);

    private static ConsoleConversation Conversation(string state, string text = "") => new()
    {
        id = 41,
        messages = new()
        {
            new ConsoleMessage { messageId = 6, role = "user", state = "done", blocks = new() { new ConsoleBlock { type = "text", text = "question" } } },
            new ConsoleMessage { messageId = 7, role = "assistant", state = state, blocks = new() { new ConsoleBlock { type = "text", text = text } } },
        },
    };

    private PrevProposalsViewModel Create(int periodId = 0) => new(_service, _preparation, _dialog)
    {
        PeriodId = periodId,
        DelayAsync = (delay, _) => { _delays.Add(delay); return Task.CompletedTask; },
        GoBackAsync = () => { _backCalls++; return Task.CompletedTask; },
    };

    /// <summary>L'écran ouvert : la liste des périodes lue, la période en cours pré-choisie.</summary>
    private async Task<PrevProposalsViewModel> LoadedAsync(int periodId = 0)
    {
        var vm = Create(periodId);
        await vm.LoadAsync();
        return vm;
    }

    private async Task<PrevProposalsViewModel> ProposedAsync()
    {
        _service.Conversations.Enqueue(Conversation("done", "Le scénario prudent protège la trésorerie."));
        var vm = await LoadedAsync();
        await vm.ProposeCommand.ExecuteAsync(null);
        return vm;
    }

    [Fact]
    public async Task Propose_ShowsTheScenarios_WithServerFigures()
    {
        var vm = await ProposedAsync();

        Assert.Equal(1, _service.ProposeCalls);
        Assert.Equal(2, vm.Scenarios.Count);
        Assert.True(vm.HasScenarios);
        var strong = vm.Scenarios[0];
        Assert.Equal("Hypothèse forte", strong.Title);
        Assert.Contains("Publicité ×1,5", strong.BoundsText);
        Assert.Contains("promotions gardées", strong.BoundsText);
        Assert.StartsWith("Ventes 2 100,00", Plain(strong.SalesText));
        Assert.Contains("Trésorerie la plus basse (prudente) 4 000,00", Plain(strong.TreasuryText));
        Assert.True(strong.CanChoose);
        Assert.Equal("Trésorerie : non calculée (aucun solde saisi)", vm.Scenarios[1].TreasuryText);
        Assert.Equal("Ventes : non calculable", vm.Scenarios[1].SalesText);
    }

    [Fact]
    public async Task Propose_ReadsTheCommentary_UntilDone()
    {
        _service.Conversations.Enqueue(Conversation("pending"));
        _service.Conversations.Enqueue(Conversation("done", "Le scénario prudent protège la trésorerie."));
        var vm = await LoadedAsync();

        await vm.ProposeCommand.ExecuteAsync(null);
        await WaitForAsync(() => vm.HasCommentary);

        Assert.Equal("Le scénario prudent protège la trésorerie.", vm.CommentaryText);
        Assert.Equal(2, _service.ConversationCalls);
        Assert.Equal(new[] { TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) }, _delays);
        Assert.False(vm.IsCommentaryPending);
    }

    [Fact]
    public async Task Commentary_StopsAfterMaxPolls_AndCanBeReread()
    {
        _service.Conversations.Enqueue(Conversation("pending"));
        var vm = await LoadedAsync();

        await vm.ProposeCommand.ExecuteAsync(null);
        await WaitForAsync(() => vm.IsCommentaryStopped);

        Assert.Equal(PrevProposalRules.MaxPolls, _service.ConversationCalls);
        Assert.Equal(TimeSpan.FromSeconds(15), _delays[^1]);
        Assert.False(vm.HasCommentary);

        _service.Conversations.Enqueue(Conversation("done", "Enfin."));
        await vm.RereadCommentaryCommand.ExecuteAsync(null);
        Assert.Equal("Enfin.", vm.CommentaryText);
        Assert.Equal(1, _service.ProposeCalls);
    }

    [Fact]
    public async Task Commentary_Failed_KeepsTheFigures()
    {
        _service.Conversations.Enqueue(Conversation("failed"));
        var vm = await LoadedAsync();

        await vm.ProposeCommand.ExecuteAsync(null);
        await WaitForAsync(() => vm.HasCommentary);

        Assert.Contains("les chiffres restent valables", vm.CommentaryText);
        Assert.Equal(2, vm.Scenarios.Count);
    }

    [Fact]
    public async Task Commentary_StopsWhenTheScreenCloses()
    {
        var vm = new PrevProposalsViewModel(_service, _preparation, _dialog)
        {
            DelayAsync = (delay, token) => Task.Delay(Timeout.InfiniteTimeSpan, token),
        };
        await vm.LoadAsync();
        await vm.ProposeCommand.ExecuteAsync(null);
        Assert.True(vm.IsCommentaryPending);

        vm.StopPolling();
        await WaitForAsync(() => !vm.IsCommentaryPending);

        Assert.Equal(0, _service.ConversationCalls);
        Assert.False(vm.IsCommentaryStopped);
    }

    [Fact]
    public async Task Choose_Confirmed_SendsTheInputsUnchanged_WithThePreviewHash()
    {
        _service.Created = new PrevPlanCreated
        {
            plan = new PrevCurrentPlan { id = 3, version = 2 },
            skipped = new() { new PrevSkippedPeriod { periodId = 9, reason = "closed" } },
        };
        var vm = await ProposedAsync();

        await vm.ChooseCommand.ExecuteAsync(vm.Scenarios[0]);

        Assert.Single(_dialog.ConfirmCalls);
        Assert.Contains("le voyage d'achat sera créé", _dialog.ConfirmCalls[0].Message);
        var body = Assert.Single(_service.ValidateBodies);
        Assert.Equal("hash-strong", (string?)body["previewHash"]);
        Assert.Equal(JTokenType.String, body["from"]!.Type);
        Assert.Equal("2026-12-03", (string?)body["from"]);
        Assert.Equal("2027-01-10", (string?)body["trip"]!["startsOn"]);
        Assert.Equal(15000, (int)body["ads"]!);
        Assert.Contains("version 2", _dialog.ShownInfos.Single());
        Assert.Contains("1 période déjà fermée n'a pas été touchée.", _dialog.ShownInfos.Single());
        Assert.Equal(1, _backCalls);
        Assert.Null(vm.Scenarios[0].inputs!["previewHash"]);
    }

    [Fact]
    public async Task Choose_SerializedBody_KeepsDatesAsWritten()
    {
        var vm = await ProposedAsync();

        await vm.ChooseCommand.ExecuteAsync(vm.Scenarios[0]);

        var json = JsonConvert.SerializeObject(_service.ValidateBodies.Single());
        Assert.Contains("\"from\":\"2026-12-03\"", json);
        Assert.Contains("\"endsOn\":\"2027-01-14\"", json);
    }

    [Fact]
    public async Task Choose_Cancelled_SendsNothing()
    {
        var vm = await ProposedAsync();
        _dialog.ConfirmResult = false;

        await vm.ChooseCommand.ExecuteAsync(vm.Scenarios[1]);

        Assert.Empty(_service.ValidateBodies);
        Assert.Equal(0, _backCalls);
    }

    [Fact]
    public async Task Choose_PreviewChanged_ReplacesTheSimulation_AndAsksAgain()
    {
        var vm = await ProposedAsync();
        var fresh = JObject.Parse("""
            { "code": "PREVIEW_CHANGED", "simulation": { "from": "2026-12-04", "to": "2027-03-03", "months": [], "caveats": [], "previewHash": "hash-new" } }
            """);
        _service.ValidateExceptions.Enqueue(Refusal("PREVIEW_CHANGED", HttpStatusCode.Conflict, fresh));

        await vm.ChooseCommand.ExecuteAsync(vm.Scenarios[1]);

        Assert.Single(_service.ValidateBodies);
        Assert.Equal(0, _backCalls);
        Assert.Contains("confirmez à nouveau", _dialog.ShownInfos.Single());
        var updated = vm.Scenarios[1];
        Assert.Equal("hash-new", updated.simulation!.previewHash);
        Assert.Equal("2026-12-04", updated.simulation.from);
        Assert.Equal("cautious", updated.key);

        await vm.ChooseCommand.ExecuteAsync(updated);
        Assert.Equal("hash-new", (string?)_service.ValidateBodies[1]["previewHash"]);
        Assert.Equal(1, _backCalls);
    }

    [Fact]
    public async Task Choose_TripOverlap_ExplainsAndStays()
    {
        var vm = await ProposedAsync();
        _service.ValidateExceptions.Enqueue(Refusal("TRIP_OVERLAP", HttpStatusCode.Conflict));

        await vm.ChooseCommand.ExecuteAsync(vm.Scenarios[0]);

        Assert.Contains("chevauchent un autre voyage", _dialog.ShownInfos.Single());
        Assert.Equal(0, _backCalls);
        Assert.Empty(_dialog.ShownErrors);
    }

    [Fact]
    public async Task Propose_ForbiddenForTheDirector_ClosesTheScreenQuietly()
    {
        _service.ProposeExceptions.Enqueue(Refusal("FORBIDDEN", HttpStatusCode.Forbidden));
        var vm = await LoadedAsync();

        await vm.ProposeCommand.ExecuteAsync(null);

        Assert.True(vm.IsClosed);
        Assert.False(vm.CanPropose);
        Assert.Empty(_dialog.ShownErrors);
        Assert.Empty(_dialog.ShownInfos);

        await vm.ProposeCommand.ExecuteAsync(null);
        Assert.Equal(1, _service.ProposeCalls);
    }

    [Theory]
    [InlineData("AI_NOT_INCLUDED", HttpStatusCode.Forbidden, "pas comprise dans votre formule")]
    [InlineData("AI_CREDITS_EXHAUSTED", HttpStatusCode.PaymentRequired, "épuisées")]
    [InlineData("AI_DAILY_LIMIT", HttpStatusCode.TooManyRequests, "Limite du jour")]
    public async Task Propose_AiRefusals_AreExplained(string code, HttpStatusCode status, string expected)
    {
        _service.ProposeExceptions.Enqueue(Refusal(code, status));
        var vm = await LoadedAsync();

        await vm.ProposeCommand.ExecuteAsync(null);

        Assert.Contains(expected, _dialog.ShownInfos.Single());
        Assert.False(vm.IsClosed);
        Assert.False(vm.HasScenarios);
    }

    [Fact]
    public async Task Propose_NoAnswer_IsUncertain_AndOnlyRetriedByHand()
    {
        _service.ProposeExceptions.Enqueue(ApiException.NoConnection());
        var vm = await LoadedAsync();

        await vm.ProposeCommand.ExecuteAsync(null);

        Assert.True(vm.IsUncertain);
        Assert.Contains("2 unités d'IA", vm.UncertainText);
        Assert.Equal(1, _service.ProposeCalls);

        await vm.RetryProposeCommand.ExecuteAsync(null);
        Assert.False(vm.IsUncertain);
        Assert.Equal(2, _service.ProposeCalls);
        Assert.Equal(2, vm.Scenarios.Count);
    }

    [Fact]
    public async Task Propose_WhileUncertain_NormalButtonDoesNothing()
    {
        _service.ProposeExceptions.Enqueue(ApiException.NoConnection());
        var vm = await LoadedAsync();
        await vm.ProposeCommand.ExecuteAsync(null);

        Assert.False(vm.CanPropose);
        await vm.ProposeCommand.ExecuteAsync(null);
        Assert.Equal(1, _service.ProposeCalls);
    }

    [Fact]
    public async Task Choose_DoubleTap_OpensOneConfirmation_AndSendsOnePlan()
    {
        var vm = await ProposedAsync();
        var gate = new GateDialog();
        var gated = new PrevProposalsViewModel(_service, _preparation, gate) { GoBackAsync = () => Task.CompletedTask };
        foreach (var scenario in vm.Scenarios)
            gated.Scenarios.Add(scenario);

        var first = gated.ChooseCommand.ExecuteAsync(gated.Scenarios[0]);
        await ((Task)typeof(PrevProposalsViewModel).GetMethod("Choose", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(gated, new object[] { gated.Scenarios[0] })!);
        gate.Answer.SetResult(true);
        await first;

        Assert.Equal(1, gate.ConfirmCalls);
        Assert.Single(_service.ValidateBodies);
    }

    /// <summary>Fenêtre de confirmation qui reste ouverte jusqu'à la réponse donnée par l'essai.</summary>
    private sealed class GateDialog : Easymakemoney.Services.Dialog.IDialogService
    {
        public TaskCompletionSource<bool> Answer { get; } = new();
        public int ConfirmCalls { get; private set; }
        public Task ShowErrorAsync(Exception exception) => Task.CompletedTask;
        public Task ShowInfoAsync(string message, string title = "Information") => Task.CompletedTask;
        public Task<bool> ConfirmAsync(string title, string message, string accept = "Oui", string cancel = "Non")
        {
            ConfirmCalls++;
            return Answer.Task;
        }
        public Task<string?> PromptAsync(string title, string message, string accept = "Valider", string cancel = "Annuler",
            string? initialValue = null, Keyboard? keyboard = null, string? placeholder = null) => Task.FromResult<string?>(null);
        public Task<string?> ChooseAsync(string title, IReadOnlyList<string> choices, string cancel = "Annuler", string? message = null) =>
            Task.FromResult<string?>(null);
    }

    [Fact]
    public void ButtonText_ShowsTheCost()
    {
        Assert.Equal("Me proposer 3 scénarios (2 unités d'IA)", Create().ProposeButtonText);
    }

    private static string Plain(string text) => text.Replace('\u202F', ' ').Replace('\u00A0', ' ');

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
            await Task.Delay(10);
        Assert.True(condition());
    }

    private static PrevProposalResponse Changed(Action<JObject> change)
    {
        var json = JObject.Parse(ProposalJson);
        change(json);
        return JsonConvert.DeserializeObject<PrevProposalResponse>(json.ToString())!;
    }

    [Fact]
    public void CandidateBadges_Absent_NoBadge()
    {
        var response = JsonConvert.DeserializeObject<PrevProposalResponse>(ProposalJson)!;

        Assert.All(response.scenarios, scenario =>
        {
            Assert.Null(scenario.CashSafeBadge);
            Assert.Null(scenario.EnoughStockBadge);
        });
        Assert.Empty(PrevProposalRules.Caveats(response));
    }

    [Fact]
    public void CandidateBadges_TrueIsGreen_FalseIsOrange_NullHasNoBadge()
    {
        var response = Changed(json =>
        {
            json["scenarios"]![0]!["candidates"] = JObject.Parse("""{ "cashSafe": true, "enoughStock": false }""");
            json["scenarios"]![1]!["candidates"] = JObject.Parse("""{ "cashSafe": null, "enoughStock": true }""");
        });
        var strong = response.scenarios[0];
        var cautious = response.scenarios[1];

        Assert.Equal(("✓ Trésorerie sûre : oui", "on_track"), (strong.CashSafeBadge!.Text, strong.CashSafeBadge.State));
        Assert.Equal(PrevRules.BadgeColor("on_track"), strong.CashSafeBadge.StateColor);
        Assert.Equal(("! Assez de stock : non", "watch"), (strong.EnoughStockBadge!.Text, strong.EnoughStockBadge.State));
        Assert.Equal(PrevRules.BadgeColor("watch"), strong.EnoughStockBadge.StateColor);
        Assert.Null(cautious.CashSafeBadge);
        Assert.Equal("✓ Assez de stock : oui", cautious.EnoughStockBadge!.Text);
    }

    [Theory]
    [InlineData("""[true, false]""")]
    [InlineData("""{ "cashSafe": "oui", "enoughStock": 1 }""")]
    [InlineData("\"texte\"")]
    [InlineData("null")]
    public void CandidateBadges_UnreadableShape_NoBadge(string candidates)
    {
        var response = Changed(json => json["scenarios"]![0]!["candidates"] = JToken.Parse(candidates));

        Assert.Null(response.scenarios[0].CashSafeBadge);
        Assert.Null(response.scenarios[0].EnoughStockBadge);
        Assert.Equal(2, response.scenarios.Count);
    }

    [Fact]
    public void Caveats_NewCodes_AreTranslated_WithoutDuplicates_OtherCodesLeftOut()
    {
        var response = Changed(json =>
        {
            json["caveats"] = new JArray("TAXES_ESTIMATED", "ESTIMATES", "UNKNOWN_COST", 12);
            json["scenarios"]![0]!["simulation"]!["caveats"] = new JArray("UNKNOWN_COST", "AVERAGE_MISSING_USED_PACE", "TAXES_EXCLUDED", "TARGET_EXCEEDS_STOCK");
        });

        var caveats = PrevProposalRules.Caveats(response);

        Assert.Equal(5, caveats.Count);
        Assert.Equal(PrevRules.CaveatText("TAXES_ESTIMATED"), caveats[0]);
        Assert.DoesNotContain(PrevRules.CaveatText("ESTIMATES"), caveats);
        Assert.All(caveats, caveat => Assert.NotEqual(PrevRules.CaveatText("INCONNU"), caveat));
    }

    [Fact]
    public void Caveats_UnexpectedShape_IsIgnored()
    {
        var response = Changed(json => json["caveats"] = new JObject { ["code"] = "TAXES_ESTIMATED" });

        Assert.Empty(PrevProposalRules.Caveats(response));
    }

    [Fact]
    public async Task Propose_WithCandidates_KeepsTheScenarios_BadgesOnTheCards_ShowsTheCaveats()
    {
        _service.Proposal = Changed(json =>
        {
            json["scenarios"]![0]!["candidates"] = JObject.Parse("""{ "cashSafe": false, "enoughStock": true }""");
            json["scenarios"]![1]!["simulation"]!["caveats"] = new JArray("TARGET_EXCEEDS_STOCK");
        });
        var vm = await ProposedAsync();

        Assert.Equal(["strong", "cautious"], vm.Scenarios.Select(scenario => scenario.key));
        Assert.Equal("! Trésorerie sûre : non", vm.Scenarios[0].CashSafeBadge?.Text);
        Assert.True(vm.HasCaveats);
        Assert.Equal([PrevRules.CaveatText("TARGET_EXCEEDS_STOCK")], vm.Caveats);

        // Le choix reste celui d'un scénario : ses entrées et son previewHash, rien des repères.
        await vm.ChooseCommand.ExecuteAsync(vm.Scenarios[0]);
        var body = Assert.Single(_service.ValidateBodies);
        Assert.Equal("hash-strong", (string?)body["previewHash"]);
        Assert.Null(body["candidates"]);
    }

    [Fact]
    public async Task Choose_PreviewChanged_KeepsTheBadges()
    {
        _service.Proposal = Changed(json => json["scenarios"]![0]!["candidates"] = JObject.Parse("""{ "cashSafe": true, "enoughStock": true }"""));
        var vm = await ProposedAsync();
        _service.ValidateExceptions.Enqueue(Refusal("PREVIEW_CHANGED", HttpStatusCode.Conflict,
            JObject.Parse("""{ "code": "PREVIEW_CHANGED", "simulation": { "from": "2026-12-03", "to": "2027-03-02", "months": [], "caveats": [], "previewHash": "hash-new" } }""")));

        await vm.ChooseCommand.ExecuteAsync(vm.Scenarios[0]);

        Assert.Equal("hash-new", vm.Scenarios[0].simulation!.previewHash);
        Assert.NotNull(vm.Scenarios[0].CashSafeBadge);
    }

    [Fact]
    public async Task Propose_WithoutCandidates_NoCaveatCard()
    {
        var vm = await ProposedAsync();

        Assert.Equal(2, vm.Scenarios.Count);
        Assert.False(vm.HasCaveats);
        var inputs = Assert.Single(_service.ProposeInputs)!;
        Assert.Equal((9, 9, (string?)null), (inputs.FromId, inputs.ToId, inputs.SalesMethod));
    }

    // --- PREV-CLAIR : étape 1, les périodes et la méthode des ventes ---

    [Fact]
    public async Task Load_ReadsThePeriods_PreChoosesTheCurrent_EndsFollowIt()
    {
        var vm = await LoadedAsync();

        Assert.Equal(1, _service.PeriodsCalls);
        Assert.Equal([9, 10, 11, 12, 13], vm.FromChoices.Select(period => period.id));
        Assert.Equal((9, 9), (vm.SelectedFrom!.id, vm.SelectedTo!.id));
        Assert.Equal([9, 10, 11, 12], vm.ToChoices.Select(period => period.id));
        Assert.Equal("Du 13/12/2026 au 28/02/2027 · 3 mois du calendrier", vm.RangeText);
        Assert.Equal("Déjà planifiée : Hiver 2026-2027 (plan v3)", vm.PlannedInRangeText);
        Assert.True(vm.CanPropose);
        Assert.Empty(_preparation.ShortcutCalls);
        Assert.Equal("Au choix du calcul", vm.SalesMethodLabels[0]);
    }

    [Fact]
    public async Task Load_AskedPeriod_IsPreChosen_WithoutTheShortcut()
    {
        var vm = await LoadedAsync(periodId: 10);

        Assert.Equal((10, 10), (vm.SelectedFrom!.id, vm.SelectedTo!.id));
        Assert.Equal([10, 11, 12, 13], vm.ToChoices.Select(period => period.id));
        Assert.Empty(_preparation.ShortcutCalls);
    }

    [Fact]
    public async Task Load_AskedPeriodNotInTheList_TheShortcutGivesTheRange()
    {
        _preparation.ShortcutResult = JsonConvert.DeserializeObject<PreparationShortcut>("""
            { "period": { "id": 8, "periodKey": "2026-Q4", "name": "Automne 2026", "from": "2026-09-01", "to": "2026-11-30" },
              "inputs": { "periods": { "fromId": 10, "toId": 11 } } }
            """)!;

        var vm = await LoadedAsync(periodId: 8);

        Assert.Equal([8], _preparation.ShortcutCalls);
        Assert.Equal((10, 11), (vm.SelectedFrom!.id, vm.SelectedTo!.id));
        Assert.False(vm.HasRangeProblem);
    }

    [Theory]
    [InlineData("PERIOD_CLOSED", HttpStatusCode.Conflict, "clôturée")]
    [InlineData("PERIOD_ENDED", HttpStatusCode.Conflict, "terminée")]
    [InlineData("PERIOD_NOT_FOUND", HttpStatusCode.NotFound, "n'existe plus")]
    public async Task Load_AskedPeriodRefusedByTheShortcut_ExplainsUnderTheChoice_KeepsTheCurrent(string code, HttpStatusCode status, string expected)
    {
        _preparation.ShortcutException = Refusal(code, status);

        var vm = await LoadedAsync(periodId: 8);

        Assert.Contains(expected, vm.RangeProblem);
        Assert.Equal((9, 9), (vm.SelectedFrom!.id, vm.SelectedTo!.id));
        Assert.Empty(_dialog.ShownErrors);
    }

    [Fact]
    public async Task ChangingTheStart_KeepsTheEndIfStillOffered_ElseBringsItBack()
    {
        var vm = await LoadedAsync();
        vm.SelectedTo = vm.ToChoices.Single(period => period.id == 11);

        vm.SelectedFrom = vm.FromChoices.Single(period => period.id == 10);
        Assert.Equal((10, 11), (vm.SelectedFrom!.id, vm.SelectedTo!.id));
        Assert.Equal([10, 11, 12, 13], vm.ToChoices.Select(period => period.id));

        vm.SelectedFrom = vm.FromChoices.Single(period => period.id == 12);
        Assert.Equal((12, 12), (vm.SelectedFrom!.id, vm.SelectedTo!.id));
        Assert.Equal("Du 01/09/2027 au 30/11/2027 · 3 mois du calendrier", vm.RangeText);
    }

    [Fact]
    public async Task Propose_SendsTheChosenRangeAndMethod_NeverMonths()
    {
        var vm = await LoadedAsync();
        vm.SelectedTo = vm.ToChoices.Single(period => period.id == 10);
        vm.SalesMethodIndex = 2;

        await vm.ProposeCommand.ExecuteAsync(null);

        var inputs = Assert.Single(_service.ProposeInputs)!;
        Assert.Equal((9, 10, "average"), (inputs.FromId, inputs.ToId, inputs.SalesMethod));
    }

    [Fact]
    public async Task ChangingTheRangeOrTheMethod_RemovesTheScenarios_NeverValidatesAnOldRange()
    {
        var vm = await ProposedAsync();
        Assert.True(vm.HasScenarios);

        vm.SelectedTo = vm.ToChoices.Single(period => period.id == 10);
        Assert.False(vm.HasScenarios);
        Assert.Empty(vm.Scenarios);

        await vm.ProposeCommand.ExecuteAsync(null);
        Assert.True(vm.HasScenarios);
        vm.SalesMethodIndex = 3;
        Assert.False(vm.HasScenarios);
    }

    [Theory]
    [InlineData("""{ "code": "VALIDATION_FAILED", "fields": { "periods": "NOT_CONSECUTIVE" } }""", "VALIDATION_FAILED", HttpStatusCode.UnprocessableEntity, "se suivre")]
    [InlineData("""{ "code": "VALIDATION_FAILED", "fields": { "periods": "TOO_LONG" } }""", "VALIDATION_FAILED", HttpStatusCode.UnprocessableEntity, "12 mois")]
    [InlineData("""{ "code": "PERIOD_ENDED" }""", "PERIOD_ENDED", HttpStatusCode.Conflict, "terminée")]
    public async Task Propose_PeriodRefusal_IsSaidUnderTheChoice_NoErrorWindow(string body, string code, HttpStatusCode status, string expected)
    {
        _service.ProposeExceptions.Enqueue(Refusal(code, status, JObject.Parse(body)));
        var vm = await LoadedAsync();

        await vm.ProposeCommand.ExecuteAsync(null);

        Assert.Contains(expected, vm.RangeProblem);
        Assert.Empty(_dialog.ShownInfos);
        Assert.Empty(_dialog.ShownErrors);
        Assert.False(vm.HasScenarios);

        await vm.ProposeCommand.ExecuteAsync(null);
        Assert.False(vm.HasRangeProblem);
    }

    [Fact]
    public async Task NoPeriodToPlan_SaysSo_AndNothingCanBeAsked()
    {
        _service.Periods = new PrevPlannable { periods = new() };
        var vm = await LoadedAsync();

        Assert.True(vm.ShowNoPeriods);
        Assert.False(vm.CanPropose);
        await vm.ProposeCommand.ExecuteAsync(null);
        Assert.Equal(0, _service.ProposeCalls);
    }

    [Fact]
    public async Task Load_Forbidden_ClosesTheScreenQuietly()
    {
        _service.PeriodsException = Refusal("FORBIDDEN", HttpStatusCode.Forbidden);
        var vm = await LoadedAsync();

        Assert.True(vm.IsClosed);
        Assert.False(vm.CanPropose);
        Assert.False(vm.ShowNoPeriods);
        Assert.Empty(_dialog.ShownErrors);
    }

    [Fact]
    public async Task Choose_TheConfirmation_SaysWhatThePlanTakesFromTheFollowedPlans()
    {
        _service.Proposal = Changed(json => json["scenarios"]![1]!["simulation"]!["replaces"] = JArray.Parse("""
            [ { "planId": 12, "version": 3, "scope": "periods", "takes": [ { "id": 10, "name": "Printemps 2027" } ],
                "keeps": [ { "id": 9, "name": "Hiver" }, { "id": 11, "name": "Été" } ] } ]
            """));
        var vm = await ProposedAsync();

        Assert.Equal("Ce plan reprend Printemps 2027 de la v3 ; la v3 reste suivie pour Hiver et Été.", vm.Scenarios[1].ReplacesText);
        await vm.ChooseCommand.ExecuteAsync(vm.Scenarios[1]);

        Assert.Contains("Ce plan reprend Printemps 2027 de la v3 ; la v3 reste suivie pour Hiver et Été.", _dialog.ConfirmCalls.Single().Message);
        Assert.Single(_service.ValidateBodies);
    }

    [Fact]
    public async Task Choose_PeriodClosedMeanwhile_IsExplained_NothingElse()
    {
        var vm = await ProposedAsync();
        _service.ValidateExceptions.Enqueue(Refusal("PERIOD_CLOSED", HttpStatusCode.Conflict));

        await vm.ChooseCommand.ExecuteAsync(vm.Scenarios[0]);

        Assert.Contains("clôturée", _dialog.ShownInfos.Single());
        Assert.Equal(0, _backCalls);
        Assert.Empty(_dialog.ShownErrors);
    }
}
