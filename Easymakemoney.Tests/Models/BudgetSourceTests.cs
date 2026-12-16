using System.Globalization;
using Easymakemoney.Models.DashbordCollection;
using Easymakemoney.Utilities;
using Newtonsoft.Json;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>
/// Suite du lot LISIBILITÉ C (mobile) : le « Budget de la période » selon sa source (plan suivi, réglé par vous, aucun). Champs
/// du serveur pas encore en ligne : réponses simulées d'après le contrat relayé (15/12/2026). Textes mot pour mot avec le web
/// (gestion.json, branche budget-plan-w).
/// </summary>
[Collection("SiteCurrency")]
public sealed class BudgetSourceTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public BudgetSourceTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-CA");
        SiteCurrency.Reset();
        SiteCurrency.SetCurrency("CAD");
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    private static string Plain(string text) => text.Replace(' ', ' ').Replace(' ', ' ');

    /// <summary>Comme la démo : plan suivi de 2 623,19 $, 3 000 $ dépensés, aucun budget réglé à la main.</summary>
    public const string PlanOverJson = """
    {
      "generalBudget": 0, "usedBudget": 300000, "remainingBudget": -37681,
      "source": "plan", "budgetSet": true, "budget": 262319, "overAmount": 37681,
      "byCategory": {
        "purchases": { "planned": 262319, "spent": 300000, "remaining": -37681, "inBudget": true, "overAmount": 37681 },
        "trip": { "planned": 0, "spent": 0, "remaining": 0, "inBudget": true },
        "shipping": { "planned": 0, "spent": 4500, "remaining": -4500, "inBudget": true },
        "advertising": { "planned": 50000, "spent": 12000, "remaining": 38000, "inBudget": false },
        "other": { "planned": 10000, "spent": 2500, "remaining": 7500, "inBudget": true }
      }
    }
    """;

    public const string ManualJson = """
    { "generalBudget": 400000, "usedBudget": 300000, "remainingBudget": 100000, "source": "manual", "budgetSet": true, "budget": 400000 }
    """;

    public const string NoneJson = """
    { "generalBudget": 0, "usedBudget": 300000, "remainingBudget": -300000, "source": "none", "budgetSet": false, "budget": null }
    """;

    public const string OlderServerJson = """
    { "generalBudget": 500000, "usedBudget": 300000, "remainingBudget": 200000 }
    """;

    private static BudgetGeneral Read(string json) => JsonConvert.DeserializeObject<BudgetGeneral>(json)!;

    [Fact]
    public void Texts_AreTheWebOnes_WordForWord()
    {
        Assert.Equal("Budget de la période (selon votre plan)", FigureTexts.PeriodBudgetFromPlan);
        Assert.Equal("Budget de la période (réglé par vous)", FigureTexts.PeriodBudgetByYou);
        Assert.Equal("Remplacer le budget du plan", FigureTexts.ReplacePlanBudget);
        Assert.Equal("Le budget que vous réglez remplace celui du plan pour cette période.", FigureTexts.ReplacePlanBudgetHint);
        Assert.Equal("Revenir au budget du plan", FigureTexts.BackToPlanBudget);
        Assert.Equal("pas de budget prévu", FigureTexts.NoPlannedBudget);
        Assert.Equal("hors budget", FigureTexts.OffBudget);
    }

    [Fact]
    public void Plan_OverBudget_LikeTheDemo()
    {
        var bg = Read(PlanOverJson);

        Assert.True(bg.IsShown);
        Assert.True(bg.IsFromPlan);
        Assert.True(bg.HasSourceFigures);
        Assert.True(bg.IsOver);
        Assert.Equal("Budget de la période (selon votre plan)", bg.SourceTitle);
        Assert.Equal("2 623,19 $ · dépensé 3 000,00 $ · au-delà du plan de 376,81 $", Plain(bg.SummaryText));
    }

    [Fact]
    public void Plan_Posts_InTheWebOrder_WithTheirLines()
    {
        var posts = Read(PlanOverJson).Posts;

        Assert.Equal(new[] { "Achats de stock", "Voyages d'achat", "Port payé aux fournisseurs", "Publicité", "Autres frais" },
            posts.Select(p => p.Title));

        var purchases = posts[0];
        Assert.Equal("prévu 2 623,19 $ · dépensé 3 000,00 $", Plain(purchases.DetailText));
        Assert.Equal("au-delà du plan de 376,81 $", Plain(purchases.StatusText));
        Assert.True(purchases.IsOver);
        Assert.Equal(Color.FromArgb("#B45309"), purchases.StatusColor);
        Assert.False(purchases.IsOffBudget);

        var other = posts[4];
        Assert.Equal("prévu 100,00 $ · dépensé 25,00 $ · reste 75,00 $", Plain(other.LineText));
        Assert.False(other.IsOver);
        Assert.NotEqual(Color.FromArgb("#B45309"), other.StatusColor);
    }

    [Fact]
    public void Plan_PostWithNothingPlanned_SaysNoBudgetPlanned_NeverOver()
    {
        var posts = Read(PlanOverJson).Posts;

        var trip = posts[1];
        Assert.Equal("pas de budget prévu · dépensé 0,00 $", Plain(trip.LineText));
        Assert.False(trip.HasStatus);

        // Port dépensé sans budget prévu : pas « au-delà du plan », seulement « pas de budget prévu ».
        var shipping = posts[2];
        Assert.Equal("pas de budget prévu · dépensé 45,00 $", Plain(shipping.LineText));
        Assert.False(shipping.IsOver);
    }

    [Fact]
    public void Plan_Advertising_IsShown_OffBudget()
    {
        var advertising = Read(PlanOverJson).Posts[3];

        Assert.Equal("advertising", advertising.Key);
        Assert.True(advertising.IsOffBudget);
        Assert.Equal("hors budget", advertising.OffBudgetText);
        Assert.Equal("prévu 500,00 $ · dépensé 120,00 $ · reste 380,00 $", Plain(advertising.LineText));
    }

    [Fact]
    public void Plan_WithinBudget_SaysRemaining()
    {
        var bg = Read("""
            { "generalBudget": 0, "usedBudget": 200000, "remainingBudget": 62319, "source": "plan", "budgetSet": true, "budget": 262319,
              "byCategory": { "purchases": { "planned": 262319, "spent": 200000, "remaining": 62319, "inBudget": true, "overAmount": 0 } } }
            """);

        Assert.False(bg.IsOver);
        Assert.Equal("2 623,19 $ · dépensé 2 000,00 $ · reste 623,19 $", Plain(bg.SummaryText));
        Assert.Equal("reste 623,19 $", Plain(Assert.Single(bg.Posts).StatusText));
    }

    [Fact]
    public void Plan_UnexpectedByCategory_IsIgnored_DashboardStillReads()
    {
        var bg = Read("""
            { "generalBudget": 0, "usedBudget": 100, "remainingBudget": 0, "source": "plan", "budgetSet": true, "budget": 100,
              "byCategory": [1, 2] }
            """);
        Assert.Empty(bg.Posts);
        Assert.False(bg.HasPosts);

        var partial = Read("""
            { "usedBudget": 100, "source": "plan", "budget": 100,
              "byCategory": { "purchases": "oops", "unknown": { "planned": 5 }, "other": { "planned": 100, "spent": 100, "remaining": 0 } } }
            """);
        Assert.Equal("other", Assert.Single(partial.Posts).Key);
    }

    [Fact]
    public void Manual_SetByYou_SameSentence_NoPosts()
    {
        var bg = Read(ManualJson);

        Assert.True(bg.IsShown);
        Assert.True(bg.IsManual);
        Assert.Equal("Budget de la période (réglé par vous)", bg.SourceTitle);
        Assert.Equal("4 000,00 $ · dépensé 3 000,00 $ · reste 1 000,00 $", Plain(bg.SummaryText));
        Assert.Empty(bg.Posts);
    }

    [Fact]
    public void Manual_Over_SaysBeyondTheBudget()
    {
        var bg = Read("""{ "generalBudget": 200000, "usedBudget": 300000, "remainingBudget": -100000, "source": "manual", "budgetSet": true, "budget": 200000, "overAmount": 100000 }""");

        Assert.Equal("2 000,00 $ · dépensé 3 000,00 $ · au-delà du budget de 1 000,00 $", Plain(bg.SummaryText));
    }

    [Fact]
    public void None_NoFigures_BlockHidden()
    {
        var bg = Read(NoneJson);

        Assert.False(bg.IsShown);
        Assert.False(bg.HasSourceFigures);
        Assert.True(bg.HasSource);
        Assert.Empty(bg.Posts);

        // « none » seul suffit à cacher le bloc.
        Assert.False(Read("""{ "generalBudget": 0, "usedBudget": 0, "remainingBudget": 0, "source": "none" }""").IsShown);
    }

    [Fact]
    public void OlderServer_NoSource_AsBefore()
    {
        var bg = Read(OlderServerJson);

        Assert.True(bg.IsShown);
        Assert.False(bg.HasSource);
        Assert.False(bg.HasSourceFigures);
        Assert.Null(bg.Source);
        Assert.Empty(bg.Posts);

        // Une source inconnue se lit comme un serveur d'avant.
        Assert.False(Read("""{ "generalBudget": 1, "usedBudget": 0, "remainingBudget": 1, "source": "autre" }""").HasSource);
    }
}
