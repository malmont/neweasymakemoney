using System.Net;
using Easymakemoney.Converters;
using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// « Mon plan » (lot PREV-M, essentiel) : le plan suivi en lecture (budgets par période), « Est-ce que je peux
    /// dépenser… ? » et « Me faire proposer des budgets ». Le suivi de la période en cours contre le plan est dans le tableau
    /// de bord de la période (lien « Suivre la période en cours »). Le verdict d'une dépense est toujours celui du serveur.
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

        /// <summary>« Proposez-moi des budgets » : trois scénarios à choisir et confirmer (le gérant valide, jamais l'IA).</summary>
        [RelayCommand]
        private Task OpenProposals() => NavigateAsync("PrevProposalsPage");

        /// <summary>« Suivre la période en cours → » : le tableau de bord de la période en cours, qui porte le suivi du plan.</summary>
        [RelayCommand]
        private Task OpenCurrentPeriod() => NavigateAsync(nameof(DashBoardCollectionPage));

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNoPlan))]
        private bool _isLoaded;

        // --- Plan suivi ---

        public ObservableCollection<PrevPlanBudget> Budgets { get; } = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPlan))]
        [NotifyPropertyChangedFor(nameof(HasNoPlan))]
        private PrevCurrentPlan? _currentPlan;

        public bool HasPlan => CurrentPlan != null;

        /// <summary>Lecture faite, aucun plan validé : on explique où le préparer.</summary>
        public bool HasNoPlan => IsLoaded && !HasPlan;

        public string NoPlanText => PrevRules.ReasonText("NO_PLAN");

        [ObservableProperty]
        private string _planText = string.Empty;

        [ObservableProperty]
        private string _pendingText = string.Empty;

        // --- Est-ce que je peux dépenser… ? ---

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

        public bool ShowSpendForm => HasPlan && !IsSpendClosed;

        public string SpendClosedText => "« Est-ce que je peux dépenser… ? » est réservé au gérant de la boutique.";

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

        public string UncertainText => "La réponse n'est pas arrivée. La vérification a peut-être été faite (1 unité d'IA) : relancez seulement si vous le voulez.";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSpendResult))]
        private PrevSpendResult? _spendResult;

        public bool HasSpendResult => SpendResult != null;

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
                ApplyPlan(plan, SiteCurrency.CurrentCurrency);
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

        private void ApplyPlan(PrevCurrentPlan? plan, string? currency)
        {
            Budgets.Clear();
            CurrentPlan = plan;
            if (plan == null)
            {
                PlanText = string.Empty;
                PendingText = string.Empty;
                return;
            }

            PlanText = $"Plan version {plan.version}, du {PrevRules.Range(plan.from, plan.to)}";
            PendingText = plan.pending is { } pending
                ? $"Du {PrevRules.Range(pending.from, pending.to)} : budgets écrits à la création de la période."
                : string.Empty;
            foreach (var budget in plan.budgets)
            {
                budget.Currency = currency;
                Budgets.Add(budget);
            }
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
            var (body, problems) = PrevRules.SpendBody(cents, category, SpendDate, Today(), CurrentPlan?.to);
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

            SpendBudgetText = result.budget is { } budget
                ? $"Budget du poste {SiteCurrency.FormatCents(budget.planned, null, currency)} · déjà dépensé {SiteCurrency.FormatCents(budget.actual, null, currency)} · reste {SiteCurrency.FormatCents(budget.remaining, null, currency)}"
                  + (result.beyondPlan > 0 ? $" · au-delà du plan {SiteCurrency.FormatCents(result.beyondPlan, null, currency)}" : string.Empty)
                : result.beyondPlan > 0 ? $"Au-delà du plan {SiteCurrency.FormatCents(result.beyondPlan, null, currency)}" : string.Empty;

            SpendRows.Clear();
            foreach (var row in PrevRules.SpendRows(result, currency))
                SpendRows.Add(row);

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
                await _dialogService.ShowInfoAsync(PrevRules.RefusalText(code)!, "Mon plan");
                await LoadAsync();
                return;
            }

            if (code == "NO_PLAN")
            {
                SpendResult = null;
                await _dialogService.ShowInfoAsync(PrevRules.RefusalText(code)!, "Mon plan");
                await LoadAsync();
                return;
            }

            if (PrevRules.RefusalText(code) is { } text)
            {
                await _dialogService.ShowInfoAsync(text, "Mon plan");
                return;
            }

            await _dialogService.ShowErrorAsync(ex);
        }
    }
}
