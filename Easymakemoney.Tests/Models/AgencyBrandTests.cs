using Easymakemoney.Models;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>
/// Marque de l'agence (AG-4b mobile). Formes et règles recopiées des essais de la gestion web (tests/espaceAdmin/brand.test.mjs,
/// eux-mêmes tirés d'AgencyBrandTest du serveur) : contextes, route publique, nom, logo, adresse, en-tête, entrée.
/// </summary>
public class AgencyBrandTests
{
    private const string Logo = "/api/site/brand/logo?v=3f9a1c0d2b4e";
    private const string Managed = """{"name":"Studio Nord","logoUrl":null,"supportEmail":"aide@studio-nord.example","relation":"managed"}""";

    private static AgencyContexts? Contexts(string json) => AgencyContexts.Parse(JToken.Parse(json));

    [Fact]
    public void Contextes_sans_marque_puis_marque_d_equipe()
    {
        Assert.Null(Contexts("""{"mode":"single","site":"demo","sites":[]}""")!.Brand);
        Assert.Null(Contexts("""{"mode":"single","site":"demo","sites":[],"brand":null}""")!.Brand);

        var brand = Contexts("""{"mode":"single","site":"demo","sites":[],"brand":""" + Managed + "}")!.Brand!;
        Assert.Equal("Studio Nord", brand.Name);
        Assert.Null(brand.LogoUrl);
        Assert.Equal("aide@studio-nord.example", brand.SupportEmail);
        Assert.Equal("managed", brand.Relation);

        var simple = AgencyBrand.Normalize(JToken.Parse("""{"name":"Studio Nord","logoUrl":"/api/site/brand/logo?v=3f9a1c0d2b4e"}"""))!;
        Assert.Equal(Logo, simple.LogoUrl);
        Assert.Null(simple.SupportEmail);
        Assert.Null(simple.Relation);
        Assert.Null(AgencyBrand.Normalize(JToken.Parse("""{"name":"Studio Nord","relation":"autre"}"""))!.Relation);
    }

    [Theory]
    [InlineData("{\"site\":\"demo\"}")]
    [InlineData("{\"mode\":\"inconnu\",\"site\":\"demo\"}")]
    [InlineData("[]")]
    [InlineData("null")]
    public void Contextes_illisibles_ou_mode_inconnu_sont_ignores(string json)
    {
        Assert.Null(Contexts(json));
    }

    [Fact]
    public void Nom_de_2_a_60_signes_sans_caractere_de_controle_espaces_resserres()
    {
        Assert.Equal("Studio Nord", AgencyBrand.BrandName("  Studio   Nord "));
        Assert.Null(AgencyBrand.BrandName("S"));
        Assert.Null(AgencyBrand.BrandName(new string('x', 61)));
        Assert.Equal(new string('x', 60), AgencyBrand.BrandName(new string('x', 60)));
        Assert.Null(AgencyBrand.BrandName("Studio\u0000Nord"));
        Assert.Null(AgencyBrand.BrandName("Studio\u200BNord"));
        Assert.Null(AgencyBrand.BrandName("Studio\u2028Nord"));
        Assert.Null(AgencyBrand.BrandName("   "));
        Assert.Null(AgencyBrand.Normalize(JToken.Parse("""{"name":"S"}""")));
        Assert.Null(AgencyBrand.Normalize(JToken.Parse("""{"name":42}""")));
        // Les signes hors du plan de base comptent pour un (comme le web).
        Assert.Equal("😀😀", AgencyBrand.BrandName("😀😀"));
    }

