using System.Globalization;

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
        /// <summary>Postes prévus par le plan (barre réel / prévu).</summary>
        public ObservableCollection<PrevTrackingLine> Lines { get; } = new();

        /// <summary>
        /// Lot LISIBILITÉ C : postes que le plan n'a pas prévus, repliés sous « Autres postes (non prévus) » ; ceux où quelque chose
        /// a été dépensé gardent leur carte, les autres tiennent sur une ligne (<see cref="UnspentOtherText"/>).
        /// </summary>
        public ObservableCollection<PrevTrackingLine> OtherLines { get; } = new();

        /// <summary>Postes non prévus où rien n'a été dépensé (une seule ligne dans le bloc replié).</summary>
        public List<PrevTrackingLine> UnspentLines { get; } = new();

        public string OtherTitle => FigureTexts.OtherPosts;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(OtherToggleText))]
        private bool _isOtherOpen;

        /// <summary>« ▸ Autres postes (non prévus) » fermé, « ▾ … » ouvert.</summary>
        public string OtherToggleText => $"{(IsOtherOpen ? "▾" : "▸")} {FigureTexts.OtherPosts}";

        [ObservableProperty]
        private bool _hasOthers;

        [ObservableProperty]
        private string _unspentOtherText = string.Empty;

        [ObservableProperty]
        private bool _hasUnspentOthers;

        [RelayCommand]
        private void ToggleOther() => IsOtherOpen = !IsOtherOpen;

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

        /// <summary>Lot TABLEAU-PERIODE : ligne « Projection prudente… » sous la rentabilité quand la projection vient du plan.</summary>
        [ObservableProperty]
        private bool _hasProjectionNote;

        public string ProjectionNoteText => PrevRules.ProjectionFromPlanText;

        [ObservableProperty]
        private bool _hasCaveats;

        /// <summary>Rien à suivre (null, sans plan, hors du plan) : la section se cache, rien d'autre ne change.</summary>
        public void Apply(PrevTracking? tracking, string? currency)
        {
            Lines.Clear();
            OtherLines.Clear();
            UnspentLines.Clear();
            Caveats.Clear();
            HasCaveats = false;
            HasOthers = false;
            IsOtherOpen = false;
            UnspentOtherText = string.Empty;
            HasUnspentOthers = false;
            HasTracking = tracking?.HasTracking == true;
            if (tracking == null || !HasTracking)
            {
                HeaderText = string.Empty;
                OverallText = string.Empty;
                OverallSymbol = string.Empty;
                SalesTitle = SalesText = ProfitabilityTitle = ProfitabilityText = string.Empty;
                IsEarly = false;
                HasProjectionNote = false;
                return;
            }

            OverallText = PrevRules.ColorWord(tracking.color);
            OverallSymbol = PrevRules.ColorSymbol(tracking.color);
            OverallColor = PrevRules.ColorOf(tracking.color);

            HeaderText = Header(tracking);

            var unspent = new List<string>();
            foreach (var line in tracking.FollowUpLines())
            {
                line.Currency = currency;
                if (!line.IsUnplanned)
                    Lines.Add(line);
                else if (line.actual != 0)
                    OtherLines.Add(line);
                else
                {
                    UnspentLines.Add(line);
                    unspent.Add(line.Title.ToLower(CultureInfo.GetCultureInfo("fr-FR")));
                }
            }
            UnspentOtherText = unspent.Count > 0 ? $"Non prévus par le plan : {string.Join(", ", unspent)} (rien dépensé)." : string.Empty;
            HasUnspentOthers = unspent.Count > 0;
            HasOthers = OtherLines.Count > 0 || HasUnspentOthers;

            var sales = tracking.sales;
            SalesTitle = PrevRules.SalesTitle(tracking);
            SalesColor = tracking.Badge("sales") is { label: { } salesLabel } && !string.IsNullOrWhiteSpace(salesLabel)
                ? tracking.Badge("sales")!.StateColor
                : PrevRules.ColorOf(sales?.color);
            SalesText = sales == null
                ? string.Empty
                : $"Attendu à ce jour {SiteCurrency.FormatCents(sales.expected, null, currency)} · réel {SiteCurrency.FormatCents(sales.actual, null, currency)}"
                  + (sales.gap is { } gap && sales.status != "none" ? $" · écart {Percent(gap)}" : string.Empty);

            var profit = tracking.profitability;
            ProfitabilityTitle = PrevRules.ProfitabilityText(profit?.status);
            ProfitabilityColor = PrevRules.ColorOf(profit?.color);
            ProfitabilityText = profit == null
                ? string.Empty
                : $"{ResultToDateTitle(profit)} {SiteCurrency.FormatCents(profit.resultToDate, null, currency)} · projeté {SiteCurrency.FormatCents(profit.projectedResult, null, currency)}"
                  + $" · point mort {(profit.breakEvenSales is { } breakEven ? SiteCurrency.FormatCents(breakEven, null, currency) : "non calculable")}";

            IsEarly = sales?.early == true || profit?.early == true;
            HasProjectionNote = profit != null && PrevRules.IsProjectionFromPlan(tracking);

            foreach (var code in tracking.caveats.Distinct())
            {
                if (code == "EARLY_IN_PERIOD" && IsEarly)
                    continue;
                if (code == PrevRules.ProjectionFromPlan && HasProjectionNote)
                    continue;
                Caveats.Add(PrevRules.CaveatText(code));
            }
            HasCaveats = Caveats.Count > 0;
        }

        /// <summary>
        /// En-tête du suivi (lot LISIBILITÉ C) : window.label du serveur tel quel ; sans lui, le nom lisible de la période, puis
        /// « Jour N du plan sur M » (aujourd'hui compris, § 20.8) et « période de P jours » quand ils se calculent.
        /// </summary>
        public static string Header(PrevTracking tracking)
        {
            var window = tracking.window;
            if (!string.IsNullOrWhiteSpace(window?.label))
                return window.label.Trim();

            var parts = new List<string> { tracking.period?.Label ?? "Période" };
            if (window?.DayText is { Length: > 0 } day)
            {
                parts.Add(day);
                if (tracking.period?.Days is { } days)
                    parts.Add(FigureTexts.PeriodDays(days));
            }
            return string.Join(" · ", parts);
        }

        /// <summary>« Résultat depuis le début du plan (13/12/2026) » quand le serveur donne le premier jour compté, sinon « Résultat à ce jour ».</summary>
        public static string ResultToDateTitle(PrevProfitability profit) =>
            profit.Since is { } since ? $"Résultat depuis le début du plan ({PrevRules.Day(since)})" : "Résultat à ce jour";

        private static string Percent(double ratio)
        {
            var value = Math.Round(ratio * 100, MidpointRounding.AwayFromZero);
            return value > 0 ? "+" + Utilities.FigureTexts.Percent(value, "0") : Utilities.FigureTexts.Percent(value, "0");
        }
    }
}
