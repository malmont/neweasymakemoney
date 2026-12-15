using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Easymakemoney.Converters;
using Easymakemoney.Models;
using Easymakemoney.Utilities;
using Newtonsoft.Json;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>
/// Lot LISIBILITÉ-D (mobile) : mêmes mots que la gestion web (gestion.json, branche lisib-d-w), un seul format de pourcentage
/// (« 44,4 % », espace insécable), et les champs optionnels du serveur (netGain) lus quand ils sont là, sans calcul local.
/// </summary>
[Collection("SiteCurrency")]
public class LisibiliteDTests : IDisposable
{
    private const string Nbsp = " ";
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public LisibiliteDTests()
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

    private static string Money(long cents) => SiteCurrency.FormatCents(cents, null, "CAD");

    // --- Textes partagés avec le web, mot pour mot ---

    [Fact]
    public void Texts_AreTheWebOnes_WordForWord()
    {
        Assert.Equal("Budget de la période", FigureTexts.PeriodBudget);
        Assert.Equal("Régler le budget de la période", FigureTexts.SetGeneralBudget);
        Assert.Equal("Ventes (hors taxes)", FigureTexts.Sales);
        Assert.Equal("Encaissé (taxes comprises)", FigureTexts.Received);
        Assert.Equal("Marge", FigureTexts.Margin);
        Assert.Equal("Port payé aux fournisseurs", FigureTexts.SupplierShipping);
        Assert.Equal("Port facturé aux clients", FigureTexts.CustomerShipping);
        Assert.Equal("Achats (commandes fournisseurs)", FigureTexts.SupplierOrders);
        Assert.Equal("Commandes clients", FigureTexts.CustomerOrders);
        Assert.Equal("Frais variables (hors loyer, salaires et autres frais fixes)", FigureTexts.VariableCosts);
        Assert.Equal("Stock au prix d'achat (argent immobilisé)", FigureTexts.StockCostTitle);
        Assert.Equal("Si tout est vendu : 5 400,00 $ de ventes", FigureTexts.IfAllSold("5 400,00 $"));
        Assert.Equal("Sur 100,00 $ vendus, il vous reste 44,40 $", FigureTexts.KeptPer100("100,00 $", "44,40 $"));
        Assert.Equal("Ventes nécessaires pour ne pas perdre d'argent", FigureTexts.BreakEven);
        Assert.Equal("Ce qui peut améliorer le résultat", FigureTexts.Levers);
        Assert.Equal("Masquer", FigureTexts.Dismiss);
        Assert.Equal("Gain net : +120,00 $", FigureTexts.NetGain("+120,00 $"));
        Assert.Equal("marge en plus − coût", FigureTexts.NetGainHint);
        Assert.Equal("Solde le plus bas prévu (14 prochains jours)", FigureTexts.LowestBalance(14));
        Assert.Equal("Solde le plus bas prévu (90 prochains jours)", FigureTexts.LowestBalance(90));
        Assert.Equal("Petit écart accepté entre votre banque et l'appli", FigureTexts.Tolerance);
        Assert.Equal("1 crédit IA", FigureTexts.AiCredits(1));
        Assert.Equal("2 crédits IA", FigureTexts.AiCredits(2));
    }

    // --- Pourcentages : format français, le seul de l'application ---

