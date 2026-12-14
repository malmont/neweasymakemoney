using Easymakemoney.Models;
using Easymakemoney.Services;

namespace Easymakemoney.Tests.Fakes;

/// <summary>Faux service de la marque de l'agence, pour les essais seulement.</summary>
public class FakeAgencyBrandService : IAgencyBrandService
{
    public AgencyBrand? PublicBrand { get; set; }
    public Exception? PublicError { get; set; }
    public int PublicCalls { get; private set; }

    public AgencyContexts? Contexts { get; set; }
    public Exception? ContextsError { get; set; }
    public int ContextsCalls { get; private set; }

    public byte[]? Logo { get; set; }
    public List<string> LogoRequests { get; } = new();

    public Task<AgencyBrand?> GetPublicBrandAsync()
    {
        PublicCalls++;
        return PublicError != null ? Task.FromException<AgencyBrand?>(PublicError) : Task.FromResult(PublicBrand);
    }

    public Task<AgencyContexts?> GetContextsAsync()
    {
        ContextsCalls++;
        return ContextsError != null ? Task.FromException<AgencyContexts?>(ContextsError) : Task.FromResult(Contexts);
    }

    public Task<byte[]?> GetLogoAsync(string logoUrl)
    {
        LogoRequests.Add(logoUrl);
        return Task.FromResult(Logo);
    }
}
