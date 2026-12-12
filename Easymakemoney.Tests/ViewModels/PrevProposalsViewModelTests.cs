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

/// <summary>« Proposez-moi des budgets » (lot PREV-M) : trois scénarios, commentaire de l'IA, choix confirmé par le gérant.</summary>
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

    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private readonly FakePrevService _service = new();
    private readonly FakeDialogService _dialog = new();
    private readonly List<TimeSpan> _delays = new();
    private int _backCalls;

    public PrevProposalsViewModelTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
        SiteCurrency.Reset();
        SiteCurrency.SetCurrency("EUR");
        _service.Proposal = JsonConvert.DeserializeObject<PrevProposalResponse>(ProposalJson)!;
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

    private PrevProposalsViewModel Create() => new(_service, _dialog)
    {
        DelayAsync = (delay, _) => { _delays.Add(delay); return Task.CompletedTask; },
        GoBackAsync = () => { _backCalls++; return Task.CompletedTask; },
    };

    private async Task<PrevProposalsViewModel> ProposedAsync()
    {
        _service.Conversations.Enqueue(Conversation("done", "Le scénario prudent protège la trésorerie."));
        var vm = Create();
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
        var vm = Create();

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
        var vm = Create();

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
        var vm = Create();

        await vm.ProposeCommand.ExecuteAsync(null);
        await WaitForAsync(() => vm.HasCommentary);

        Assert.Contains("les chiffres restent valables", vm.CommentaryText);
        Assert.Equal(2, vm.Scenarios.Count);
    }

    [Fact]
    public async Task Commentary_StopsWhenTheScreenCloses()
    {
        var vm = new PrevProposalsViewModel(_service, _dialog)
        {
            DelayAsync = (delay, token) => Task.Delay(Timeout.InfiniteTimeSpan, token),
        };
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
        var vm = Create();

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
        var vm = Create();

        await vm.ProposeCommand.ExecuteAsync(null);

        Assert.Contains(expected, _dialog.ShownInfos.Single());
        Assert.False(vm.IsClosed);
        Assert.False(vm.HasScenarios);
    }

    [Fact]
    public async Task Propose_NoAnswer_IsUncertain_AndOnlyRetriedByHand()
    {
        _service.ProposeExceptions.Enqueue(ApiException.NoConnection());
        var vm = Create();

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
        var vm = Create();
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
        var gated = new PrevProposalsViewModel(_service, gate) { GoBackAsync = () => Task.CompletedTask };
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
        Assert.Equal("Proposer trois budgets (2 unités d'IA)", Create().ProposeButtonText);
    }

    private static string Plain(string text) => text.Replace('\u202F', ' ').Replace('\u00A0', ' ');

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
            await Task.Delay(10);
        Assert.True(condition());
    }

    private static string Candidate(string? key, string hash) =>
        $$"""
        {
          {{(key == null ? string.Empty : $"\"key\": \"{key}\",")}}
          "inputs": { "from": "2026-12-03", "months": 3, "purchases": 20000 },
          "simulation": { "from": "2026-12-03", "to": "2027-03-02", "months": [], "caveats": ["TARGET_EXCEEDS_STOCK"], "previewHash": "{{hash}}" }
        }
        """;

    private static PrevProposalResponse WithCandidates(Action<JObject> change)
    {
        var json = JObject.Parse(ProposalJson);
        change(json);
        return JsonConvert.DeserializeObject<PrevProposalResponse>(json.ToString())!;
    }

    [Fact]
    public void Candidates_Absent_NothingChanges()
    {
        var response = JsonConvert.DeserializeObject<PrevProposalResponse>(ProposalJson)!;

        Assert.Empty(PrevProposalRules.Candidates(response));
        Assert.Empty(PrevProposalRules.Caveats(response));
    }

    [Fact]
    public void Candidates_RootObject_AreReadInDisplayOrder_DatesKept()
    {
        var response = WithCandidates(json => json["candidates"] = JObject.Parse(
            $$"""{ "enoughStock": {{Candidate(null, "hash-stock")}}, "cashSafe": {{Candidate(null, "hash-cash")}}, "autre": {{Candidate(null, "x")}} }"""));

        var candidates = PrevProposalRules.Candidates(response);

        Assert.Equal(["cashSafe", "enoughStock"], candidates.Select(candidate => candidate.key));
        Assert.Equal(["Trésorerie sûre", "Assez de stock"], candidates.Select(candidate => candidate.Title));
        Assert.Contains("seuil", candidates[0].Description);
        Assert.Contains("+ 20 %", candidates[1].Description);
        Assert.All(candidates, candidate => Assert.True(candidate.CanChoose));
        Assert.Equal(JTokenType.String, candidates[0].inputs!["from"]!.Type);
        Assert.Equal("2026-12-03", (string?)candidates[0].inputs!["from"]);
    }

    [Fact]
    public void Candidates_RootArray_WithKeys_UnknownAndMalformedIgnored()
    {
        var response = WithCandidates(json => json["candidates"] = JArray.Parse(
            $$"""[ {{Candidate("cashSafe", "hash-cash")}}, {{Candidate("inconnu", "x")}}, {{Candidate(null, "sans-cle")}}, "texte", { "key": "enoughStock", "simulation": "illisible" } ]"""));

        var candidate = Assert.Single(PrevProposalRules.Candidates(response));

        Assert.Equal("cashSafe", candidate.key);
        Assert.Equal("hash-cash", candidate.simulation!.previewHash);
    }

    [Fact]
    public void Candidates_PerScenario_FirstFoundWins()
    {
        var response = WithCandidates(json =>
        {
            json["scenarios"]![0]!["candidates"] = JObject.Parse($$"""{ "cashSafe": {{Candidate(null, "hash-cash-1")}} }""");
            json["scenarios"]![1]!["candidates"] = JArray.Parse(
                $$"""[ {{Candidate("cashSafe", "hash-cash-2")}}, {{Candidate("enoughStock", "hash-stock")}} ]""");
        });

        var candidates = PrevProposalRules.Candidates(response);

        Assert.Equal(["hash-cash-1", "hash-stock"], candidates.Select(candidate => candidate.simulation!.previewHash));
    }

    [Fact]
    public void Caveats_NewCodes_AreTranslated_WithoutDuplicates_OtherCodesLeftOut()
    {
        var response = WithCandidates(json =>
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
        var response = WithCandidates(json => json["caveats"] = new JObject { ["code"] = "TAXES_ESTIMATED" });

        Assert.Empty(PrevProposalRules.Caveats(response));
    }

    [Fact]
    public async Task Propose_WithCandidates_ShowsThemAfterTheThree_AndTheyAreChosenLikeTheOthers()
    {
        _service.Proposal = WithCandidates(json => json["candidates"] = JObject.Parse(
            $$"""{ "cashSafe": {{Candidate(null, "hash-cash")}}, "enoughStock": {{Candidate(null, "hash-stock")}} }"""));
        var vm = await ProposedAsync();

        Assert.Equal(["strong", "cautious", "cashSafe", "enoughStock"], vm.Scenarios.Select(scenario => scenario.key));
        Assert.All(vm.Scenarios, scenario => Assert.Equal("EUR", scenario.Currency));
        Assert.True(vm.HasCaveats);
        Assert.Equal([PrevRules.CaveatText("TARGET_EXCEEDS_STOCK")], vm.Caveats);

        await vm.ChooseCommand.ExecuteAsync(vm.Scenarios[2]);

        Assert.Contains("Trésorerie sûre", _dialog.ConfirmCalls.Single().Message);
        var body = Assert.Single(_service.ValidateBodies);
        Assert.Equal("hash-cash", (string?)body["previewHash"]);
        Assert.Equal("2026-12-03", (string?)body["from"]);
    }

    [Fact]
    public async Task Propose_WithoutCandidates_NoCaveatCard()
    {
        var vm = await ProposedAsync();

        Assert.Equal(2, vm.Scenarios.Count);
        Assert.False(vm.HasCaveats);
        Assert.Null(Assert.Single(_service.ProposeInputs));
    }

    [Fact]
    public async Task Propose_WithTheShortcutInputs_SendsThem()
    {
        var inputs = new PrevProposalInputs { StartDate = "2027-01-01", Months = 3, SalesMethod = "average", RecommendedMethod = "average" };
        _service.Conversations.Enqueue(Conversation("done", "ok"));
        var vm = Create();
        vm.Inputs = inputs;

        await vm.ProposeCommand.ExecuteAsync(null);

        Assert.True(vm.HasInputs);
        Assert.Same(inputs, Assert.Single(_service.ProposeInputs));
    }
}
