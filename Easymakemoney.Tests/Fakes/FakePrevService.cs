using Easymakemoney.Models;
using Easymakemoney.Services;

namespace Easymakemoney.Tests.Fakes;

public class FakePrevService : IPrevService
{
    public PrevTracking Tracking { get; set; } = new() { reason = "NO_PLAN", color = "none" };
    public PrevCurrentPlan? CurrentPlan { get; set; }
    public PrevSpendResult SpendResult { get; set; } = new();

    public Exception? TrackingException { get; set; }
    public Queue<Exception> SpendExceptions { get; } = new();

    public int TrackingCalls { get; private set; }
    public int PlanCalls { get; private set; }
    public List<IReadOnlyDictionary<string, object>> SpendBodies { get; } = new();

    public Task<PrevTracking> GetTrackingAsync()
    {
        TrackingCalls++;
        if (TrackingException != null)
            throw TrackingException;
        return Task.FromResult(Tracking);
    }

    public Task<PrevCurrentPlan?> GetCurrentPlanAsync()
    {
        PlanCalls++;
        return Task.FromResult(CurrentPlan);
    }

    public Task<PrevSpendResult> CheckSpendAsync(IReadOnlyDictionary<string, object> body)
    {
        SpendBodies.Add(body);
        if (SpendExceptions.Count > 0)
            throw SpendExceptions.Dequeue();
        return Task.FromResult(SpendResult);
    }
}
