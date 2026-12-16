using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Easymakemoney.Models;
using Easymakemoney.Utilities;
using Newtonsoft.Json;
using Xunit;

namespace Easymakemoney.Tests.Utilities;

/// <summary>
/// Lot LISIBILITÉ F : un jour s'écrit « 13/12/2026 » sur tous les téléphones. Avec « {date:dd/MM/yyyy} », « / » est le séparateur de
/// la langue du téléphone : en fr-CA, le propriétaire lisait « validé le 13-12-2026 ».
/// </summary>
public class DayTextTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public DayTextTests() => CultureInfo.CurrentCulture = new CultureInfo("fr-CA");

    public void Dispose() => CultureInfo.CurrentCulture = _originalCulture;

    [Fact]
    public void FrCaPhone_TheTrapIsReal()
    {
        // Le piège : la même écriture donne des tirets en fr-CA.
        Assert.Equal("13-12-2026", $"{new DateTime(2026, 12, 13):dd/MM/yyyy}");
    }

    [Fact]
    public void FrCaPhone_DaysAreWrittenWithSlashes()
    {
        Assert.Equal("13/12/2026", FigureTexts.Day(new DateTime(2026, 12, 13)));
        Assert.Equal("14:05", FigureTexts.Time(new DateTime(2026, 12, 13, 14, 5, 0)));
        Assert.Equal("13/12/2026", PrevRules.Day("2026-12-13"));
    }

    [Fact]
    public void FrCaPhone_PlanHeader_ValidatedOnWithSlashes()
    {
        var plan = JsonConvert.DeserializeObject<PrevCurrentPlan>("""
            { "id": 2, "version": 2, "from": "2026-12-13", "to": "2027-05-31", "followed": true, "validatedAt": "2026-12-13T09:15:00-05:00" }
            """)!;

        Assert.Equal("Plan n° 2, validé le 13/12/2026", PrevPeriodRules.PlanTitle(plan));
        Assert.Equal("Du 13/12/2026 au 31/05/2027 · c'est le plan que l'appli suit en ce moment", PrevPeriodRules.PlanSubtitle(plan));
    }

    [Fact]
    public void FrCaPhone_LastDayOfThePlan_WithSlashes()
    {
        var (_, problems) = PrevRules.SpendBody(1000, "other", new DateTime(2027, 6, 2), new DateTime(2026, 12, 13), "2027-05-31");

        Assert.Equal("La date doit être au plus tard le 31/05/2027, fin du plan.", problems["date"]);
    }

    // --- Garde : aucune date écrite avec « / » non protégé (code et sélecteurs de date) ---

    private static string AppDirectory([CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "Easymakemoney"));

    [Fact]
    public void Guard_NoCultureDependentDayFormat_InCodeOrDatePickers()
    {
        var pattern = new Regex(@"dd/MM|MM/yyyy");
        var root = AppDirectory();
        var hits = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs") || f.EndsWith(".xaml"))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(f => File.ReadLines(f).Select((text, index) => (File: Path.GetRelativePath(root, f), Line: index + 1, Text: text)))
            .Where(l => !l.Text.TrimStart().StartsWith("//") && !l.Text.TrimStart().StartsWith("<!--"))
            .Where(l => pattern.IsMatch(l.Text))
            .Select(l => $"{l.File}:{l.Line}")
            .ToList();

        Assert.True(hits.Count == 0, "Date au format « dd/MM/yyyy » (tirets en fr-CA) : passez par FigureTexts.Day, ou Format=\"dd'/'MM'/'yyyy\" : "
            + string.Join(", ", hits));
    }
}
