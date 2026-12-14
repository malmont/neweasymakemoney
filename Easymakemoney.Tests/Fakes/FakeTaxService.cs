using Easymakemoney.Models;
using Easymakemoney.Services;

namespace Easymakemoney.Tests.Fakes;

/// <summary>Faux service des impôts et taxes, pour les essais seulement.</summary>
public class FakeTaxService : ITaxService
{
    /// <summary>Réponses successives ; la dernière est répétée.</summary>
    public Queue<TaxesBoard> Boards { get; } = new();
    public TaxesBoard Board { get; set; } = new TaxesBoard().Prepare();
    public Exception? Error { get; set; }
    public int Calls { get; private set; }

    public Task<TaxesBoard> GetTaxesBoardAsync()
    {
        Calls++;
        if (Error != null)
            return Task.FromException<TaxesBoard>(Error);
        if (Boards.Count > 0)
            Board = Boards.Dequeue();
        return Task.FromResult(Board);
    }
}
