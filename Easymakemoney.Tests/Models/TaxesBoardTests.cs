using System.Globalization;
using Easymakemoney.Models;
using Easymakemoney.Services;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Utilities;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>
/// Impôts et taxes (FIS-5b mobile) : GET gestion/taux/impots-et-taxes. Réponses recopiées des essais de la gestion web
/// (tests/gestion/fis5b.test.mjs, eux-mêmes tirés de CorporateTaxEstimateTest du serveur) : Floride c_corp, Québec (taux réduit),
/// formes personnelles, sans profil, tableau sans total.
/// </summary>
[Collection("SiteCurrency")]
public class TaxesBoardTests : IDisposable
{
    private const string Exercise = """{"which":"current","startYear":2026,"label":"2026","from":"2026-01-01","to":"2026-12-31","status":"in_progress","rateDate":"2026-01-01"}""";

    private static string Range(string to, long taxable, long tax) =>
        "{\"from\":\"2026-01-01\",\"to\":\"" + to + "\",\"base\":{\"result\":" + (taxable + 40000) + ",\"financialCharges\":-20000,\"operatingAids\":10000,"
        + "\"netAfterCharges\":" + (taxable + 30000) + ",\"teamPayrollAdjustment\":0,\"payrollEmployer\":-30000,\"taxableEstimate\":" + taxable + "},"
        + "\"loss\":false,\"taxCents\":" + tax + ","
        + "\"lines\":[{\"code\":\"us_corporate_tax\",\"label\":\"us_corporate_tax\",\"tier\":\"general\",\"region\":null,\"baseType\":\"total\",\"ratePpm\":210000,"
        + "\"source\":\"platform\",\"stale\":false,\"taxableCents\":" + taxable + ",\"amountCents\":" + (taxable * 21 / 100) + "}],"
        + "\"payroll\":{\"employerCents\":30000,\"notComputed\":[],\"approximate\":true,\"notice\":\"ESTIMATE_NOT_PAYROLL\"}}";

    // Floride, c_corp : estimé, échéance connue.
    private static readonly string Florida = $$"""
        {"notice":"ESTIMATE","exercise":{{Exercise}},"currency":"USD","legalForm":"c_corp","country":"US","region":"FL","available":true,
         "reducedRate":{"exists":false,"confirmed":false,"applied":false},
         "toDate":{{Range("2026-12-14", 8000000, 1845000)}},
         "projected":{{Range("2026-12-31", 9000000, 2110000)}},
         "projectionMethod":"average",
         "due":{"date":"2027-04-15","rule":"US_15TH_DAY_4TH_MONTH","approximate":true},
         "notComputed":[],"approximate":true,"stale":false,
         "mentions":["Taux approximatif, à faire valider par un professionnel"],
         "caveats":[{"code":"ESTIMATE_NOT_TAX_ADVICE","text":"Une estimation, pas un avis fiscal."},{"code":"INSTALLMENTS_LATER","text":"Les acomptes viendront plus tard."}]}
        """;

    // Forme personnelle (LLC) : 200, sans chiffre.
    private const string Personal = """
        {"notice":"ESTIMATE","exercise":{"label":"2026"},"currency":"USD","legalForm":"llc","country":"US","region":"FL","available":false,
         "reason":"NOT_ESTIMATED_PERSONAL_TAX","message":"Non estimé : avec cette forme juridique, le bénéfice est imposé chez vous, personnellement"}
        """;

    private static string Board(string corporate, string items) => $$"""
        {"notice":"ESTIMATE","exercise":{{Exercise}},"currency":"USD","items":{{items}},"corporateTax":{{corporate}},"salesTaxes":null,
         "caveats":[{"code":"NO_GRAND_TOTAL","text":"Pas de total."},{"code":"ESTIMATE_NOT_TAX_ADVICE","text":"Une estimation, pas un avis fiscal."}]}
        """;

    private const string FloridaItems = """
        [{"kind":"corporate_tax","available":true,"toDateCents":1845000,"projectedCents":2110000,"dueOn":"2027-04-15"},
         {"kind":"payroll_employer","notice":"ESTIMATE_NOT_PAYROLL","available":false,"reason":"CURRENCY_MISMATCH"},
         {"kind":"sales_tax","available":true,"from":"2026-01-01","to":"2026-12-14","toDateCents":123400,"overstated":true,"nextDueOn":"2027-01-31"}]
        """;

