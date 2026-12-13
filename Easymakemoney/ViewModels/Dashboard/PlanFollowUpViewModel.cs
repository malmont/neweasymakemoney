namespace Easymakemoney.ViewModels.Dashboard
{
    /// <summary>
    /// « Suivi du plan » de la période affichée (lot PREV-M, fusion dans le tableau de bord ; PREV-CLAIR) : postes et reste à
    /// dépenser, ventes contre le plan, rentabilité et mises en garde. Rempli depuis la clé « plan » de GET dashboard/collection/{id},
    /// qui reprend la réponse de gestion/prev/suivi : période en cours = suivi en direct, période finie = suivi de SON plan sur toute
    /// sa fenêtre, période à venir ou sans plan = null (section cachée). Affiché par le composant PlanFollowUpView.
    /// </summary>
    public partial class PlanFollowUpViewModel : ObservableObject
    {
        public ObservableCollection<PrevTrackingLine> Lines { get; } = new();

        /// <summary>Mises en garde du serveur, en clair ; le début de période a sa propre ligne.</summary>
        public ObservableCollection<string> Caveats { get; } = new();

        public string EstimatesText => PrevRules.EstimatesText;

        public string EarlyText => PrevRules.CaveatText("EARLY_IN_PERIOD");

        [ObservableProperty]
        private bool _hasTracking;

        [ObservableProperty]
        private string _headerText = string.Empty;

        [ObservableProperty]
        private string _overallText = string.Empty;

        [ObservableProperty]
        private string _overallSymbol = string.Empty;

        [ObservableProperty]
        private Color _overallColor = PrevRules.ColorOf(null);

        [ObservableProperty]
        private string _salesTitle = string.Empty;

        [ObservableProperty]
        private string _salesText = string.Empty;

        [ObservableProperty]
        private Color _salesColor = PrevRules.ColorOf(null);

        [ObservableProperty]
        private string _profitabilityTitle = string.Empty;

        [ObservableProperty]
        private string _profitabilityText = string.Empty;

        [ObservableProperty]
        private Color _profitabilityColor = PrevRules.ColorOf(null);

        [ObservableProperty]
        private bool _isEarly;

        [ObservableProperty]
        private bool _hasCaveats;

        /// <summary>Rien à suivre (null, sans plan, hors du plan) : la section se cache, rien d'autre ne change.</summary>
        public void Apply(PrevTracking? tracking, string? currency)
        {
            Lines.Clear();
            Caveats.Clear();
            HasCaveats = false;
            HasTracking = tracking?.HasTracking == true;
            if (tracking == null || !HasTracking)
            {
                HeaderText = string.Empty;
                OverallText = string.Empty;
                OverallSymbol = string.Empty;
                SalesTitle = SalesText = ProfitabilityTitle = ProfitabilityText = string.Empty;
                IsEarly = false;
                return;
            }

            OverallText = PrevRules.ColorWord(tracking.color);
            OverallSymbol = PrevRules.ColorSymbol(tracking.color);
            OverallColor = PrevRules.ColorOf(tracking.color);

            var window = tracking.window;
            // « jour {dayIndex} sur {days} », aujourd'hui compris (§ 20.8) ; sans dayIndex, le nom seul.
            var periodName = tracking.period?.name ?? tracking.period?.periodKey ?? "Période";
            HeaderText = window?.DayText is { Length: > 0 } day ? $"{periodName} · {day}" : periodName;

            foreach (var line in tracking.FollowUpLines())
            {
                line.Currency = currency;
                Lines.Add(line);
            }

            var sales = tracking.sales;
            SalesTitle = PrevRules.SalesStatusText(sales?.status);
            SalesColor = PrevRules.ColorOf(sales?.color);
            SalesText = sales == null
                ? string.Empty
                : $"Attendu à ce jour {SiteCurrency.FormatCents(sales.expected, null, currency)} · réel {SiteCurrency.FormatCents(sales.actual, null, currency)}"
                  + (sales.gap is { } gap && sales.status != "none" ? $" · écart {Percent(gap)}" : string.Empty);

            var profit = tracking.profitability;
            ProfitabilityTitle = PrevRules.ProfitabilityText(profit?.status);
            ProfitabilityColor = PrevRules.ColorOf(profit?.color);
            ProfitabilityText = profit == null
                ? string.Empty
                : $"Résultat à ce jour {SiteCurrency.FormatCents(profit.resultToDate, null, currency)} · projeté {SiteCurrency.FormatCents(profit.projectedResult, null, currency)}"
                  + $" · point mort {(profit.breakEvenSales is { } breakEven ? SiteCurrency.FormatCents(breakEven, null, currency) : "non calculable")}";

            IsEarly = sales?.early == true || profit?.early == true;

            foreach (var code in tracking.caveats.Distinct())
            {
                if (code == "EARLY_IN_PERIOD" && IsEarly)
                    continue;
                Caveats.Add(PrevRules.CaveatText(code));
            }
            HasCaveats = Caveats.Count > 0;
        }

        private static string Percent(double ratio)
        {
            var value = Math.Round(ratio * 100, MidpointRounding.AwayFromZero);
            return value > 0 ? $"+{value:0} %" : $"{value:0} %";
        }
    }
}