    [Theory]
    [InlineData(44.4, "0.#", "44,4")]
    [InlineData(44.44, "0.#", "44,4")]
    [InlineData(80, "0.#", "80")]
    [InlineData(9.975, "0.###", "9,975")]
    [InlineData(-8, "0", "-8")]
    public void Percent_IsFrench_WithANoBreakSpace(double value, string format, string number)
    {
        Assert.Equal(number + Nbsp + "%", FigureTexts.Percent(value, format));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    [InlineData("fr-CA")]
    public void Percent_IsFrench_WhateverThePhoneLanguage(string culture)
    {
        CultureInfo.CurrentCulture = new CultureInfo(culture);

        Assert.Equal("44,4" + Nbsp + "%", FigureTexts.Percent(44.4));
        Assert.Equal("44,4" + Nbsp + "%", new PercentageConverter().Convert(44.4, typeof(string), null, CultureInfo.CurrentCulture));
        Assert.Equal("15,2" + Nbsp + "% des ventes", new PeriodResult { result = new PeriodTotals { netRate = 15.2 } }.NetRateText);
    }

    [Fact]
    public void SignedPercent_UsesTheTypographicMinus()
    {
        Assert.Equal("+12,5" + Nbsp + "%", FigureTexts.SignedPercent(12.5));
        Assert.Equal("−8" + Nbsp + "%", FigureTexts.SignedPercent(-8));
        Assert.Equal("0" + Nbsp + "%", FigureTexts.SignedPercent(0));
    }

    // --- Au-delà du plan (reste de LISIBILITÉ-C) ---

    [Fact]
    public void PeriodBudgetAndTrip_OverrunIsBeyondThePlan()
    {
        var line = new PeriodBudgetLine { planned = 10000, actual = 13000, remaining = -3000, Currency = "CAD" };
        Assert.Equal($"Au-delà du plan de {Money(3000)}", line.RemainingText);

        var trip = new TripFollowUp { currency = "CAD", totals = new TripTotals { budget = 10000, spent = 12500, remaining = -2500 } };
        Assert.Equal($"Au-delà du budget de {Money(2500)}", trip.RemainingText);

        var budget = new PeriodBudget { globalBudget = 300000, currency = "CAD" };
        Assert.Equal($"Budget de la période : {Money(300000)}", budget.GlobalBudgetText);
    }

    // --- Statistiques : stock au prix d'achat en gros, « si tout est vendu » en petit ---

    [Fact]
    public void Stock_CostInBig_IfSoldInSmall()
    {
        var section = JsonConvert.DeserializeObject<StatsStockSection>(
            """{ "indicators": {}, "value": { "saleValue": 540000, "costValue": 240000 }, "lowCount": 3, "caveats": [] }""");

        var view = StatsSectionView.Stock(section, "CAD", false)!;

        Assert.True(view.HasStockCost);
        Assert.Equal(Money(240000), view.StockCostText);
        Assert.Equal($"Si tout est vendu : {Money(540000)} de ventes", view.StockIfSoldText);
        Assert.Equal(new[] { "Articles en stock bas" }, view.Rows.Select(r => r.Title));
    }

    [Fact]
    public void Stock_WithoutCost_KeepsTheSaleValueRow()
    {
        var section = JsonConvert.DeserializeObject<StatsStockSection>(
            """{ "indicators": {}, "value": { "saleValue": 540000, "costValue": null }, "caveats": [] }""");

        var view = StatsSectionView.Stock(section, "CAD", false)!;

        Assert.False(view.HasStockCost);
        Assert.False(view.HasStockIfSold);
        Assert.Equal(new[] { "Valeur de vente aujourd'hui" }, view.Rows.Select(r => r.Title));
    }

    // --- Année ---

    [Fact]
    public void Year_KeptPer100_BreakEvenInPlainWords()
    {
        var year = JsonConvert.DeserializeObject<YearStatistics>(
            """{ "currency": "CAD", "profitability": { "tauxMarque": 44.4, "breakEven": { "sales": 500000, "reached": false } } }""")!;

        Assert.Equal($"Sur {Money(10000)} vendus, il vous reste {Money(4440)}", year.KeptPer100Text);
        Assert.Equal("44,4" + Nbsp + "%", year.TauxMarqueText);
        Assert.Equal($"Ventes nécessaires pour ne pas perdre d'argent : {Money(500000)} sur l'exercice. Pas encore atteint.", year.BreakEvenText);

        var empty = JsonConvert.DeserializeObject<YearStatistics>("""{ "currency": "CAD" }""")!;
        Assert.False(empty.HasKeptPer100);
        Assert.Equal("Ventes nécessaires pour ne pas perdre d'argent : impossible à calculer sans marge positive.", empty.BreakEvenText);
    }

    // --- Publicité : gain net seulement quand le serveur le sert ---

    private const string CampaignJson = """
    {
        "campaign": { "id": 7, "name": "Hiver" }, "currency": "CAD",
        "group": { "campaignIds": [7], "amount": 10000, "shared": false },
        "window": { "from": "2026-11-01", "to": "2026-11-10", "days": 10, "complete": true },
        "reference": { "from": "2026-10-22", "to": "2026-10-31", "days": 10 },
        "scope": { "kind": "all", "productIds": [] },
        "uplift": { "revenue": 50000, "grossMargin": 18500 },
        "gainPerDollar": { "revenue": 5.0, "grossMargin": 1.85 }
        NETGAIN
    }
    """;

    private static CampaignProfitabilityReport Report(string netGain = "", int days = 10) =>
        new(JsonConvert.DeserializeObject<CampaignProfitability>(CampaignJson.Replace("NETGAIN", netGain).Replace("\"days\": 10, \"complete\"", $"\"days\": {days}, \"complete\""))!,
            CultureInfo.GetCultureInfo("fr-CA"));

    [Fact]
    public void Campaign_NetGainServed_IsShownInBig_WithItsHint()
    {
        var report = Report(""", "netGain": 8500""");

        Assert.True(report.HasNetGain);
        Assert.Equal($"Gain net : +{Money(8500)}", report.NetGainText);
        Assert.Equal("marge en plus − coût", report.NetGainHint);
        Assert.False(report.IsNetGainLoss);
        Assert.Equal(Money(185), report.GainText);

        var loss = Report(""", "netGain": -2000""");
        Assert.Equal($"Gain net : −{Money(2000)}", loss.NetGainText);
        Assert.True(loss.IsNetGainLoss);
    }

    [Fact]
    public void Campaign_WithoutNetGain_DisplayUnchanged()
    {
        foreach (var report in new[] { Report(), Report(""", "netGain": null"""), Report(""", "netGain": 100""", days: 0) })
        {
            Assert.False(report.HasNetGain);
            Assert.Equal(string.Empty, report.NetGainText);
        }
        Assert.Equal(Money(185), Report().GainText);
    }

    // --- Trésorerie et Ma journée ---

    [Fact]
    public void Treasury_ToleranceAndLowestBalance_InPlainWords()
    {
        var overview = JsonConvert.DeserializeObject<TreasuryOverview>("""{ "currency": "CAD", "reconciliation": { "tolerance": 250 } }""")!;

        Assert.Equal($"Petit écart accepté entre votre banque et l'appli : {Money(250)}", overview.ToleranceText);
    }

    // --- Gardes : les anciens mots ne reviennent pas ---

    private static string AppDirectory([CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "Easymakemoney"));

    /// <summary>Lignes de code et de XAML de l'application, sans les commentaires ni bin/obj.</summary>
    private static IEnumerable<(string File, int Line, string Text)> SourceLines()
    {
        var root = AppDirectory();
        foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(".cs") || f.EndsWith(".xaml"))
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                                 && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
        {
            var number = 0;
            foreach (var line in File.ReadLines(file))
            {
                number++;
                var trimmed = line.TrimStart();
                if (trimmed.StartsWith("//") || trimmed.StartsWith("*") || trimmed.StartsWith("<!--"))
                    continue;
                yield return (Path.GetRelativePath(root, file), number, line);
            }
        }
    }