    private const string NoProfileItems = """
        [{"kind":"corporate_tax","available":false,"reason":"FISCAL_PROFILE_REQUIRED"},
         {"kind":"payroll_employer","notice":"ESTIMATE_NOT_PAYROLL","available":false,"reason":"FISCAL_PROFILE_REQUIRED"},
         {"kind":"sales_tax","available":true,"from":"2026-01-01","to":"2026-12-14","toDateCents":123400,"overstated":true,"nextDueOn":null}]
        """;

    private const string NoProfileCorporate = """
        {"notice":"ESTIMATE","exercise":{"label":"2026"},"currency":"USD","available":false,"reason":"FISCAL_PROFILE_REQUIRED",
         "message":"Profil fiscal à confirmer (pays, région, forme juridique) dans l'écran des taux"}
        """;

    internal static string FloridaBoardJson => Board(Florida, FloridaItems);
    internal static string NoProfileBoardJson => Board(NoProfileCorporate, NoProfileItems);
    internal static string PersonalBoardJson => Board(Personal, """[{"kind":"corporate_tax","available":false,"reason":"NOT_ESTIMATED_PERSONAL_TAX"}]""");

    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public TaxesBoardTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-CA");
        SiteCurrency.Reset();
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    /// <summary>Comme HttpService : JsonConvert, puis le service prépare les cartes.</summary>
    internal static TaxesBoard Read(string json) => JsonConvert.DeserializeObject<TaxesBoard>(json)!.Prepare();

    private static CorporateTaxEstimate Corporate(string json) => JsonConvert.DeserializeObject<CorporateTaxEstimate>(json)!;

    private static string With(string json, Action<JObject> change)
    {
        var o = JObject.Parse(json);
        change(o);
        return o.ToString(Formatting.None);
    }

    private static string Usd(long cents) => SiteCurrency.FormatCents(cents, null, "USD");

    // ----- service -----

    [Fact]
    public async Task Service_ReadsTheBoardRoute_InFrench_AndPreparesTheCards()
    {
        var http = new FakeHttpService { ResultToReturn = JsonConvert.DeserializeObject<TaxesBoard>(FloridaBoardJson) };
        var service = new TaxService(http);

        var board = await service.GetTaxesBoardAsync();

        Assert.Equal(new[] { "gestion/taux/impots-et-taxes?locale=fr" }, http.RequestedUrls);
        Assert.All(board.Rows, row => Assert.Equal("USD", row.Currency));
    }

    [Fact]
    public async Task Service_EmptyAnswer_GivesAnEmptyBoard()
    {
        var board = await new TaxService(new FakeHttpService()).GetTaxesBoardAsync();

        Assert.Empty(board.Rows);
        Assert.Null(board.corporateTax);
    }

    // ----- impôt sur les bénéfices, estimé -----

    [Fact]
    public void Corporate_Estimated_ShowsTheProjectionFirst_ThenToDate_AndTheDueDate()
    {
        var c = Read(FloridaBoardJson).corporateTax!;

        Assert.True(c.IsEstimated);
        Assert.Equal("Impôt sur les bénéfices · 2026", c.Title);
        Assert.Equal("Fin d'exercice (projection)", c.MainCaption);
        Assert.Equal(Usd(2110000), c.MainAmountText);
        Assert.Equal("1er janvier 2026 → 31 décembre 2026", c.MainPeriodText);
        Assert.Equal($"À ce jour : {Usd(1845000)}", c.ToDateText);
        Assert.False(c.HasLoss);
        Assert.Equal("Solde à payer vers le 15 avril 2027 · le 15 du 4e mois après la fin de l'exercice", c.DueText);
        Assert.True(c.HasDueDate);
        Assert.Equal("Le calendrier des acomptes viendra plus tard.", c.InstallmentsText);
        Assert.False(c.HasStale);
        Assert.False(c.HasNotComputed);
        Assert.Equal(new[] { "Une estimation, pas un avis fiscal.", "Les acomptes viendront plus tard.", "Taux approximatif, à faire valider par un professionnel" }, c.NoteTexts);
        Assert.Equal(string.Empty, c.NotEstimatedText);
    }

    [Fact]
    public void Corporate_DueUnknown_InventsNoDate()
    {
        var unknown = Corporate(With(Florida, o => o["due"] = JValue.CreateNull()));
        var unreadable = Corporate(With(Florida, o => o["due"] = JObject.Parse("""{"date":"15/04/2027","rule":"CA_2_MONTHS"}""")));
        var missing = Corporate(With(Florida, o => o.Remove("due")));

        foreach (var c in new[] { unknown, unreadable, missing })
        {
            Assert.Equal("Échéance du solde inconnue pour ce pays.", c.DueText);
            Assert.False(c.HasDueDate);
            Assert.False(c.HasInstallments);
            Assert.DoesNotContain("2027", c.DueText);
        }
    }

