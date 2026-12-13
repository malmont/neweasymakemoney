using Easymakemoney.Models;
using Easymakemoney.Services;

namespace Easymakemoney.Tests.Fakes;

/// <summary>Trésorerie factice : chaque lecture rend son propre objet ; BankSummaryError fait échouer la lecture des relevés.</summary>
public class FakeTreasuryService : ITreasuryService
{
    public TreasuryOverview Overview { get; set; } = new() { currency = "CAD" };
    public BankReconciliationSummary BankSummary { get; set; } = new();
    public Exception? BankSummaryError { get; set; }
    public int BankSummaryCalls { get; private set; }

    public Task<TreasuryOverview> GetOverviewAsync(int days = 90) => Task.FromResult(Overview);
    public Task<List<TreasuryBalance>> GetBalancesAsync(int limit = 10) => Task.FromResult(new List<TreasuryBalance>());
    public Task<Reconciliation?> AddBalanceAsync(DateTime date, long amountCents, string? note) => Task.FromResult<Reconciliation?>(null);
    public Task<ReconciliationList> GetReconciliationsAsync(int limit = 10) => Task.FromResult(new ReconciliationList());
    public Task DecideGapAsync(int balanceId, string decision, string? note) => Task.CompletedTask;
    public Task DeleteBalanceAsync(int balanceId) => Task.CompletedTask;
    public Task UpdateBalanceAsync(int balanceId, long amountCents, string? note) => Task.CompletedTask;

    public Task<BankReconciliationSummary> GetBankReconciliationSummaryAsync()
    {
        BankSummaryCalls++;
        return BankSummaryError != null ? Task.FromException<BankReconciliationSummary>(BankSummaryError) : Task.FromResult(BankSummary);
    }

    public Task<List<TreasuryMovement>> GetMovementsAsync() => Task.FromResult(new List<TreasuryMovement>());
    public Task AddMovementAsync(TreasuryMovementRequest request) => Task.CompletedTask;
    public Task DeleteMovementAsync(int movementId) => Task.CompletedTask;
    public Task UpdateSettingsAsync(long? threshold, bool? includeEstimatedSales, long? tolerance = null) => Task.CompletedTask;
    public Task<FixedCostList> GetFixedCostsAsync(bool all) => Task.FromResult(new FixedCostList());
}