    [Fact]
    public void Guard_DepasseDe_NeverComesBack()
    {
        var hits = SourceLines().Where(l => l.Text.Contains("Dépassé de")).Select(l => $"{l.File}:{l.Line}").ToList();
        Assert.True(hits.Count == 0, "« Dépassé de » est revenu : " + string.Join(", ", hits));
    }

    [Fact]
    public void Guard_PercentsGoThroughFigureTexts_NeverWithADecimalPoint()
    {
        var patterns = new[]
        {
            new Regex(@"\d\.\d+\s?%"),          // « 44.4% » écrit en dur
            new Regex(@"\}\s?%"),               // {valeur}% ou {valeur} % dans une chaîne interpolée
            new Regex(@"\+\s*""\s?%"""),        // … + " %"
            new Regex(@"StringFormat='[^']*\{0[^}]*\}\s?%"), // StringFormat='{0} %' en XAML
        };
        var hits = SourceLines()
            .Where(l => !l.File.EndsWith("FigureTexts.cs"))
            .Where(l => patterns.Any(p => p.IsMatch(l.Text)))
            .Select(l => $"{l.File}:{l.Line}")
            .ToList();
        Assert.True(hits.Count == 0, "Pourcentage formaté hors de FigureTexts.Percent : " + string.Join(", ", hits));
    }

    [Theory]
    [InlineData("Budget général")]
    [InlineData("Budget global")]
    [InlineData("Marge brute")]
    [InlineData("unité IA")]
    [InlineData("unités IA")]
    [InlineData("unité d'IA")]
    [InlineData("unités d'IA")]
    [InlineData("Point bas")]
    [InlineData("Écart toléré")]
    [InlineData("Text=\"Écarter\"")]
    [InlineData("Chiffre d’affaires")]
    [InlineData("Chiffre d'affaires")]
    [InlineData("Port d'achat")]
    [InlineData("Total des frais\"")]
    public void Guard_OldWords_AreGoneFromTheScreens(string word)
    {
        var hits = SourceLines()
            .Where(l => l.Text.Contains('"') && l.Text.Contains(word, StringComparison.Ordinal))
            .Where(l => !l.Text.Contains("Debug.WriteLine"))
            .Select(l => $"{l.File}:{l.Line}")
            .ToList();
        Assert.True(hits.Count == 0, $"« {word} » est revenu : " + string.Join(", ", hits));
    }

    [Fact]
    public void Guard_TheServer_IsNeverNamedOnScreen()
    {
        var hits = SourceLines()
            .Where(l => Regex.IsMatch(l.Text, @"""[^""]*\b(le|du|au) serveur\b[^""]*"""))
            .Where(l => !l.Text.Contains("Debug.WriteLine"))
            .Select(l => $"{l.File}:{l.Line}")
            .ToList();
        Assert.True(hits.Count == 0, "« serveur » dans un texte visible : " + string.Join(", ", hits));
    }
}