    [Fact]
    public void Corporate_DueRule_UnknownCode_IsShownRaw_LikeTheWeb()
    {
        var c = Corporate(With(Florida, o => o["due"] = JObject.Parse("""{"date":"2027-03-01","rule":"XX_RULE"}""")));

        Assert.Equal("Solde à payer vers le 1er mars 2027 · XX_RULE", c.DueText);
        Assert.Equal("Solde à payer vers le 1er mars 2027",
            Corporate(With(Florida, o => o["due"] = JObject.Parse("""{"date":"2027-03-01"}"""))).DueText);
    }

    [Theory]
    [InlineData(false, false, false, "Taux réduit : aucun taux réduit pour ce lieu.", false)]
    [InlineData(true, false, false, "Taux réduit : non appliqué : à cocher si votre comptable le confirme.", true)]
    [InlineData(true, true, true, "Taux réduit : appliqué, votre comptable l'a confirmé.", false)]
    public void Corporate_ReducedRate_IsWhatTheServerApplied(bool exists, bool confirmed, bool applied, string text, bool toConfirm)
    {
        var c = Corporate(With(Florida, o =>
        {
            o["currency"] = "CAD";
            o["country"] = "CA";
            o["region"] = "QC";
            o["reducedRate"] = new JObject { ["exists"] = exists, ["confirmed"] = confirmed, ["applied"] = applied };
        }));

        Assert.Equal(text, c.ReducedRateText);
        Assert.Equal(toConfirm, c.ReducedRateToConfirm);
        Assert.Equal(toConfirm ? "La case se coche dans le profil fiscal, écran « Taux d'impôts et de charges » de la gestion web." : string.Empty, c.ReducedRateHint);
    }

    [Fact]
    public void Corporate_ReducedRate_ConfirmedButNotApplied_StaysNotApplied()
    {
        // Seul « applied » du serveur dit que le taux réduit compte : l'écran ne le déduit jamais de la case.
        var c = Corporate(With(Florida, o => o["reducedRate"] = JObject.Parse("""{"exists":true,"confirmed":true,"applied":false}""")));

        Assert.Equal("Taux réduit : non appliqué : à cocher si votre comptable le confirme.", c.ReducedRateText);
        Assert.False(c.ReducedRateToConfirm);
    }

    [Fact]
    public void Corporate_FinishedExercise_HasNoProjection_ToDateIsTheMainFigure()
    {
        var c = Corporate(With(Florida, o =>
        {
            o["exercise"] = JObject.Parse("""{"which":"previous","label":"2025","status":"finished"}""");
            o["projected"] = JValue.CreateNull();
        }));

        Assert.True(c.exercise!.IsFinished);
        Assert.Equal("À ce jour", c.MainCaption);
        Assert.Equal(Usd(1845000), c.MainAmountText);
        Assert.False(c.HasToDate);
    }

    [Fact]
    public void Corporate_Loss_StaleRates_AndNotComputedRates_AreSaid()
    {
        var c = Corporate(With(Florida, o =>
        {
            o["projected"]!["loss"] = true;
            o["projected"]!["taxCents"] = 0;
            o["stale"] = true;
            o["notComputed"] = JArray.Parse("""[{"code":"qc_special","label":"Cas du Québec","reason":"NAMED_CASE"},{"code":"x_base","reason":"BASE_TYPE"},{"code":"y","label":"Autre","reason":"NEW_REASON"}]""");
        }));

        Assert.Equal("Perte estimée : pas d'impôt sur les bénéfices.", c.LossText);
        Assert.Equal(Usd(0), c.MainAmountText);
        Assert.Equal("Taux à revérifier", c.StaleText);
        Assert.Equal(new[] { "Cas du Québec · cas particulier", "x_base · assiette non gérée", "Autre · NEW_REASON" }, c.NotComputedTexts);
    }

    // ----- impôt non estimé -----

