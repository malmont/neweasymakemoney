using System.Net;
using Easymakemoney.Converters;
using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// « Prévisions » en trois parties, comme le web (lot PREV-CLAIR) : « Mon plan » (le plan suivi, une carte par période, une carte
    /// par mois avec le réel en gros et l'écart en mots, lot LISIBILITÉ F), « Puis-je dépenser ? » (grisé avec une explication sans plan) et « Nouveau plan » (écran à
    /// part, par périodes). Le suivi au jour le jour est dans le tableau de bord de la période (lien « Suivre la période en cours »).
    /// Le verdict d'une dépense et ses impacts sont toujours ceux du serveur, montrés tels quels.
    /// </summary>
    public partial class PrevPlanViewModel : BaseViewModel
    {
        private readonly IPrevService _prevService;
        private readonly IDialogService _dialogService;

        public PrevPlanViewModel(IPrevService prevService, IDialogService dialogService)
        {
            _prevService = prevService;
            _dialogService = dialogService;
            SpendCategoryLabels = PrevRules.SpendCategories.Select(PrevRules.CategoryLabel).ToList();
        }

        /// <summary>Aujourd'hui (point d'entrée des tests).</summary>
        public Func<DateTime> Today { get; set; } = () => DateTime.Today;

        public string EstimatesText => PrevRules.EstimatesText;

        /// <summary>Ouverture d'un autre écran (point d'entrée des tests).</summary>
        public Func<string, Task> NavigateAsync { get; set; } = route => Shell.Current?.GoToAsync(route) ?? Task.CompletedTask;

        /// <summary>« Nouveau plan » : les périodes, puis trois scénarios à choisir et valider (le gérant valide, jamais l'IA).</summary>
        [RelayCommand]
        private Task OpenProposals() => NavigateAsync("PrevProposalsPage");

        /// <summary>« Suivre la période en cours → » : le tableau de bord de la période en cours, qui porte le suivi du plan.</summary>
        [RelayCommand]
        private Task OpenCurrentPeriod() => NavigateAsync(nameof(DashBoardCollectionPage));

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNoPlan))]
        [NotifyPropertyChangedFor(nameof(SpendNeedsPlan))]
        private bool _isLoaded;

        // --- Mon plan ---

        /// <summary>Périodes du plan, une carte chacune : suivie, ou prévue par un plan plus récent, avec ses achats prévus et mises en garde.</summary>
        public ObservableCollection<PrevPlanPeriodRow> PlanPeriods { get; } = new();

        /// <summary>Mois des plans suivis, toutes périodes bout à bout, une carte chacun : réel, prévu à ce jour, écart en mots.</summary>
        public ObservableCollection<PrevPlanMonthRow> Months { get; } = new();

        [ObservableProperty]
        private bool _hasMonths;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPlan))]
        [NotifyPropertyChangedFor(nameof(HasNoPlan))]
        [NotifyPropertyChangedFor(nameof(SpendNeedsPlan))]
        private PrevCurrentPlan? _currentPlan;

        public bool HasPlan => CurrentPlan != null;

        /// <summary>
        /// « En bref » en tête de « Mon plan » : clé « summary » des réponses déjà lues (mois du plan, sinon plan suivi) ;
        /// null = rien d'affiché.
        /// </summary>
        [ObservableProperty]
        private PrevSummary? _summary;

        /// <summary>Lecture faite, aucun plan en cours : on renvoie à « Nouveau plan ».</summary>
        public bool HasNoPlan => IsLoaded && !HasPlan;

        public string NoPlanText => PrevRules.ReasonText("NO_PLAN");

        /// <summary>« Plan n° 2, validé le 13/12/2026 ».</summary>
        [ObservableProperty]
        private string _planText = string.Empty;

        /// <summary>« Du 13/12/2026 au 31/05/2027 · c'est le plan que l'appli suit en ce moment ».</summary>
        [ObservableProperty]
        private string _planSubtitleText = string.Empty;

        /// <summary>Ancien plan en mois : une phrase ; vide sinon.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPlanScope))]
        private string _planScopeText = string.Empty;

        public bool HasPlanScope => PlanScopeText.Length > 0;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPending))]
        private string _pendingText = string.Empty;

        public bool HasPending => PendingText.Length > 0;

        /// <summary>Dernier jour couvert par un plan suivi : borne de la date d'une dépense.</summary>
        private string? _lastPlannedDay;

        // --- Puis-je dépenser ? ---

        public IReadOnlyList<string> SpendCategoryLabels { get; }

        [ObservableProperty]
        private string? _spendAmountText;

        [ObservableProperty]
        private int _spendCategoryIndex = -1;

        [ObservableProperty]
        private DateTime _spendDate = DateTime.Today;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasAmountError))]
        private string _amountError = string.Empty;

        public bool HasAmountError => AmountError.Length > 0;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasCategoryError))]
        private string _categoryError = string.Empty;

        public bool HasCategoryError => CategoryError.Length > 0;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasDateError))]
        private string _dateError = string.Empty;

        public bool HasDateError => DateError.Length > 0;

        /// <summary>Fermé au directeur de groupe entré dans la boutique (le serveur refuse : dépense d'unités du commerçant).</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowSpendForm))]
        private bool _isSpendClosed;

        /// <summary>Formulaire utilisable : un plan en cours, et pas fermé au directeur entré ni à l'agence.</summary>
        public bool ShowSpendForm => HasPlan && !IsSpendClosed;

        /// <summary>Sans plan, le formulaire reste visible mais grisé, avec l'explication.</summary>
        public bool SpendNeedsPlan => IsLoaded && !HasPlan;

        public string SpendNeedsPlanText => "Il faut d'abord un plan en cours : la question se pose sur ses budgets. Faites-en un dans « Nouveau plan ».";

        public string SpendClosedText => "« Puis-je dépenser ? » est réservé au gérant de la boutique.";

        [ObservableProperty]
        private bool _isChecking;

        /// <summary>Une demande est partie sans réponse (coupure) : aucune relance automatique, seulement « Relancer quand même ».</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanCheckSpend))]
        private bool _isUncertain;

        /// <summary>Le bouton « Vérifier » se cache pendant une issue incertaine : seul « Relancer quand même » renvoie la même question.</summary>
        public bool CanCheckSpend => !IsUncertain;

        // Changer la dépense en fait une autre question : l'issue incertaine de la précédente ne bloque plus.
        partial void OnSpendAmountTextChanged(string? value) => IsUncertain = false;
        partial void OnSpendCategoryIndexChanged(int value) => IsUncertain = false;
        partial void OnSpendDateChanged(DateTime value) => IsUncertain = false;

        public string UncertainText => "La réponse n'est pas arrivée. La vérification a peut-être été faite (1 crédit IA) : relancez seulement si vous le voulez.";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSpendResult))]
        private PrevSpendResult? _spendResult;

        public bool HasSpendResult => SpendResult != null;

        /// <summary>Impacts servis (§ 20.9), dans l'ordre, tels quels ; vides avec un serveur d'avant (les lignes avant → après restent).</summary>
        public ObservableCollection<PrevSpendImpactRow> SpendImpacts { get; } = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSpendRows))]
        private bool _hasImpacts;

        public bool HasSpendRows => !HasImpacts;

        public ObservableCollection<PrevSpendRow> SpendRows { get; } = new();

        public ObservableCollection<string> SpendCaveats { get; } = new();

        [ObservableProperty]
        private string _verdictText = string.Empty;

        [ObservableProperty]
        private string _verdictSymbol = string.Empty;

        [ObservableProperty]
        private Color _verdictColor = PrevRules.ColorOf(null);

        [ObservableProperty]
        private string _spendBudgetText = string.Empty;

        partial void OnCurrentPlanChanged(PrevCurrentPlan? value) => OnPropertyChanged(nameof(ShowSpendForm));

        public async Task LoadAsync()
        {
            if (IsBusy)
                return;

            IsBusy = true;
            try
            {
                var plan = await _prevService.GetCurrentPlanAsync();
                var months = plan == null ? null : await ReadMonthsAsync();
                ApplyPlan(plan, months, SiteCurrency.CurrentCurrency);
                IsLoaded = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private Task Refresh() => LoadAsync();

        /// <summary>
        /// Les mois du plan complètent « Mon plan » sans le conditionner : une lecture refusée (agence, 403) ou en échec laisse la
        /// section cachée, sans fenêtre d'erreur.
        /// </summary>
        private async Task<PrevPlanMonths?> ReadMonthsAsync()
        {
            try
            {
                return await _prevService.GetPlanMonthsAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                return null;
            }
        }

        private void ApplyPlan(PrevCurrentPlan? plan, PrevPlanMonths? months, string? currency)
        {
            PlanPeriods.Clear();
            Months.Clear();
            CurrentPlan = plan;
            Summary = plan == null ? null : months?.summary ?? plan.summary;
            _lastPlannedDay = PrevPeriodRules.LastPlannedDay(plan, months);
            if (plan == null)
            {
                PlanText = string.Empty;
                PlanSubtitleText = string.Empty;
                PlanScopeText = string.Empty;
                PendingText = string.Empty;
                HasMonths = false;
                return;
            }

            PlanText = PrevPeriodRules.PlanTitle(plan);
            PlanSubtitleText = PrevPeriodRules.PlanSubtitle(plan);
            PlanScopeText = PrevPeriodRules.PlanScopeText(plan);
            PendingText = plan.pending is { } pending
                ? $"Du {PrevRules.Range(pending.from, pending.to)} : budgets écrits à la création de la période."
                : string.Empty;
            foreach (var row in PrevPeriodRules.PeriodRows(plan, currency))
                PlanPeriods.Add(row);
            foreach (var row in PrevPeriodRules.MonthRows(months, plan, currency))
                Months.Add(row);
            HasMonths = Months.Count > 0;
        }

        [RelayCommand]
        private Task CheckSpend() => IsUncertain ? Task.CompletedTask : RunSpendAsync();

        /// <summary>Geste voulu du gérant après une issue incertaine ; jamais déclenché tout seul.</summary>
        [RelayCommand]
        private Task RetrySpend() => RunSpendAsync();

        private async Task RunSpendAsync()
        {
            if (IsChecking || !ShowSpendForm)
                return;

            var category = SpendCategoryIndex >= 0 && SpendCategoryIndex < PrevRules.SpendCategories.Count
                ? PrevRules.SpendCategories[SpendCategoryIndex]
                : null;
            var cents = DecimalInputConverter.Parse(SpendAmountText) is { } amount ? MoneyHelper.ToCents(amount) : (long?)null;
            var (body, problems) = PrevRules.SpendBody(cents, category, SpendDate, Today(), _lastPlannedDay ?? CurrentPlan?.to);
            ShowProblems(problems);
            if (body == null)
                return;

            IsChecking = true;
            IsUncertain = false;
            try
            {
                var result = await _prevService.CheckSpendAsync(body);
                ApplySpend(result);
            }
            catch (ApiException ex) when (ex.ApiError.Code == "NO_CONNECTION")
            {
                Debug.WriteLine(ex);
                IsUncertain = true;
            }
            catch (ApiException ex)
            {
                Debug.WriteLine(ex);
                await HandleSpendErrorAsync(ex);
            }
            catch (Exception ex) when (ex is TaskCanceledException or HttpRequestException)
            {
                Debug.WriteLine(ex);
                IsUncertain = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
            }
            finally
            {
                IsChecking = false;
            }
        }

        private void ShowProblems(IReadOnlyDictionary<string, string> problems)
        {
            AmountError = problems.TryGetValue("amount", out var amount) ? amount : string.Empty;
            CategoryError = problems.TryGetValue("category", out var category) ? category : string.Empty;
            DateError = problems.TryGetValue("date", out var date) ? date : string.Empty;
        }

        private void ApplySpend(PrevSpendResult result)
        {
            var currency = SiteCurrency.CurrentCurrency;
            SpendResult = result;
            VerdictText = PrevRules.VerdictText(result.Verdict);
            VerdictSymbol = PrevRules.VerdictSymbol(result.Verdict);
            VerdictColor = PrevRules.VerdictColor(result.Verdict);

            // Les impacts du serveur, tels quels et dans l'ordre ; sans eux (serveur d'avant), le budget du poste et les lignes avant → après.
            SpendImpacts.Clear();
            foreach (var row in PrevPeriodRules.ImpactRows(result.impacts, currency))
                SpendImpacts.Add(row);
            HasImpacts = SpendImpacts.Count > 0;

            SpendBudgetText = HasImpacts
                ? string.Empty
                : result.budget is { } budget
                    ? $"Budget du poste {SiteCurrency.FormatCents(budget.planned, null, currency)} · déjà dépensé {SiteCurrency.FormatCents(budget.actual, null, currency)} · reste {SiteCurrency.FormatCents(budget.remaining, null, currency)}"
                      + (result.beyondPlan > 0 ? $" · au-delà du plan de {SiteCurrency.FormatCents(result.beyondPlan, null, currency)}" : string.Empty)
                    : result.beyondPlan > 0 ? $"Au-delà du plan de {SiteCurrency.FormatCents(result.beyondPlan, null, currency)}" : string.Empty;

            SpendRows.Clear();
            if (!HasImpacts)
            {
                foreach (var row in PrevRules.SpendRows(result, currency))
                    SpendRows.Add(row);
            }

            SpendCaveats.Clear();
            foreach (var caveat in result.caveats.Distinct())
                SpendCaveats.Add(PrevRules.CaveatText(caveat));
        }

        private async Task HandleSpendErrorAsync(ApiException ex)
        {
            var code = ex.ApiError.Code;
            if (ex.StatusCode == HttpStatusCode.UnprocessableEntity && ex.ApiError.Errors.Count > 0)
            {
                ShowProblems(ex.ApiError.Errors
                    .GroupBy(error => error.Path)
                    .ToDictionary(group => group.Key, group => group.First().Message));
                return;
            }

            if (ex.StatusCode == HttpStatusCode.Forbidden && code is not ("AI_NOT_INCLUDED"))
            {
                IsSpendClosed = true;
                return;
            }

            if (code == "PLAN_OUTDATED")
            {
                SpendResult = null;
                await _dialogService.ShowInfoAsync(PrevRules.RefusalText(code)!, "Puis-je dépenser ?");
                await LoadAsync();
                return;
            }

            if (code == "NO_PLAN")
            {
                SpendResult = null;
                await _dialogService.ShowInfoAsync(PrevRules.RefusalText(code)!, "Puis-je dépenser ?");
                await LoadAsync();
                return;
            }

            if (PrevRules.RefusalText(code) is { } text)
            {
                await _dialogService.ShowInfoAsync(text, "Puis-je dépenser ?");
                return;
            }

            await _dialogService.ShowErrorAsync(ex);
        }
    }
}