    [Theory]
    [InlineData("https://evil.example/logo.png")]
    [InlineData("//evil.example/x")]
    [InlineData("/api/site/brand/logo")]
    [InlineData("/api/site/brand/logo?v=a&x=1")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/api/site/brand/logo?v=a b")]
    [InlineData("/api/site/brand/logo?v=abc\n")]
    public void Logo_seulement_la_route_publique_avec_sa_version(string bad)
    {
        Assert.Null(AgencyBrand.LogoSrc(bad));
        Assert.Null(AgencyBrand.LogoRoute(bad));
    }

    [Fact]
    public void Logo_route_relative_a_l_api_de_l_application()
    {
        Assert.Equal(Logo, AgencyBrand.LogoSrc(Logo));
        Assert.Equal("site/brand/logo?v=3f9a1c0d2b4e", AgencyBrand.LogoRoute(Logo));
        Assert.Null(AgencyBrand.LogoRoute(null));
    }

    [Theory]
    [InlineData("aide@studio-nord.example?cc=x@y.z")]
    [InlineData("aide@x.example&body=1")]
    [InlineData("a,b@x.example")]
    [InlineData("aide @x.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("aide@x")]
    [InlineData("<a@x.example>")]
    public void Adresse_d_assistance_jamais_de_destinataire_sujet_ou_corps_ajoute(string bad)
    {
        Assert.Null(AgencyBrand.MailtoOf(bad));
        Assert.Null(AgencyBrand.SafeEmail(bad));
    }

    [Fact]
    public void Adresse_simple_donne_un_lien_mailto()
    {
        Assert.Equal("mailto:aide@studio-nord.example", AgencyBrand.MailtoOf("aide@studio-nord.example"));
        Assert.Null(AgencyBrand.MailtoOf(new string('a', 170) + "@x.example"));
        Assert.Null(AgencyBrand.MailtoOf(null));
    }

    [Fact]
    public void Route_publique_ni_adresse_ni_relation_meme_si_la_reponse_en_portait()
    {
        var brand = AgencyBrand.NormalizePublic(JToken.Parse("""{"brand":{"name":"Studio Nord","logoUrl":"/api/site/brand/logo?v=3f9a1c0d2b4e"}}"""))!;
        Assert.Equal("Studio Nord", brand.Name);
        Assert.Equal(Logo, brand.LogoUrl);

        var withEmail = AgencyBrand.NormalizePublic(JToken.Parse("{\"brand\":" + Managed + "}"))!;
        Assert.Null(withEmail.SupportEmail);
        Assert.Null(withEmail.Relation);

        Assert.Null(AgencyBrand.NormalizePublic(JToken.Parse("""{"brand":null}""")));
        Assert.Null(AgencyBrand.NormalizePublic(null));
    }

    [Fact]
    public void En_tete_ligne_pour_un_site_gere_pas_pour_le_site_d_attache_rien_en_entree_ni_sans_marque()
    {
        var managed = AgencyBrand.Normalize(JToken.Parse(Managed))!;
        var header = AgencyBrand.ForHeader(managed)!;
        Assert.Equal("Studio Nord", header.Name);
        Assert.Null(header.LogoUrl);
        Assert.Equal("mailto:aide@studio-nord.example", header.Mailto);
        Assert.True(header.Managed);

        var home = AgencyBrand.Normalize(JToken.Parse(Managed.Replace("managed", "home")))!;
        Assert.False(AgencyBrand.ForHeader(home)!.Managed);

        var noEmail = AgencyBrand.Normalize(JToken.Parse("""{"name":"Studio Nord","relation":"managed"}"""))!;
        Assert.Null(AgencyBrand.ForHeader(noEmail)!.Mailto);

        Assert.Null(AgencyBrand.ForHeader(managed, entry: true));
        Assert.Null(AgencyBrand.ForHeader((AgencyBrand?)null));
    }

    [Fact]
    public void En_tete_contextes_d_un_autre_site_comptent_comme_une_entree()
    {
        var ctx = Contexts("""{"mode":"agency","site":"mvtest","sites":[],"brand":""" + Managed + "}");
        Assert.NotNull(AgencyBrand.ForHeader(ctx, "mvtest"));
        Assert.NotNull(AgencyBrand.ForHeader(ctx, " MVTEST "));
        Assert.Null(AgencyBrand.ForHeader(ctx, "mvtest2"));
        Assert.Null(AgencyBrand.ForHeader(ctx, null));
        Assert.Null(AgencyBrand.ForHeader(Contexts("""{"mode":"single","sites":[],"brand":""" + Managed + "}"), "mvtest"));
        Assert.Null(AgencyBrand.ForHeader((AgencyContexts?)null, "mvtest"));
        Assert.Null(AgencyBrand.ForHeader(Contexts("""{"mode":"single","site":"mvtest","sites":[],"brand":null}"""), "mvtest"));
    }

    [Fact]
    public void Texte_de_la_ligne_recopie_du_web()
    {
        Assert.Equal("Site géré par", AgencyBrand.ManagedByLabel);
    }
}
