using Easymakemoney.Models;
using Easymakemoney.Services;
using Newtonsoft.Json.Linq;

namespace Easymakemoney.Tests.Fakes;

public class FakePrevService : IPrevService
{
    public PrevTracking Tracking { get; set; } = new() { reason = "NO_PLAN", color = "none" };
    public PrevCurrentPlan? CurrentPlan { get; set; }
    public PrevSpendResult SpendResult { get; set; } = new();
    public PrevProposalResponse Proposal { get; set; } = new();
    public PrevPlanCreated Created { get; set; } = new() { plan = new PrevCurrentPlan { id = 1, version = 1 } };

    /// <summary>Réponses successives de la console ; la dernière est répétée.</summary>
    public Queue<ConsoleConversation> Conversations { get; } = new();

    public Exception? TrackingException { get; set; }
    public Queue<Exception> SpendExceptions { get; } = new();
    public Queue<Exception> ProposeExceptions { get; } = new();
    public Queue<Exception> ValidateExceptions { get; } = new();

    public int TrackingCalls { get; private set; }
    public int PlanCalls { get; private set; }
    public int ProposeCalls { get; private set; }
    public int ConversationCalls { get; private set; }
    public List<IReadOnlyDictionary<string, object>> SpendBodies { get; } = new();
    public List<JObject> ValidateBodies { get; } = new();

    private ConsoleConversation _lastConversation = new();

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

    public Task<PrevProposalResponse> ProposeAsync()
    {
        ProposeCalls++;
        if (ProposeExceptions.Count > 0)
            throw ProposeExceptions.Dequeue();
        return Task.FromResult(Proposal);
    }

    public Task<PrevPlanCreated> ValidatePlanAsync(JObject body)
    {
        ValidateBodies.Add(body);
        if (ValidateExceptions.Count > 0)
            throw ValidateExceptions.Dequeue();
        return Task.FromResult(Created);
    }

    public Task<ConsoleConversation> GetConversationAsync(int conversationId)
    {
        ConversationCalls++;
        if (Conversations.Count > 0)
            _lastConversation = Conversations.Dequeue();
        return Task.FromResult(_lastConversation);
    }
}
