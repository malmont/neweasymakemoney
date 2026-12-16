using System.Globalization;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Statistiques
{
    /// <summary>
    /// Statistiques (lot backend S1) : cartes d'indicateurs comparées à la plage précédente et à l'an dernier, graphique avec l'an dernier,
    /// choix de la plage (aujourd'hui, 7 jours, mois, année, période de vente, dates libres) et du canal ; volets paiements et caisse, frais,
    /// stock, livraison et taxes (lot S2), qui remplacent les cinq anciens écrans.
    /// </summary>
    public partial class StatistiquesViewModel : BaseViewModel
    {
        private readonly IUnifiedStatisticsService _statistics;
        private readonly IListCollectionService _periods;
        private readonly IDialogService _dialogService;
        private int _requestVersion;
        private UnifiedStatistics? _data;

        public StatistiquesViewModel(IUnifiedStatisticsService statistics, IListCollectionService periods, IDialogService dialogService)
        {
            _statistics = statistics;
            _periods = periods;
            _dialogService = dialogService;
            Ranges = StatsChoice.List(("today", "Aujourd'hui"), ("7d", "7 jours"), ("month", "Mois"), ("year", "Année"), ("period", "Période"), ("custom", "Dates"));
            Sources = StatsChoice.List(("all", "Tout"), ("ecommerce", "Boutique en ligne"), ("pos", "Caisse"), ("mobile_app", "Application"));
            Metrics = StatsChoice.List(("revenue", Utilities.FigureTexts.Sales), ("grossMargin", "Marge"), ("orders", Utilities.FigureTexts.CustomerOrders), ("received", Utilities.FigureTexts.Received), ("expenses", "Frais"), ("stockValue", "Valeur du stock"), ("shipping", Utilities.FigureTexts.CustomerShipping), ("taxes", "Taxes"));
            StatsChoice.Select(Ranges, "month");
            StatsChoice.Select(Sources, "all");
            StatsChoice.Select(Metrics, "revenue");
        }

        public IReadOnlyList<StatsChoice> Ranges { get; }
        public IReadOnlyList<StatsChoice> Sources { get; }
        public IReadOnlyList<StatsChoice> Metrics { get; }

        public ObservableCollection<StatsCardRow> CardRows { get; } = new();
        public ObservableCollection<StatsOtherRevenueRow> OtherRevenue { get; } = new();
        public ObservableCollection<ListCollection> Periods { get; } = new();

        private string _range = "month";
        private string _source = "all";
        private string _metric = "revenue";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowsPeriodPicker), nameof(ShowsCustomDates))]
        private string _rangeCode = "month";

        public bool ShowsPeriodPicker => RangeCode == "period";
        public bool ShowsCustomDates => RangeCode == "custom";

        [ObservableProperty]
        private ListCollection? _selectedPeriod;

        [ObservableProperty]
        private DateTime _customFrom = DateTime.Today.AddDays(-29);

        [ObservableProperty]
        private DateTime _customTo = DateTime.Today;

        [ObservableProperty]
        private string _comparisonText = string.Empty;

        /// <summary>« En bref » en tête des chiffres (clé « summary » de la réponse) ; null = rien d'affiché.</summary>
        [ObservableProperty]
        private PrevSummary? _summary;

        [ObservableProperty]
        private IList<StatsChartPoint> _chartPoints = new List<StatsChartPoint>();

        [ObservableProperty]
        private bool _chartIsMoney = true;

        [ObservableProperty]
        private string? _currency;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SelectedPointText))]
        private int _selectedPointIndex = -1;

        [ObservableProperty]
        private string _caveatsText = string.Empty;

        [ObservableProperty]
        private bool _hasCaveats;

        [ObservableProperty]
        private bool _hasOtherRevenue;

        [ObservableProperty]
        private bool _hasData;

        /// <summary>Volet « Paiements et caisse » (lot S2-a) : null tant que le serveur ne le rend pas.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPayments))]
        private StatsSectionView? _payments;

        /// <summary>Volet « Frais » (lot S2-a) : notes de frais, port d'achat, publicité ; frais fixes à côté.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasExpenses))]
        private StatsSectionView? _expenses;

        /// <summary>Volets « Stock », « Livraison » et « Taxes » (lot S2-b).</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasStock))]
        private StatsSectionView? _stock;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasShipping))]
        private StatsSectionView? _shipping;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasTaxes))]
        private StatsSectionView? _taxes;

        public bool HasPayments => Payments != null;
        public bool HasExpenses => Expenses != null;
        public bool HasStock => Stock != null;
        public bool HasShipping => Shipping != null;
        public bool HasTaxes => Taxes != null;

        /// <summary>Volets demandés avec les cartes, dans la même requête (mêmes plage, canal et comparaisons).</summary>
        public const string RequestedSections = "payments,expenses,stock,shipping,taxes";

        /// <summary>La valeur exacte du point touché, avec l'an dernier.</summary>
        public string SelectedPointText
        {
            get
            {
                if (SelectedPointIndex < 0 || SelectedPointIndex >= ChartPoints.Count)
                    return "Touchez une barre pour lire sa valeur. En gris : l'an dernier aux mêmes dates.";
                var point = ChartPoints[SelectedPointIndex];
                var unit = ChartIsMoney ? "money" : "count";
                var text = $"{point.Label} : {StatsFormat.Value(point.Value, unit, Currency)}";
                var lastLabel = _data?.LastYearBeforeMigration == true ? "avant la migration" : "an dernier";
                return point.LastYear is { } last ? $"{text} · {lastLabel} {StatsFormat.Value(last, unit, Currency)}" : text;
            }
        }

        private readonly StatistiquesPageLoaderState _loader = new();

        public Task InitializeAsync() => _loader.RunOnceAsync(LoadAsync, () => HasData);

        /// <summary>Plage demandée à l'ouverture (« Ma journée » ouvre sur « today ») ; sans effet après le premier chargement.</summary>
        public void UseInitialRange(string? code)
        {
            if (code is not ("today" or "7d" or "month" or "year"))
                return;
            _range = code;
            RangeCode = code;
            StatsChoice.Select(Ranges, code);
        }

        [RelayCommand]
        private async Task SelectRange(string code)
        {
            RangeCode = code;
            StatsChoice.Select(Ranges, code);
            if (code == "period")
            {
                await EnsurePeriodsAsync();
                SelectedPeriod ??= Periods.FirstOrDefault(p => Contains(p, DateTime.Today)) ?? Periods.FirstOrDefault();
                return; // le choix de la période lance le chargement
            }
            if (code == "custom")
                return; // « Afficher » lance le chargement
            _range = code;
            await LoadAsync();
        }

        [RelayCommand]
        private async Task SelectSource(string code)
        {
            _source = code;
            StatsChoice.Select(Sources, code);
            await LoadAsync();
        }

        [RelayCommand]
        private void SelectMetric(string code)
        {
            _metric = code;
            StatsChoice.Select(Metrics, code);
            ApplyChart();
        }

        [RelayCommand]
        private async Task ApplyCustomDates()
        {
            if (CustomTo.Date < CustomFrom.Date)
            {
                await _dialogService.ShowInfoAsync("La date de fin doit suivre la date de début.");
                return;
            }
            if ((CustomTo.Date - CustomFrom.Date).TotalDays >= 366)
            {
                await _dialogService.ShowInfoAsync("Choisissez 366 jours au plus.");
                return;
            }
            _range = "custom";
            await LoadAsync();
        }

        partial void OnSelectedPeriodChanged(ListCollection? value)
        {
            if (value != null && RangeCode == "period")
            {
                _range = "period";
                _ = LoadAsync();
            }
        }

        private StatsQuery Query() => _range switch
        {
            "period" when SelectedPeriod != null => new StatsQuery(null, PeriodId: SelectedPeriod.id, Source: _source, Sections: RequestedSections),
            "custom" => new StatsQuery(null, From: CustomFrom.Date, To: CustomTo.Date, Source: _source, Sections: RequestedSections),
            _ => new StatsQuery(_range, Source: _source, Sections: RequestedSections),
        };

        public async Task LoadAsync()
        {
            var version = ++_requestVersion;
            IsBusy = true;
            try
            {
                var data = await _statistics.GetAsync(Query());
                if (version != _requestVersion)
                    return; // une demande plus récente est partie entre-temps
                Show(data);
            }
            catch (Exception ex)
            {
                if (version != _requestVersion)
                    return;
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
            }
            finally
            {
                if (version == _requestVersion)
                    IsBusy = false;
            }
        }

        private void Show(UnifiedStatistics data)
        {
            _data = data;
            Currency = data.currency;
            ComparisonText = data.ComparisonText;
            Summary = data.summary;
            CardRows.Clear();
            foreach (var row in StatsCardRow.Pair(data.Cards()))
                CardRows.Add(row);
            OtherRevenue.Clear();
            foreach (var row in data.OtherRevenueRows())
                OtherRevenue.Add(row);
            HasOtherRevenue = OtherRevenue.Count > 0;
            CaveatsText = data.CaveatsText;
            HasCaveats = data.HasCaveats;
            Payments = StatsSectionView.Payments(data.sections?.payments, data.currency, data.HasPrevious);
            Expenses = StatsSectionView.Expenses(data.sections?.expenses, data.currency, data.HasPrevious);
            Stock = StatsSectionView.Stock(data.sections?.stock, data.currency, data.HasPrevious);
            Shipping = StatsSectionView.Shipping(data.sections?.shipping, data.currency, data.HasPrevious);
            Taxes = StatsSectionView.Taxes(data.sections?.taxes, data.currency, data.HasPrevious);
            HasData = true;
            ApplyChart();
        }

        private void ApplyChart()
        {
            if (_data == null)
                return;
            ChartIsMoney = _metric != "orders";
            ChartPoints = _data.ChartPoints(_metric);
            SelectedPointIndex = -1;
            OnPropertyChanged(nameof(SelectedPointText));
        }

        /// <summary>La période en cours : celle qui contient aujourd'hui.</summary>
        public static bool Contains(ListCollection period, DateTime day) =>
            DateTimeOffset.TryParse(period.startDateCollection, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var start)
            && DateTimeOffset.TryParse(period.endDateCollection, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var end)
            && start.Date <= day.Date && day.Date <= end.Date;

        private async Task EnsurePeriodsAsync()
        {
            if (Periods.Count > 0)
                return;
            try
            {
                var periods = await _periods.GetCollectionList();
                foreach (var period in periods.Where(p => !p.del).OrderByDescending(p => p.startDateCollection))
                    Periods.Add(period);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
            }
        }

        [RelayCommand]
        private async Task NavigateToYear()
        {
            if (Shell.Current is { } shell)
                await shell.GoToAsync(nameof(YearStatisticsPage));
        }

        [RelayCommand]
        private async Task NavigateToRentals()
        {
            if (Shell.Current is { } shell)
                await shell.GoToAsync(nameof(RentalStatisticsPage));
        }
    }

    /// <summary>Un bouton de choix (plage, canal, indicateur) : sélectionné en couleur du thème.</summary>
    public partial class StatsChoice : ObservableObject
    {
        public StatsChoice(string code, string label)
        {
            Code = code;
            Label = label;
        }

        public string Code { get; }
        public string Label { get; }

        [ObservableProperty]
        private bool _isSelected;

        public static IReadOnlyList<StatsChoice> List(params (string Code, string Label)[] items) =>
            items.Select(item => new StatsChoice(item.Code, item.Label)).ToList();

        public static void Select(IEnumerable<StatsChoice> choices, string code)
        {
            foreach (var choice in choices)
                choice.IsSelected = choice.Code == code;
        }
    }

    /// <summary>Premier chargement une seule fois, même si OnAppearing revient (retour d'un écran détaillé).</summary>
    internal sealed class StatistiquesPageLoaderState
    {
        private bool _loaded;
        private bool _running;

        /// <summary>Un chargement raté (hors connexion…) sera retenté au prochain affichage de l'écran.</summary>
        public async Task RunOnceAsync(Func<Task> load, Func<bool>? succeeded = null)
        {
            if (_loaded || _running)
                return;
            _running = true;
            try
            {
                await load();
                _loaded = succeeded?.Invoke() ?? true;
            }
            finally
            {
                _running = false;
            }
        }
    }
}
