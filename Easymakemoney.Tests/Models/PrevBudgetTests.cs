using System.Globalization;
using System.Net;
using Easymakemoney.Models;
using Easymakemoney.Models.Api;
using Easymakemoney.Services;
using Easymakemoney.Services.Api;
using Easymakemoney.Tests.Fakes;
using Easymakemoney.Utilities;
using Easymakemoney.ViewModels.Components;
using Newtonsoft.Json;
using Xunit;

namespace Easymakemoney.Tests.Models;

/// <summary>Budget du plan des Prévisions pour une dépense (GET gestion/prev/budget).</summary>
[Collection("SiteCurrency")]
public class PrevBudgetTests : IDisposable
{
    // Exemple du contrat.
    private const string Json = """
    {"plan":{"periodId":9,"periodKey":"2027-P01","periodLabel":"Printemps 2027","from":"2027-01-01","to":"2027-03-31","planVersion":4,"type":"purchases","currency":"CAD","planned":500000,"taken":320000,"remaining":180000,"over":0,"status":"ok","self":{"orderId":12,"taken":40000,"available":220000,"orderCurrency":"USD","exchangeRate":1.25,"availableInOrderCurrency":176000}}}
    """;

    private const string NoPlanJson = """{"plan":null,"reason":"NO_LINE"}""";

    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public PrevBudgetTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-CA");
        SiteCurrency.Reset();
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
        SiteCurrency.Reset();
    }

    private static PrevBudgetLookup Read(string json) => JsonConvert.DeserializeObject<PrevBudgetLookup>(json)!;

    private static string Money(long cents) => SiteCurrency.FormatCents(cents, null, "CAD");

    private static PrevBudgetLine Line(long planned = 500000, long taken = 320000, long remaining = 180000, long over = 0,
        string status = "ok", string type = PrevBudgetTypes.Purchases, PrevBudgetSelf? self = null) => new()
    {
        periodLabel = "Printemps 2027",
        periodKey = "2027-P01",
        type = type,
        currency = "CAD",
        planned = planned,
        taken = taken,
        remaining = remaining,
        over = over,
        status = status,
        self = self,
    };

    // ----- lecture -----

    [Fact]
    public void ContractExample_IsReadWithSelf()
    {
        var plan = Read(Json).plan!;

        Assert.Equal(9, plan.periodId);
        Assert.Equal("2027-P01", plan.periodKey);
        Assert.Equal("Printemps 2027", plan.periodLabel);
        Assert.Equal("2027-01-01", plan.from);
        Assert.Equal("2027-03-31", plan.to);
        Assert.Equal(4, plan.planVersion);
        Assert.Equal("purchases", plan.type);
        Assert.Equal("CAD", plan.currency);
        Assert.Equal(500000, plan.planned);
        Assert.Equal(320000, plan.taken);
        Assert.Equal(180000, plan.remaining);
        Assert.Equal(0, plan.over);
        Assert.Equal("ok", plan.status);
        Assert.NotNull(plan.self);
        Assert.Equal(12, plan.self!.orderId);
        Assert.Equal(40000, plan.self.taken);
        Assert.Equal(220000, plan.self.available);
        Assert.Equal("USD", plan.self.orderCurrency);
        Assert.Equal(1.25, plan.self.exchangeRate);
        Assert.Equal(176000, plan.self.availableInOrderCurrency);
    }

    [Theory]
    [InlineData("NO_PERIOD")]
    [InlineData("NO_PLAN")]
    [InlineData("NO_LINE")]
    public void WithoutPlan_NothingToShow(string reason)
    {
        var lookup = Read(NoPlanJson.Replace("NO_LINE", reason));

        Assert.Null(lookup.plan);
        Assert.Equal(reason, lookup.reason);
    }

    // ----- texte et couleur -----

    [Fact]
    public void Ok_TextInSiteCurrency_NormalColor()
    {
        var plan = Read(Json).plan!;

        Assert.Equal(
            $"Budget des achats de stock prévu pour Printemps 2027 : {Money(500000)} · déjà pris : {Money(320000)} · reste : {Money(180000)}",
            plan.Text);
        Assert.False(plan.IsWarning);
        Assert.False(plan.HasOver);
    }

    [Fact]
    public void Warning_IsOrange_WithoutOverText()
    {
        var plan = Line(taken: 420000, remaining: 80000, status: "warning");

        Assert.True(plan.IsWarning);
        Assert.False(plan.HasOver);
        Assert.DoesNotContain("au-delà", plan.Text);
    }

    [Fact]
    public void Over_IsOrange_WithNegativeRemaining_AndOverText()
    {
        var plan = Line(taken: 512000, remaining: -12000, over: 12000, status: "over");

        Assert.True(plan.IsWarning);
        Assert.True(plan.HasOver);
        Assert.Equal(
            $"Budget des achats de stock prévu pour Printemps 2027 : {Money(500000)} · déjà pris : {Money(512000)} · reste : {Money(-12000)} · au-delà du plan de {Money(12000)}",
            plan.Text);
    }

    [Theory]
    [InlineData(PrevBudgetTypes.Purchases, "des achats de stock")]
    [InlineData(PrevBudgetTypes.Other, "des autres frais")]
    [InlineData(PrevBudgetTypes.Trip, "des voyages d’achat")]
    [InlineData(PrevBudgetTypes.Shipping, "du port payé aux fournisseurs")]
    [InlineData(PrevBudgetTypes.Advertising, "de publicité")]
    public void PostLabels_InPlainFrench(string type, string label)
    {
        Assert.Equal(label, PrevBudgetTypes.PostLabel(type));
        Assert.StartsWith($"Budget {label} prévu pour Printemps 2027 : ", Line(type: type).Text);
    }

    [Fact]
    public void WithoutPeriodLabel_ThePeriodKeyIsShown()
    {
        var plan = Line();
        plan.periodLabel = null;

        Assert.StartsWith("Budget des achats de stock prévu pour 2027-P01 : ", plan.Text);
    }

    // ----- « Utiliser le reste » -----

    [Fact]
    public void UseRemaining_AtCreation_InSiteCurrency_IsTheRemaining()
    {
        Assert.Equal(180000, Line().UseRemainingCents(foreign: false, exchangeRate: null));
    }

    [Fact]
    public void UseRemaining_NegativeRemaining_IsZero()
    {
        Assert.Equal(0, Line(remaining: -12000, over: 12000, status: "over").UseRemainingCents(false, null));
        Assert.Equal(0, Line(remaining: -12000).UseRemainingCents(true, 1.25));
    }

    [Theory]
    [InlineData(1.25, 144000)]   // 180 000 / 1,25
    [InlineData(1.36, 132353)]   // 132 352,94 → arrondi au cent
    [InlineData(0.8, 225000)]
    public void UseRemaining_AtCreation_ForeignCurrency_DividesByTheRate(double rate, long expected)
    {
        Assert.Equal(expected, Line().UseRemainingCents(foreign: true, exchangeRate: rate));
    }

    [Fact]
    public void UseRemaining_RoundsHalfCentsAwayFromZero()
    {
        Assert.Equal(3, Line(remaining: 5).UseRemainingCents(true, 2));      // 2,5 → 3
        Assert.Equal(33, Line(remaining: 100).UseRemainingCents(true, 3));   // 33,33 → 33
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0d)]
    [InlineData(-1.2)]
    public void UseRemaining_ForeignWithoutValidRate_IsNull(double? rate)
    {
        Assert.Null(Line().UseRemainingCents(true, rate));
    }

    [Fact]
    public void UseRemaining_WithSelf_IsTheAvailableInOrderCurrency()
    {
        var plan = Read(Json).plan!;

        // Le taux saisi n'entre pas en jeu : le serveur a déjà converti.
        Assert.Equal(176000, plan.UseRemainingCents(false, null));
        Assert.Equal(176000, plan.UseRemainingCents(true, 2.0));
    }

    [Fact]
    public void UseRemaining_WithSelf_NegativeAvailable_IsZero()
    {
        var plan = Line(self: new PrevBudgetSelf { orderId = 12, available = -5000, orderCurrency = "USD", exchangeRate = 1.25, availableInOrderCurrency = -4000 });

        Assert.Equal(0, plan.UseRemainingCents(true, 1.25));
    }

    [Fact]
    public void UseRemaining_WithSelf_WithoutConvertedAmount_ConvertsWithTheOrderRate()
    {
        var foreign = Line(self: new PrevBudgetSelf { orderId = 12, available = 220000, orderCurrency = "USD", exchangeRate = 1.25 });
        var local = Line(self: new PrevBudgetSelf { orderId = 12, available = 220000, orderCurrency = "CAD" });

        Assert.Equal(176000, foreign.UseRemainingCents(false, null));
        Assert.Equal(220000, local.UseRemainingCents(false, null));
    }

    // ----- dépassement du budget saisi -----

    [Fact]
    public void EnteredOver_SiteCurrency_ComparedToTheRemaining()
    {
        var plan = Line();

        Assert.Equal(20000, plan.EnteredOverCents(200000, false, null));
        Assert.Null(plan.EnteredOverCents(180000, false, null));
        Assert.Null(plan.EnteredOverCents(100000, false, null));
        Assert.Null(plan.EnteredOverCents(null, false, null));
        Assert.Equal($"Ce montant va au-delà du plan de {Money(20000)}.", plan.EnteredOverText(200000, false, null));
        Assert.Equal(string.Empty, plan.EnteredOverText(100000, false, null));
    }

    [Fact]
    public void EnteredOver_ForeignCurrency_ConvertedWithTheRate()
    {
        var plan = Line();

        // 1 500,00 USD × 1,25 = 1 875,00 CAD, pour 1 800,00 de reste.
        Assert.Equal(7500, plan.EnteredOverCents(150000, true, 1.25));
        Assert.Null(plan.EnteredOverCents(144000, true, 1.25));
        Assert.Null(plan.EnteredOverCents(150000, true, null));
    }

    [Fact]
    public void EnteredOver_WithSelf_ComparedToTheOrderAvailable()
    {
        var plan = Read(Json).plan!;

        Assert.Equal(30000, plan.EnteredOverCents(200000, true, 1.25)); // 2 500,00 CAD pour 2 200,00 disponibles
        Assert.Null(plan.EnteredOverCents(176000, true, 1.25));
    }

    [Fact]
    public void EnteredOver_NegativeRemaining_OnlyWhenSomethingIsEntered()
    {
        var plan = Line(remaining: -12000, over: 12000, status: "over");

        Assert.Null(plan.EnteredOverCents(0, false, null));
        Assert.Equal(12100, plan.EnteredOverCents(100, false, null));
    }

    // ----- dates -----

    [Theory]
    [InlineData("2027-01-15T00:00:00Z", 2027, 1, 15)]
    [InlineData("2027-01-15T23:30:00+00:00", 2027, 1, 15)]
    [InlineData("2027-01-15", 2027, 1, 15)]
    public void ParseDate_KeepsTheWrittenDay(string text, int year, int month, int day)
    {
        Assert.Equal(new DateTime(year, month, day), PrevBudgetTypes.ParseDate(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("15/01/2027")]
    [InlineData("2027-1-5")]
    public void ParseDate_Unreadable_IsNull(string? text)
    {
        Assert.Null(PrevBudgetTypes.ParseDate(text));
    }

    // ----- service -----

    [Fact]
    public async Task Service_UsesTheContractRoute()
    {
        var fakeHttp = new FakeHttpService { ResultToReturn = Read(Json) };
        var service = new PrevService(fakeHttp);

        var lookup = await service.GetBudgetAsync(new DateTime(2027, 1, 15, 14, 0, 0), PrevBudgetTypes.Purchases);
        await service.GetBudgetAsync(new DateTime(2027, 1, 15), PrevBudgetTypes.Purchases, 12);
        await service.GetBudgetAsync(new DateTime(2027, 2, 3), PrevBudgetTypes.Advertising, 0);

        Assert.Equal(180000, lookup!.plan!.remaining);
        Assert.Equal(new[]
        {
            "gestion/prev/budget?date=2027-01-15&type=purchases",
            "gestion/prev/budget?date=2027-01-15&type=purchases&orderId=12",
            "gestion/prev/budget?date=2027-02-03&type=advertising",
        }, fakeHttp.RequestedUrls);
    }

    // ----- étiquette -----

    [Fact]
    public async Task Hint_WithPlan_IsVisible_AndAppliesTheRemainingOnlyOnTap()
    {
        var prev = new FakePrevService { Budget = new PrevBudgetLookup { plan = Line() } };
        var applied = new List<long>();
        var hint = new PrevBudgetHintViewModel(prev, PrevBudgetTypes.Purchases) { CanUseRemaining = true, ApplyRemaining = applied.Add };

        await hint.LoadAsync(new DateTime(2027, 1, 15));

        Assert.True(hint.IsVisible);
        Assert.True(hint.ShowUseRemaining);
        Assert.False(hint.IsWarning);
        Assert.Equal(Line().Text, hint.Text);
        Assert.Empty(applied);

        hint.UseRemainingCommand.Execute(null);

        Assert.Equal(new long[] { 180000 }, applied);
    }

    [Fact]
    public async Task Hint_WithoutPlan_IsHidden()
    {
        var prev = new FakePrevService { Budget = Read(NoPlanJson) };
        var hint = new PrevBudgetHintViewModel(prev, PrevBudgetTypes.Other) { CanUseRemaining = true };

        await hint.LoadAsync(new DateTime(2027, 1, 15));

        Assert.False(hint.IsVisible);
        Assert.False(hint.ShowUseRemaining);
        Assert.Equal(string.Empty, hint.Text);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "MODE_FORBIDDEN")]
    [InlineData(HttpStatusCode.NotFound, "COMMANDE_NOT_FOUND")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED")]
    public async Task Hint_AnyError_HidesTheLabel_WithoutThrowing(HttpStatusCode status, string code)
    {
        var prev = new FakePrevService
        {
            Budget = new PrevBudgetLookup { plan = Line() },
        };
        var hint = new PrevBudgetHintViewModel(prev, PrevBudgetTypes.Purchases);
        await hint.LoadAsync(new DateTime(2027, 1, 15));
        Assert.True(hint.IsVisible);

        prev.BudgetException = new ApiException(new ApiError { Code = code, Message = "refus" }, status);
        await hint.LoadAsync(new DateTime(2027, 4, 15));

        Assert.False(hint.IsVisible);
    }

    [Fact]
    public async Task Hint_WithoutService_StaysHidden()
    {
        var hint = new PrevBudgetHintViewModel(null, PrevBudgetTypes.Shipping);

        await hint.LoadAsync(DateTime.Today);

        Assert.False(hint.IsVisible);
    }

    [Fact]
    public async Task Hint_DateChange_ReloadsOnlyOnceStarted_WithTheSameOrder()
    {
        var prev = new FakePrevService { Budget = new PrevBudgetLookup { plan = Line() } };
        var hint = new PrevBudgetHintViewModel(prev, PrevBudgetTypes.Purchases);

        await hint.ReloadForDateAsync(new DateTime(2027, 1, 15));
        Assert.Empty(prev.BudgetRequests);

        await hint.LoadAsync(new DateTime(2027, 1, 15), 12);
        await hint.ReloadForDateAsync(new DateTime(2027, 5, 2));

        Assert.Equal(new[]
        {
            (new DateTime(2027, 1, 15), "purchases", (int?)12),
            (new DateTime(2027, 5, 2), "purchases", (int?)12),
        }, prev.BudgetRequests);
    }

    [Fact]
    public async Task Hint_LateAnswerOfAnOldDate_IsIgnored()
    {
        var prev = new FakePrevService { Budget = new PrevBudgetLookup { plan = Line() }, BudgetGate = new TaskCompletionSource() };
        var hint = new PrevBudgetHintViewModel(prev, PrevBudgetTypes.Purchases);

        var first = hint.LoadAsync(new DateTime(2027, 1, 15));
        hint.Clear();
        prev.BudgetGate.SetResult();
        await first;

        Assert.False(hint.IsVisible);
    }

    [Fact]
    public async Task Hint_ForeignWithoutRate_AsksForTheRate_AndFillsNothing()
    {
        var prev = new FakePrevService { Budget = new PrevBudgetLookup { plan = Line() } };
        var applied = new List<long>();
        var hint = new PrevBudgetHintViewModel(prev, PrevBudgetTypes.Purchases) { CanUseRemaining = true, ApplyRemaining = applied.Add, IsForeign = true };
        await hint.LoadAsync(new DateTime(2027, 1, 15));

        hint.UseRemainingCommand.Execute(null);

        Assert.Empty(applied);
        Assert.True(hint.HasNotice);
        Assert.Equal(PrevBudgetHintViewModel.MissingRateNotice, hint.Notice);

        hint.ExchangeRate = 1.25;
        Assert.False(hint.HasNotice);
        hint.UseRemainingCommand.Execute(null);
        Assert.Equal(new long[] { 144000 }, applied);
    }

    [Fact]
    public async Task Hint_EnteredOver_FollowsTheEntry()
    {
        var prev = new FakePrevService { Budget = new PrevBudgetLookup { plan = Line() } };
        var hint = new PrevBudgetHintViewModel(prev, PrevBudgetTypes.Purchases);

        hint.EnteredCents = 200000;
        Assert.False(hint.HasEnteredOver); // pas encore de plan

        await hint.LoadAsync(new DateTime(2027, 1, 15));
        Assert.True(hint.HasEnteredOver);
        Assert.Equal($"Ce montant va au-delà du plan de {Money(20000)}.", hint.EnteredOverText);

        hint.EnteredCents = 150000;
        Assert.False(hint.HasEnteredOver);
    }
}