    [Fact]
    public void Corporate_PersonalForm_SaysItSimply_WithoutAnyFigure()
    {
        var c = Corporate(Personal);

        Assert.True(c.IsNotEstimated);
        Assert.Equal("Non estimé : avec cette forme juridique, le bénéfice est imposé chez vous, personnellement", c.NotEstimatedText);
        Assert.Equal(string.Empty, c.MainAmountText);
        Assert.Equal(string.Empty, c.DueText);
        Assert.Equal(string.Empty, c.ReducedRateText);
        Assert.Empty(c.NoteTexts);
        Assert.False(c.HasNotEstimatedDetail);
    }

    [Fact]
    public void Corporate_NotEstimated_WithoutServerMessage_UsesTheWebText_OrTheRawCode()
    {
        Assert.Equal("Non estimé : avec cette forme juridique, le bénéfice est imposé chez vous, personnellement.",
            Corporate(With(Personal, o => o.Remove("message"))).NotEstimatedText);
        Assert.Equal("Non estimé : l'impôt d'une même entreprise se calculera une fois, au siège.",
            Corporate(With(Personal, o => { o.Remove("message"); o["reason"] = "SAME_COMPANY_GROUP"; })).NotEstimatedText);
        Assert.Equal("NEW_REASON", Corporate(With(Personal, o => { o.Remove("message"); o["reason"] = "NEW_REASON"; })).NotEstimatedText);
        Assert.Equal("Non estimé.", Corporate("""{"available":false}""").NotEstimatedText);
    }

    [Fact]
    public void Corporate_NotEstimated_Details_MissingRate_AndPayrollReason()
    {
        var region = Corporate("""{"available":false,"reason":"FISCAL_RATES_UNAVAILABLE","message":"Non estimé : aucun taux","missing":"region","date":"2026-01-01"}""");
        var country = Corporate("""{"available":false,"reason":"FISCAL_RATES_UNAVAILABLE","missing":"country"}""");
        var payroll = Corporate("""{"available":false,"reason":"PAYROLL_CHARGES_UNAVAILABLE","payrollReason":"CURRENCY_MISMATCH"}""");

        Assert.Equal("Non estimé : aucun taux", region.NotEstimatedText);
        Assert.Equal("Aucun taux pour la région.", region.NotEstimatedDetail);
        Assert.Equal("Aucun taux pour le pays.", country.NotEstimatedDetail);
        Assert.Equal("Les taux de charges sont dans une autre devise que le site.", payroll.NotEstimatedDetail);
    }

    [Fact]
    public void Corporate_ProfileRequired_SaysWhereToConfirmIt()
    {
        var c = Read(NoProfileBoardJson).corporateTax!;

        Assert.Equal("Profil fiscal à confirmer (pays, région, forme juridique) dans l'écran des taux. Cela se fait dans la gestion web, écran « Taux d'impôts et de charges ».", c.NotEstimatedText);
    }

    // ----- tableau -----

