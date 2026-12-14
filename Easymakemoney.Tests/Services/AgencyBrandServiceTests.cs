using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Session;
using Easymakemoney.Models.Tenant;
using Easymakemoney.Services;
using Easymakemoney.Services.Theme;
using Easymakemoney.Tests.Fakes;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests.Services;

/// <summary>
/// Marque de l'agence (AG-4b mobile) : routes de la gestion web (core/contextsApi.js) et affichage en lecture seule
/// (en-tête, ligne « Site géré par », écran de connexion). Jamais d'écriture.
/// </summary>
public class AgencyBrandServiceTests
{
    private const string Logo = "/api/site/brand/logo?v=3f9a1c0d2b4e";
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2];

    private static (AgencyBrandService Service, TestHttpMessageHandler Handler, FakeHttpService Http, List<string> Clients) Build(
        Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new TestHttpMessageHandler(respond);
        var clients = new List<string>();
        var factory = new FakeHttpClientFactory(name =>
        {
            clients.Add(name);
            return new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("https://demo.example/api/") };
        });
        var http = new FakeHttpService();
        return (new AgencyBrandService(http, factory), handler, http, clients);
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private static HttpResponseMessage Bytes(byte[] body, string type = "image/png")
    {
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(type);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    // ---- Routes ----

    [Fact]
    public async Task Marque_publique_GET_site_brand_sans_compte_sans_adresse()
    {
        var (service, handler, http, clients) = Build(_ => Json(
            """{"brand":{"name":"Studio Nord","logoUrl":"/api/site/brand/logo?v=3f9a1c0d2b4e","supportEmail":"aide@studio-nord.example","relation":"managed"}}"""));

        var brand = await service.GetPublicBrandAsync();

        var request = Assert.Single(handler.SentRequests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://demo.example/api/site/brand", request.RequestUri!.ToString());
        Assert.Equal(["auth"], clients);
        Assert.Empty(http.RequestedUrls);
        Assert.Equal("Studio Nord", brand!.Name);
        Assert.Equal(Logo, brand.LogoUrl);
        Assert.Null(brand.SupportEmail);
        Assert.Null(brand.Relation);
    }

    [Fact]
    public async Task Marque_publique_null_ou_erreur()
    {
        var (service, _, _, _) = Build(_ => Json("""{"brand":null}"""));
        Assert.Null(await service.GetPublicBrandAsync());

        var (failing, _, _, _) = Build(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        await Assert.ThrowsAsync<HttpRequestException>(failing.GetPublicBrandAsync);
    }

    [Fact]
    public async Task Contextes_GET_me_contexts_appel_de_fond()
    {
        var (service, handler, http, _) = Build(_ => throw new InvalidOperationException("pas de réseau dans cet essai"));
        http.ResultToReturn = JObject.Parse("""{"mode":"single","site":"demo","sites":[],"brand":{"name":"Studio Nord","relation":"home"}}""");

        var contexts = await service.GetContextsAsync();

        Assert.Equal(["me/contexts"], http.RequestedWithoutRefresh);
        Assert.Empty(http.RequestedUrls);
        Assert.Empty(handler.SentRequests);
        Assert.Equal("demo", contexts!.Site);
        Assert.Equal("home", contexts.Brand!.Relation);
    }

    [Fact]
    public async Task Logo_route_publique_PNG_ou_JPEG()
    {
        var (service, handler, _, clients) = Build(_ => Bytes(Png));
        Assert.Equal(Png, await service.GetLogoAsync(Logo));
        Assert.Equal("https://demo.example/api/site/brand/logo?v=3f9a1c0d2b4e", Assert.Single(handler.SentRequests).RequestUri!.ToString());
        Assert.Equal(["auth"], clients);

        var (jpeg, _, _, _) = Build(_ => Bytes(Jpeg, "image/jpeg"));
        Assert.Equal(Jpeg, await jpeg.GetLogoAsync(Logo));
    }

    [Fact]
    public async Task Logo_en_echec_donne_null_et_le_nom_reste_seul()
    {
        var (gif, _, _, _) = Build(_ => Bytes([0x47, 0x49, 0x46, 0x38], "image/gif"));
        Assert.Null(await gif.GetLogoAsync(Logo));

        var (missing, _, _, _) = Build(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        Assert.Null(await missing.GetLogoAsync(Logo));

        var (tooBig, _, _, _) = Build(_ => Bytes([.. Png, .. new byte[AgencyBrandService.MaxLogoBytes]]));
        Assert.Null(await tooBig.GetLogoAsync(Logo));

        var (offline, _, _, _) = Build(_ => throw new HttpRequestException("hors connexion"));
        Assert.Null(await offline.GetLogoAsync(Logo));
    }

    [Fact]
    public async Task Logo_hors_de_la_route_publique_jamais_demande()
    {
        var (service, handler, _, _) = Build(_ => Bytes(Png));
        Assert.Null(await service.GetLogoAsync("https://evil.example/logo.png"));
        Assert.Empty(handler.SentRequests);
    }

    // ---- Affichage ----

    private static (AgencyBrandingService State, FakeAgencyBrandService Service, FakeTenantStore Tenant, FakeSessionService Session) State(
        bool connected = true)
    {
        var service = new FakeAgencyBrandService();
        var tenant = new FakeTenantStore { CurrentTenant = new TenantContext { Host = "demo.example", Code = "demo", Name = "Boutique Sud" } };
        var session = new FakeSessionService();
        if (connected)
        {
            session.Token = "jeton";
            session.CurrentUser = new UserInfo { Id = 7 };
        }
        var state = new AgencyBrandingService(service, tenant, session) { Dispatch = action => { action(); return Task.CompletedTask; } };
        return (state, service, tenant, session);
    }

    private static AgencyContexts Ctx(string site, string? brand) =>
        AgencyContexts.Parse(JToken.Parse("{\"mode\":\"single\",\"site\":\"" + site + "\",\"sites\":[],\"brand\":" + (brand ?? "null") + "}"))!;

    [Fact]
    public async Task Sans_marque_l_en_tete_reste_comme_avant()
    {
        var (state, service, _, _) = State();
        service.Contexts = Ctx("demo", null);

        await state.EnsureHeaderLoadedAsync();

        Assert.False(state.HasHeaderBrand);
        Assert.False(state.HasHeaderLogo);
        Assert.False(state.HasHeaderNameOnly);
        Assert.False(state.IsManaged);
        Assert.Null(state.SupportMailto);
        Assert.Empty(service.LogoRequests);
    }

    [Fact]
    public async Task Site_gere_nom_puis_logo_et_ligne_site_gere_par()
    {
        var (state, service, _, _) = State();
        service.Contexts = Ctx("demo", """{"name":"Studio Nord","logoUrl":"/api/site/brand/logo?v=3f9a1c0d2b4e","supportEmail":"aide@studio-nord.example","relation":"managed"}""");
        service.Logo = Png;

        await state.EnsureHeaderLoadedAsync();

        Assert.True(state.HasHeaderBrand);
        Assert.Equal("Studio Nord", state.HeaderName);
        Assert.True(state.HasHeaderLogo);
        Assert.False(state.HasHeaderNameOnly);
        Assert.True(state.IsManaged);
        Assert.Equal("Site géré par", state.ManagedByLabel);
        Assert.Equal(" · aide@studio-nord.example", state.ManagedBySuffix);
        Assert.Equal("mailto:aide@studio-nord.example", state.SupportMailto);
        Assert.Equal([Logo], service.LogoRequests);
    }

    [Fact]
    public async Task Logo_en_echec_le_nom_seul_site_d_attache_sans_ligne()
    {
        var (state, service, _, _) = State();
        service.Contexts = Ctx("demo", """{"name":"Studio Nord","logoUrl":"/api/site/brand/logo?v=3f9a1c0d2b4e","relation":"home"}""");
        service.Logo = null;

        await state.EnsureHeaderLoadedAsync();

        Assert.True(state.HasHeaderNameOnly);
        Assert.False(state.HasHeaderLogo);
        Assert.False(state.IsManaged);
        Assert.Equal(string.Empty, state.ManagedBySuffix);
        Assert.Null(state.SupportMailto);
    }

    [Fact]
    public async Task Entree_contextes_d_un_autre_site_rien_n_est_montre()
    {
        var (state, service, _, _) = State();
        service.Contexts = Ctx("autre", """{"name":"Studio Nord","relation":"managed"}""");

        await state.EnsureHeaderLoadedAsync();

        Assert.False(state.HasHeaderBrand);
        Assert.False(state.IsManaged);
    }

    [Fact]
    public async Task En_tete_lu_une_fois_par_site_et_efface_a_la_deconnexion()
    {
        var (state, service, _, session) = State();
        service.Contexts = Ctx("demo", """{"name":"Studio Nord","relation":"managed"}""");

        await state.EnsureHeaderLoadedAsync();
        await state.EnsureHeaderLoadedAsync();
        Assert.Equal(1, service.ContextsCalls);
        Assert.True(state.IsManaged);

        await session.ClearSessionAsync();
        await state.EnsureHeaderLoadedAsync();
        Assert.False(state.HasHeaderBrand);
        Assert.False(state.IsManaged);
        Assert.Equal(1, service.ContextsCalls);

        session.Token = "jeton";
        await state.EnsureHeaderLoadedAsync();
        Assert.Equal(2, service.ContextsCalls);
        Assert.True(state.HasHeaderBrand);
    }

    [Fact]
    public async Task Sans_session_aucune_lecture_des_contextes()
    {
        var (state, service, _, _) = State(connected: false);
        await state.EnsureHeaderLoadedAsync();
        Assert.Equal(0, service.ContextsCalls);
        Assert.False(state.HasHeaderBrand);
    }

    [Fact]
    public async Task Contextes_en_echec_en_tete_inchange_nouvel_essai_apres_le_delai()
    {
        var (state, service, _, _) = State();
        var now = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);
        state.Now = () => now;
        service.ContextsError = new HttpRequestException("hors connexion");

        await state.EnsureHeaderLoadedAsync();
        await state.EnsureHeaderLoadedAsync();
        Assert.Equal(1, service.ContextsCalls);
        Assert.False(state.HasHeaderBrand);

        service.ContextsError = null;
        service.Contexts = Ctx("demo", """{"name":"Studio Nord"}""");
        now += AgencyBrandingService.RetryDelay;
        await state.EnsureHeaderLoadedAsync();
        Assert.Equal(2, service.ContextsCalls);
        Assert.True(state.HasHeaderNameOnly);
    }

    [Fact]
    public async Task Connexion_marque_publique_logo_puis_autre_site()
    {
        var (state, service, tenant, _) = State(connected: false);
        service.PublicBrand = new AgencyBrand { Name = "Studio Nord", LogoUrl = Logo };
        service.Logo = Jpeg;

        await state.EnsureLoginLoadedAsync();
        Assert.True(state.HasLoginBrand);
        Assert.True(state.HasLoginLogo);
        Assert.Equal("Studio Nord", state.LoginName);

        await state.EnsureLoginLoadedAsync();
        Assert.Equal(1, service.PublicCalls);

        // Autre site : la marque du site précédent disparaît.
        tenant.CurrentTenant = new TenantContext { Host = "autre.example", Code = "autre", Name = "Autre" };
        service.PublicBrand = null;
        await state.EnsureLoginLoadedAsync();
        Assert.Equal(2, service.PublicCalls);
        Assert.False(state.HasLoginBrand);
        Assert.False(state.HasLoginLogo);
    }

    [Fact]
    public async Task Connexion_route_indisponible_l_ecran_reste_comme_avant()
    {
        var (state, service, _, _) = State(connected: false);
        service.PublicError = new HttpRequestException("404");

        await state.EnsureLoginLoadedAsync();
        Assert.False(state.HasLoginBrand);

        service.PublicError = null;
        service.PublicBrand = new AgencyBrand { Name = "Studio Nord" };
        await state.EnsureLoginLoadedAsync();
        Assert.Equal(2, service.PublicCalls);
        Assert.True(state.HasLoginNameOnly);
        Assert.Empty(service.LogoRequests);
    }

    [Fact]
    public async Task Logo_garde_en_memoire_pour_le_meme_site_et_la_meme_version()
    {
        var (state, service, _, session) = State();
        service.PublicBrand = new AgencyBrand { Name = "Studio Nord", LogoUrl = Logo };
        service.Contexts = Ctx("demo", """{"name":"Studio Nord","logoUrl":"/api/site/brand/logo?v=3f9a1c0d2b4e"}""");
        service.Logo = Png;

        await state.EnsureLoginLoadedAsync();
        await state.EnsureHeaderLoadedAsync();

        Assert.True(state.HasHeaderLogo);
        Assert.Single(service.LogoRequests);
    }
}

public class AgencyBrandBoundedReadTests
{
    [Fact]
    public async Task Lecture_bornee_refuse_un_corps_trop_lourd_meme_sans_longueur_annoncee()
    {
        var content = new StreamContent(new MemoryStream(new byte[AgencyBrandService.MaxLogoBytes + 1]));
        content.Headers.ContentLength = null;

        Assert.Null(await AgencyBrandService.ReadBoundedAsync(content, CancellationToken.None));
    }

    [Fact]
    public async Task Lecture_bornee_rend_un_corps_a_la_limite()
    {
        var content = new StreamContent(new MemoryStream(new byte[AgencyBrandService.MaxLogoBytes]));
        content.Headers.ContentLength = null;

        var bytes = await AgencyBrandService.ReadBoundedAsync(content, CancellationToken.None);

        Assert.NotNull(bytes);
        Assert.Equal(AgencyBrandService.MaxLogoBytes, bytes!.Length);
    }
}
