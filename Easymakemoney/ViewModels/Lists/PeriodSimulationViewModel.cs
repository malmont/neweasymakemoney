using Easymakemoney.Converters;
using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;
using Easymakemoney.Utilities;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// Simulateur d'une période : le gérant bouge le prix, une promotion ou la publicité et voit l'effet aussitôt.
    /// Rien n'est enregistré, sauf s'il ajoute la publicité simulée à son budget.
    /// </summary>
    public partial class PeriodSimulationViewModel : BaseViewModel
    {
        private readonly ISimulationService _simulationService;
        private readonly IPeriodBudgetService _budgetService;
        private readonly IDialogService _dialogService;
        private CancellationTokenSource? _pending;
        private int _requestVersion;

        public PeriodSimulationViewModel(ISimulationService simulationService, IPeriodBudgetService budgetService, IDialogService dialogService)
        {
            _simulationService = simulationService;
            _budgetService = budgetService;
            _dialogService = dialogService;
        }

        public int PeriodId { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSimulation))]
        private PeriodSimulation? _simulation;

        public bool HasSimulation => Simulation != null;

        public ObservableCollection<SimulationRow> Rows { get; } = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PriceText))]
        private double _pricePercent;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PromotionText))]
        private double _promotionPercent;

        [ObservableProperty]
        private string? _advertisingText;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasError))]
        private string? _errorText;

        public bool HasError => !string.IsNullOrEmpty(ErrorText);

        [ObservableProperty]
        private bool _canSaveAdvertising;

        public string PriceText => PricePercent switch
        {
            0 => "Prix de vente inchangés",
            > 0 => $"Prix de vente : +{Utilities.FigureTexts.Percent(PricePercent, "0")}",
            _ => $"Prix de vente : −{Utilities.FigureTexts.Percent(Math.Abs(PricePercent), "0")}",
        };

        /// <summary>Articles visés par la promotion (conseil du guide) ; vide : tout le stock restant.</summary>
        private List<int> _promotionProductIds = new();

        public string PromotionText => PromotionPercent == 0
            ? "Aucune promotion"
            : _promotionProductIds.Count == 0
                ? $"Promotion de {Utilities.FigureTexts.Percent(PromotionPercent, "0")} sur le stock restant"
                : $"Promotion de {Utilities.FigureTexts.Percent(PromotionPercent, "0")} sur {(_promotionProductIds.Count == 1 ? "1 article choisi" : $"{_promotionProductIds.Count} articles choisis")}";

        /// <summary>Promotion préparée par un conseil : seulement sur les articles du conseil.</summary>
        public void PresetPromotion(double percent, IReadOnlyCollection<int> productIds)
        {
            _promotionProductIds = productIds.Distinct().ToList();
            PromotionPercent = Math.Round(Math.Clamp(percent, 0, 50));
            OnPropertyChanged(nameof(PromotionText));
        }

        public async Task StartAsync()
        {
            if (Simulation == null)
                await RunAsync();
        }

        partial void OnPricePercentChanged(double value)
        {
            var rounded = Math.Round(value);
            if (rounded != value)
            {
                PricePercent = rounded;
                return;
            }
            Schedule();
        }

        partial void OnPromotionPercentChanged(double value)
        {
            var rounded = Math.Round(value);
            if (rounded != value)
            {
                PromotionPercent = rounded;
                return;
            }
            Schedule();
        }

        partial void OnAdvertisingTextChanged(string? value) => Schedule();

        [RelayCommand]
        private void Reset()
        {
            AdvertisingText = null;
            _promotionProductIds.Clear();
            PromotionPercent = 0;
            PricePercent = 0;
            OnPropertyChanged(nameof(PromotionText));
            Schedule();
        }

        /// <summary>Attend que le gérant ait fini de bouger un curseur avant de relancer le calcul.</summary>
        private void Schedule()
        {
            _pending?.Cancel();
            var pending = _pending = new CancellationTokenSource();
            _ = Task.Delay(450, pending.Token).ContinueWith(
                _ => MainThread.BeginInvokeOnMainThread(async () => await RunAsync()),
                pending.Token, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
        }

        private long AdvertisingDeltaCents() =>
            DecimalInputConverter.Parse(AdvertisingText) is { } amount && amount > 0 ? MoneyHelper.ToCents(amount) : 0;

        /// <summary>Relance le calcul tout de suite, sans attendre la fin du mouvement d'un curseur (utilisé par les tests).</summary>
        public Task RunSimulationAsync() => RunAsync();

        private async Task RunAsync()
        {
            if (PeriodId <= 0)
                return;

            var advertising = AdvertisingDeltaCents();
            var levers = CurrentLevers();
            Comment = null; // l'avis portait sur les anciens leviers

            var version = ++_requestVersion;
            IsBusy = true;
            try
            {
                var simulation = await _simulationService.SimulateAsync(PeriodId, levers);
                if (version != _requestVersion)
                    return; // une réponse plus récente arrive

                Simulation = simulation;
                ErrorText = null;
                Rows.Clear();
                foreach (var row in simulation.Rows())
                    Rows.Add(row);
                CanSaveAdvertising = advertising > 0;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                if (version == _requestVersion)
                    ErrorText = ex is ApiException api ? api.Message : "Simulation impossible pour le moment.";
            }
            finally
            {
                if (version == _requestVersion)
                    IsBusy = false;
            }
        }

        private SimulationLevers CurrentLevers()
        {
            var advertising = AdvertisingDeltaCents();
            return new SimulationLevers
            {
                pricePercent = PricePercent == 0 ? null : PricePercent,
                promotion = PromotionPercent == 0
                    ? null
                    : _promotionProductIds.Count == 0
                        ? new SimulationPromotion { percent = PromotionPercent, scope = "all" }
                        : new SimulationPromotion { percent = PromotionPercent, scope = "products", productIds = _promotionProductIds.ToList() },
                advertisingDelta = advertising == 0 ? null : advertising,
            };
        }

        /// <summary>Affiche la définition d'une ligne du tableau (titre touché).</summary>
        [RelayCommand]
        private async Task ShowHelp(SimulationRow? row)
        {
            if (row == null || string.IsNullOrEmpty(row.Help))
                return;
            await _dialogService.ShowInfoAsync(row.Help, row.Label);
        }

        // ----- avis du guide -----

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasComment))]
        private SimulationComment? _comment;

        public bool HasComment => Comment != null;

        public ObservableCollection<SimulationCandidate> Candidates { get; } = new();

        [ObservableProperty]
        private bool _isCommenting;

        /// <summary>Demande l'avis du guide sur les leviers actuels (appel synchrone, jusqu'à 30 secondes).</summary>
        [RelayCommand]
        private async Task AskGuide()
        {
            if (PeriodId <= 0 || IsCommenting)
                return;

            IsCommenting = true;
            try
            {
                var comment = await _simulationService.CommentAsync(PeriodId, CurrentLevers());
                Comment = comment;
                Candidates.Clear();
                foreach (var candidate in comment.candidates.OrderByDescending(candidate => candidate.IsRecommended))
                    Candidates.Add(candidate);
            }
            catch (ApiException ex) when (ex.ApiError.Code == "COMMENT_LIMIT")
            {
                await _dialogService.ShowInfoAsync("Le guide a déjà donné 10 avis aujourd'hui. Réessayez demain.");
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
            }
            finally
            {
                IsCommenting = false;
            }
        }

        /// <summary>Applique au budget de la période le prévu d'une répartition (après confirmation).</summary>
        [RelayCommand]
        private async Task ApplyCandidate(SimulationCandidate? candidate)
        {
            if (candidate == null || candidate.planned.Count == 0 || PeriodId <= 0)
                return;

            var confirmed = await _dialogService.ConfirmAsync(
                "Appliquer au budget",
                $"Le prévu de la période deviendra : {candidate.PlannedText}.",
                "Appliquer", "Annuler");
            if (!confirmed)
                return;

            try
            {
                await _budgetService.SaveLinesAsync(PeriodId, candidate.planned);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
                return;
            }

            await _dialogService.ShowInfoAsync("Budget de la période mis à jour.");
            await RunAsync();
        }

        /// <summary>Ajoute la publicité simulée au prévu « Publicité » de la période (seule écriture de cet écran, après confirmation).</summary>
        [RelayCommand]
        private async Task SaveAdvertising()
        {
            var advertising = AdvertisingDeltaCents();
            var plannedAdvertising = Simulation?.plannedToSave?.lines.FirstOrDefault(line => line.category == "advertising")?.planned ?? 0;
            if (advertising <= 0 || PeriodId <= 0)
                return;

            var newPlanned = plannedAdvertising + advertising;
            var confirmed = await _dialogService.ConfirmAsync(
                "Ajouter au budget",
                $"Le prévu « Publicité » de la période passera à {Simulation!.Money(newPlanned)}.",
                "Ajouter", "Annuler");
            if (!confirmed)
                return;

            try
            {
                await _budgetService.SavePlannedAsync(PeriodId, "advertising", newPlanned);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
                return;
            }

            AdvertisingText = null;
            await _dialogService.ShowInfoAsync("Budget publicité mis à jour.");
        }
    }
}