    [Fact]
    public void Board_ThreeCards_InTheServerOrder_NeverATotal()
    {
        var board = Read(FloridaBoardJson);

        Assert.Equal(new[] { "corporate_tax", "payroll_employer", "sales_tax" }, board.Rows.Select(r => r.kind));
        Assert.Equal(new[] { "Impôt sur les bénéfices", "Charges patronales", "Taxes à reverser" }, board.Rows.Select(r => r.Title));
        Assert.Equal("Exercice en cours · 2026", board.TableTitle);
        Assert.Null(typeof(TaxesBoard).GetProperty("total"));
        Assert.DoesNotContain(typeof(TaxesBoard).GetProperties(), p => p.Name.Contains("Total", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Board_CorporateCard_ProjectionToDateAndDue()
    {
        var card = Read(FloridaBoardJson).Rows[0];

        Assert.Equal("Fin d'exercice (projection)", card.CaptionText);
        Assert.Equal(Usd(2110000), card.AmountText);
        Assert.Equal($"À ce jour : {Usd(1845000)}", card.ToDateText);
        Assert.Equal("Solde à payer vers le 15 avril 2027", card.DueText);
        Assert.False(card.HasReason);
    }

    [Fact]
    public void Board_CorporateCard_WithoutDueDate_ShowsNoDate()
    {
        var board = Read(Board(Florida, """[{"kind":"corporate_tax","available":true,"toDateCents":1845000,"projectedCents":null,"dueOn":null}]"""));
        var card = board.Rows[0];

        Assert.False(card.HasDue);
        Assert.False(card.HasCaption);
        Assert.Equal(Usd(1845000), card.AmountText);
        Assert.False(card.HasToDate);
    }

    [Fact]
    public void Board_PayrollCard_UnavailableReason_AndNotAPayroll()
    {
        var card = Read(FloridaBoardJson).Rows[1];

        Assert.Equal("Les taux de charges sont dans une autre devise que le site.", card.ReasonText);
        Assert.Equal("Une estimation, pas une paie.", card.NoteText);
        Assert.False(card.HasAmount);
        Assert.False(card.HasDue);
    }

    [Fact]
    public void Board_PayrollCard_Available_ShowsTheEstimate_StillNotAPayroll()
    {
        var board = Read(Board(Florida, """[{"kind":"payroll_employer","available":true,"toDateCents":30000,"projectedCents":36000}]"""));
        var card = board.Rows[0];

        Assert.Equal(Usd(36000), card.AmountText);
        Assert.Equal($"À ce jour : {Usd(30000)}", card.ToDateText);
        Assert.Equal("Une estimation, pas une paie.", card.NoteText);
    }

    [Fact]
    public void Board_SalesTaxCard_PeriodAmountOverstatedAndNextDeclaration()
    {
        var card = Read(FloridaBoardJson).Rows[2];

        Assert.Equal("1er janvier 2026 → 14 décembre 2026", card.CaptionText);
        Assert.Equal(Usd(123400), card.AmountText);
        Assert.Equal("Prochaine déclaration vers le 31 janvier 2027", card.DueText);
        Assert.Equal("Taxes collectées, sans déduire celles payées sur vos achats : le montant à reverser est sans doute plus bas.", card.NoteText);
    }

    [Fact]
    public void Board_WithoutProfile_ReasonsAreSaid_SalesTaxesStillShown()
    {
        var board = Read(NoProfileBoardJson);

        Assert.Equal("Profil fiscal à confirmer (pays, région, forme juridique) dans l'écran des taux. Cela se fait dans la gestion web, écran « Taux d'impôts et de charges ».", board.Rows[0].ReasonText);
        Assert.Equal("Confirmez d'abord le profil fiscal du site dans l'écran « Taux d'impôts et de charges ». Cela se fait dans la gestion web, écran « Taux d'impôts et de charges ».", board.Rows[1].ReasonText);
        Assert.False(board.Rows[0].HasAmount);
        Assert.True(board.Rows[2].available);
        Assert.Equal("Fréquence de déclaration non réglée. Elle se règle dans la gestion web, écran « Taux d'impôts et de charges ».", board.Rows[2].DueText);
    }

    [Fact]
    public void Board_CorporateCard_NoCorporateBlock_FallsBackToTheWebText()
    {
        var board = Read("""{"currency":"USD","items":[{"kind":"corporate_tax","available":false,"reason":"NOT_ESTIMATED_PERSONAL_TAX"},{"kind":"payroll_employer","available":false,"reason":"NEW_CODE"},{"kind":"payroll_employer","available":false}]}""");

        Assert.Equal("Non estimé : avec cette forme juridique, le bénéfice est imposé chez vous, personnellement.", board.Rows[0].ReasonText);
        Assert.Equal("NEW_CODE", board.Rows[1].ReasonText);
        Assert.Equal("Non estimé.", board.Rows[2].ReasonText);
    }

    [Fact]
    public void Board_UnknownKinds_AreIgnored()
    {
        var board = Read("""{"currency":"USD","items":[{"kind":"wealth_tax","available":true,"toDateCents":1},null,{"kind":"sales_tax","available":false}]}""");

        Assert.Equal(new[] { "sales_tax" }, board.Rows.Select(r => r.kind));
        Assert.Equal("Non estimé.", board.Rows[0].ReasonText);
    }

    [Fact]
    public void Board_Caveats_AreNotRepeated_UnderTheCorporateTax()
    {
        Assert.Equal(new[] { "Pas de total." }, Read(FloridaBoardJson).CaveatTexts);
        Assert.Equal(new[] { "Pas de total.", "Une estimation, pas un avis fiscal." }, Read(NoProfileBoardJson).CaveatTexts);
    }

    [Fact]
    public void Board_PersonalForm_CorporateCard_UsesTheServerMessage()
    {
        var board = Read(PersonalBoardJson);

        Assert.Equal("Non estimé : avec cette forme juridique, le bénéfice est imposé chez vous, personnellement", board.Rows[0].ReasonText);
        Assert.True(board.corporateTax!.IsNotEstimated);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2027-4-15")]
    [InlineData("2027-02-30")]
    [InlineData("2027-04-15T00:00:00Z")]
    public void Day_Unreadable_IsNull(string? iso)
    {
        Assert.Null(TaxTexts.Day(iso));
    }
}
