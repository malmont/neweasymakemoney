using System.Globalization;
using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Api;
using Easymakemoney.Services;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Lists;
using Newtonsoft.Json;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>Compteurs du rapprochement des relevés bancaires (GET gestion/tresorerie/releves/rapprochement).</summary>
[Collection("SiteCurrency")]
public class BankReconciliationSummaryTests : IDisposable
{
    // Exemple réel du serveur.
    private const string Json = """
    {"currency":"CAD","statements":{"count":3,"firstPeriodStart":"2026-09-01","lastPeriodEnd":"2026-11-30","lastConfirmedAt":"2026-12-02T09:14:00+00:00"},"lines":{"matched":41,"noDocument":6,"suggested":4,"unknown":9,"targetGone":1,"stripePayouts":5},"toProcess":{"count":14,"inCents":125000,"outCents":342050,"over30Days":2,"oldestDate":"2026-10-03"},"safeProposals":3,"caveats":[]}
    """;

    private const string EmptyJson = """
    {"currency":"CAD","statements":{"count":0,"firstPeriodStart":null,"lastPeriodEnd":null,"lastConfirmedAt":null},"lines":{"matched":0,"noDocument":0,"suggested":0,"unknown":0,"targetGone":0,"stripePayouts":0},"toProcess":{"count":0,"inCents":0,"outCents":0,"over30Days":0,"oldestDate":null},"safeProposals":0,"caveats":[]}
    """;

    private const string TooManyLinesJson = """
    {"currency":"CAD","statements":{"count":40,"firstPeriodStart":"2023-01-01","lastPeriodEnd":"2026-11-30","lastConfirmedAt":null},"lines":{"matched":null,"noDocument":12,"suggested":null,"unknown":null,"targetGone":null,"stripePayouts":0},"toProcess":{"count":7,"inCents":0,"outCents":15000,"over30Days":0,"oldestDate":"2026-11-20"},"safeProposals":null,"caveats":["TOO_MANY_LINES"]}
    """;

    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public BankReconciliationSummaryTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-CA");
        SiteCurrency.Reset();
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    private static BankReconciliationSummary Read(string json) => JsonConvert.DeserializeObject<BankReconciliationSummary>(json)!;

