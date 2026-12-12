using Easymakemoney.Models;
using Easymakemoney.Services;

namespace Easymakemoney.Tests.Fakes;

public class FakePreparationService : IPreparationService
{
    public List<int> ShortcutCalls { get; } = new();
    public PreparationShortcut ShortcutResult { get; set; } = new();
    public Exception? ShortcutException { get; set; }

    public Task<PreparationShortcut> GetShortcutAsync(int periodId)
    {
        ShortcutCalls.Add(periodId);
        if (ShortcutException != null)
            throw ShortcutException;
        return Task.FromResult(ShortcutResult);
    }
}