    [Fact]
    public void RealExample_IsReadWithAllCountersAndDates()
    {
        var summary = Read(Json);

        Assert.Equal("CAD", summary.currency);
        Assert.Equal(3, summary.statements.count);
        Assert.Equal("2026-09-01", summary.statements.firstPeriodStart);
        Assert.Equal("2026-11-30", summary.statements.lastPeriodEnd);
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 9, 14, 0, TimeSpan.Zero), summary.statements.lastConfirmedAt);
        Assert.Equal(41, summary.lines.matched);
        Assert.Equal(6, summary.lines.noDocument);
        Assert.Equal(4, summary.lines.suggested);
        Assert.Equal(9, summary.lines.unknown);
        Assert.Equal(1, summary.lines.targetGone);
        Assert.Equal(5, summary.lines.stripePayouts);
        Assert.Equal(14, summary.toProcess.count);
        Assert.Equal(125000, summary.toProcess.inCents);
        Assert.Equal(342050, summary.toProcess.outCents);
        Assert.Equal(2, summary.toProcess.over30Days);
        Assert.Equal("2026-10-03", summary.toProcess.oldestDate);
        Assert.Equal(3, summary.safeProposals);
        Assert.Empty(summary.caveats);
        Assert.False(summary.HasTooManyLines);
    }

    [Fact]
    public void RealExample_Texts()
    {
        var summary = Read(Json);

        Assert.True(summary.HasStatements);
        Assert.False(summary.HasNoStatements);
        Assert.Equal("Relevés du 01/09/2026 au 30/11/2026 (3 relevés)", summary.PeriodText);
        Assert.Equal("À traiter : 14 opérations", summary.ToProcessText);
        Assert.True(summary.HasToProcessMoves);
        Assert.StartsWith("Entrées +", summary.ToProcessMovesText);
        Assert.Contains("250,00", summary.ToProcessMovesText);
        Assert.Contains("sorties −", summary.ToProcessMovesText);
        Assert.Contains("420,50", summary.ToProcessMovesText);
        Assert.True(summary.HasOverdue);
        Assert.Equal("dont 2 depuis plus de 30 jours (la plus ancienne du 03/10/2026)", summary.OverdueText);
        Assert.True(summary.HasSafeProposals);
        Assert.Equal("3 propositions sûres peuvent être confirmées en un geste dans la gestion web.", summary.SafeProposalsText);

        Assert.Equal(
            new[] { "Rapprochées 41", "Sans pièce 6", "Propositions à vérifier 4", "Inconnues 9", "Pièce disparue 1", "Virements Stripe à part 5" },
            summary.Counters.Select(counter => $"{counter.Label} {counter.ValueText}"));
    }

    [Fact]
    public void ZeroCounters_AreHidden_ExceptMatched()
    {
        var summary = Read(Json);
        summary.lines = new BankLinesInfo { matched = 0, noDocument = 0, suggested = 2, unknown = 0, targetGone = 0, stripePayouts = 0 };

        Assert.Equal(new[] { "Rapprochées", "Propositions à vérifier" }, summary.Counters.Select(counter => counter.Label));
    }

    [Fact]
    public void WithoutStatements_ShowsTheEmptyMessage_AndNoCounter()
    {
        var summary = Read(EmptyJson);

        Assert.False(summary.HasStatements);
        Assert.True(summary.HasNoStatements);
        Assert.Equal("Aucun relevé importé pour l'instant. Importez vos relevés depuis la gestion web.", BankReconciliationSummary.EmptyText);
        Assert.Null(summary.statements.lastPeriodEnd);
        Assert.Null(summary.statements.lastConfirmedAt);
        Assert.Empty(summary.Counters);
        Assert.Equal(string.Empty, summary.PeriodText);
        Assert.False(summary.HasOverdue);
        Assert.False(summary.HasSafeProposals);
        Assert.Equal(string.Empty, summary.SafeProposalsText);
        Assert.Equal("none", summary.Level);
        Assert.Equal("#64748B", summary.DotColor);
        Assert.Equal("Aucun relevé", summary.StatusText);
    }

    [Fact]
    public void TooManyLines_HidesNullCounters_AndSaysSo()
    {
        var summary = Read(TooManyLinesJson);

        Assert.True(summary.HasTooManyLines);
        Assert.Null(summary.safeProposals);
        Assert.Null(summary.lines.matched);
        Assert.False(summary.HasSafeProposals);
        Assert.Equal(string.Empty, summary.SafeProposalsText);
        Assert.Equal(new[] { "Sans pièce" }, summary.Counters.Select(counter => counter.Label));
        Assert.Equal("Trop d'opérations pour tout compter ici : voyez le détail dans la gestion web.", BankReconciliationSummary.TooManyLinesText);
        Assert.Equal("À traiter : 7 opérations", summary.ToProcessText);
    }

    [Fact]
    public void SafeProposals_SingularAndZero()
    {
        var summary = Read(Json);

        summary.safeProposals = 1;
        Assert.Equal("1 proposition sûre peut être confirmée en un geste dans la gestion web.", summary.SafeProposalsText);

        summary.safeProposals = 0;
        Assert.False(summary.HasSafeProposals);
        Assert.Equal(string.Empty, summary.SafeProposalsText);
    }

    [Fact]
    public void PeriodText_WithOnlyTheLastEnd_AndOneStatement()
    {
        var summary = Read(Json);
        summary.statements = new BankStatementsInfo { count = 1, lastPeriodEnd = "2026-11-30" };

        Assert.Equal("Dernier relevé : jusqu'au 30/11/2026 (1 relevé)", summary.PeriodText);
    }

    [Theory]
    [InlineData(3, 0, 0, "ok", "#047857", "À jour")]
    [InlineData(3, 5, 0, "warning", "#B45309", "Opérations à traiter")]
    [InlineData(3, 5, 1, "late", "#B91C1C", "Opérations en retard")]
    [InlineData(0, 0, 0, "none", "#64748B", "Aucun relevé")]
    public void Dot_GreenWhenNothingToProcess_OrangeWhenToProcess_RedWhenOver30Days(int statements, int toProcess, int over30, string level, string color, string status)
    {
        var summary = new BankReconciliationSummary
        {
            statements = new BankStatementsInfo { count = statements },
            toProcess = new BankToProcessInfo { count = toProcess, over30Days = over30 },
        };

        Assert.Equal(level, summary.Level);
        Assert.Equal(color, summary.DotColor);
        Assert.Equal(status, summary.StatusText);
    }

    [Fact]
    public void NothingToProcess_HidesMovesAndOverdue()
    {
        var summary = new BankReconciliationSummary { statements = new BankStatementsInfo { count = 2 } };

        Assert.Equal("À traiter : aucune opération", summary.ToProcessText);
        Assert.False(summary.HasToProcessMoves);
        Assert.False(summary.HasOverdue);
        Assert.Equal(string.Empty, summary.OverdueText);
    }

    [Fact]
    public async Task Service_UsesTheContractRoute()
    {
        var fakeHttp = new FakeHttpService { ResultToReturn = Read(Json) };
        var service = new TreasuryService(fakeHttp);

        var summary = await service.GetBankReconciliationSummaryAsync();

        Assert.Equal("gestion/tresorerie/releves/rapprochement", Assert.Single(fakeHttp.RequestedUrls));
        Assert.Equal(14, summary.toProcess.count);
    }

    [Fact]
    public async Task ViewModel_ShowsTheCard()
    {
        var treasury = new FakeTreasuryService { BankSummary = Read(Json) };
        var dialogs = new FakeDialogService();
        var vm = new TreasuryViewModel(treasury, dialogs);

        await vm.LoadAsync();

        Assert.True(vm.HasBankSummary);
        Assert.Equal(14, vm.BankSummary!.toProcess.count);
        Assert.Empty(dialogs.ShownErrors);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task ViewModel_ModeForbidden_HidesTheCard_WithoutError()
    {
        var treasury = new FakeTreasuryService
        {
            BankSummaryError = new ApiException(new ApiError { Code = "MODE_FORBIDDEN", Message = "Lecture seule." }, HttpStatusCode.Forbidden),
        };
        var dialogs = new FakeDialogService();
        var vm = new TreasuryViewModel(treasury, dialogs);

        await vm.LoadAsync();

        Assert.Equal(1, treasury.BankSummaryCalls);
        Assert.False(vm.HasBankSummary);
        Assert.Null(vm.BankSummary);
        Assert.Empty(dialogs.ShownErrors);
        // Le reste de la page se charge quand même.
        Assert.True(vm.HasOverview);
    }

    [Fact]
    public void Forbidden_HidesTheCard_OtherErrorsAreNotRefusals()
    {
        Assert.True(BankReconciliationSummary.HidesCard(new ApiException(new ApiError { Code = "MODE_FORBIDDEN" }, HttpStatusCode.Forbidden)));
        Assert.False(BankReconciliationSummary.HidesCard(new ApiException(new ApiError { Code = "InternalServerError" }, HttpStatusCode.InternalServerError)));
        Assert.False(BankReconciliationSummary.HidesCard(new InvalidOperationException()));
    }
}
