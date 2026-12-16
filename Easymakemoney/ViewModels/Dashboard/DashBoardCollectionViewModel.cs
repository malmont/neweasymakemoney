// Code antérieur aux annotations de nullité : avertissements coupés ici, sans effet sur l'exécution.
#nullable disable warnings


using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Dashboard
{
    public partial class DashBoardCollectionViewModel:BaseViewModel
    {
        /// <summary>Navigation (point d'entrée des tests).</summary>
        public Func<string, Task> NavigateAsync { get; set; } = route => Shell.Current?.GoToAsync(route) ?? Task.CompletedTask;

        /// <summary>Navigation avec des objets en paramètres (point d'entrée des tests).</summary>
        public Func<string, IDictionary<string, object>, Task> NavigateWithAsync { get; set; } =
            (route, parameters) => Shell.Current?.GoToAsync(route, parameters) ?? Task.CompletedTask;

        /// <summary>Défilement jusqu'à un poste du « Suivi du plan » (branché par la page ; point d'entrée des tests).</summary>
        public Func<string, Task> ScrollToPlanAsync { get; set; } = _ => Task.CompletedTask;

        /// <summary>Période demandée à l'ouverture (code d'écran « periode ») ; 0 = la période en cours.</summary>
        public int RequestedPeriodId { get; set; }

        private readonly GetDashBoardCollectionUseCase _getDashBoardCollectionUseCase;

        private readonly SaveCollectionUseCase _saveCollectionUseCase;

        private readonly GetListCollectionsUseCase _getListCollectionsUseCase;

        private readonly ListNewCollectionViewModel _listNewCollectionViewModel;

        private readonly GetCollectionCloseUseCase _getCollectionCloseUseCase;

        private readonly CollectionFormModel _collectionFormModel;
        private readonly Easymakemoney.UseCase.PeriodResultUseCase.GetPeriodResultUseCase _getPeriodResultUseCase;
        private readonly Easymakemoney.UseCase.PeriodResultUseCase.PeriodUseCase _periodUseCase;
        private readonly IDialogService _dialogService;

        public DashBoardCollectionViewModel(GetDashBoardCollectionUseCase getDashBoardCollectionUseCase,GetListCollectionsUseCase getListCollectionsUseCase,
            SaveCollectionUseCase saveCollectionUseCase, ListNewCollectionViewModel listNewCollectionViewModel,
             CollectionFormModel collectionFormModel,GetCollectionCloseUseCase getCollectionCloseUseCase,
             Easymakemoney.UseCase.PeriodResultUseCase.GetPeriodResultUseCase getPeriodResultUseCase,
             Easymakemoney.UseCase.PeriodResultUseCase.PeriodUseCase periodUseCase,
             IDialogService dialogService)
        {
            _getPeriodResultUseCase = getPeriodResultUseCase;
            _periodUseCase = periodUseCase;
            _collectionFormModel = collectionFormModel;
            _listNewCollectionViewModel = listNewCollectionViewModel;
            _saveCollectionUseCase = saveCollectionUseCase;
            _getListCollectionsUseCase = getListCollectionsUseCase;
            _getDashBoardCollectionUseCase = getDashBoardCollectionUseCase;
            _getCollectionCloseUseCase = getCollectionCloseUseCase;
            _dialogService = dialogService;
        }

       
        public DashBoardCollection _dashBoardCollection ;
        public DashBoardCollection DashBoardCollection
        {
            get => _dashBoardCollection;
            set
            {
                _dashBoardCollection = value;
                OnPropertyChanged(nameof(DashBoardCollection));
                NotifyBudgetState();
            }
        }

        // --- Lot LISIBILITÉ C : budget général caché quand il n'est pas réglé, jargon replié dans « Détails » ---

        /// <summary>Faux quand le serveur dit qu'aucun budget général n'est réglé ; vrai sans ces champs (affichage d'avant).</summary>
        public bool IsBudgetShown => DashBoardCollection?.IsBudgetShown != false;

        /// <summary>
        /// Selon la source : « Remplacer le budget du plan » (plan), « Modifier le budget » (réglé par vous), « Régler le budget de
        /// la période » (aucun) ; sans source (serveur d'avant), comme avant.
        /// </summary>
        public string BudgetButtonText => PeriodBudget?.Source switch
        {
            Easymakemoney.Models.DashbordCollection.BudgetSources.Plan => FigureTexts.ReplacePlanBudget,
            Easymakemoney.Models.DashbordCollection.BudgetSources.Manual => FigureTexts.EditBudget,
            Easymakemoney.Models.DashbordCollection.BudgetSources.None => FigureTexts.SetGeneralBudget,
            _ => IsBudgetShown ? FigureTexts.EditBudget : FigureTexts.SetGeneralBudget,
        };

        // --- Suite du lot LISIBILITÉ C : budget de la période selon sa source (plan, réglé par vous, aucun) ---

        /// <summary>Le budget général de la période affichée.</summary>
        public Easymakemoney.Models.DashbordCollection.BudgetGeneral PeriodBudget => DashBoardCollection?.budgetGeneral;

        /// <summary>Le bloc d'avant (total, dépenses, reste) : seulement sans source servie (serveur d'avant).</summary>
        public bool IsLegacyBudgetShown => IsBudgetShown && PeriodBudget?.HasSource != true;

        /// <summary>Le bloc selon la source : budget du plan (avec ses postes) ou budget réglé par vous.</summary>
        public bool IsSourceBudgetShown => PeriodBudget?.HasSourceFigures == true;

        /// <summary>Le bouton du haut : sans bloc selon la source (aucun budget, ou serveur d'avant) ; sinon le bouton est dans le bloc.</summary>
        public bool IsTopBudgetButtonShown => CanEditBudget && !IsSourceBudgetShown;

        public bool IsSourceBudgetButtonShown => CanEditBudget && IsSourceBudgetShown;

        /// <summary>« Le budget que vous réglez remplace celui du plan pour cette période. » sous « Remplacer le budget du plan ».</summary>
        public bool IsReplacePlanHintShown => CanEditBudget && PeriodBudget?.IsFromPlan == true;

        /// <summary>« Revenir au budget du plan » : toujours montré pour un budget réglé par vous (période ouverte).</summary>
        public bool IsBackToPlanShown => CanEditBudget && PeriodBudget?.IsManual == true;

        private void NotifyBudgetState()
        {
            OnPropertyChanged(nameof(IsBudgetShown));
            OnPropertyChanged(nameof(BudgetButtonText));
            OnPropertyChanged(nameof(PeriodBudget));
            OnPropertyChanged(nameof(IsLegacyBudgetShown));
            OnPropertyChanged(nameof(IsSourceBudgetShown));
            OnPropertyChanged(nameof(IsTopBudgetButtonShown));
            OnPropertyChanged(nameof(IsSourceBudgetButtonShown));
            OnPropertyChanged(nameof(IsReplacePlanHintShown));
            OnPropertyChanged(nameof(IsBackToPlanShown));
        }

        partial void OnIsPeriodChanged(bool value) => NotifyBudgetState();

        /// <summary>Retire le budget réglé à la main (PATCH periodes/{id} {"budget": 0}) : la période revient au budget du plan.</summary>
        [RelayCommand]
        private async Task BackToPlanBudget()
        {
            if (IsBusy || CollectionId <= 0 || !CanEditBudget)
                return;

            var confirmed = await _dialogService.ConfirmAsync(FigureTexts.BackToPlanBudget, FigureTexts.BackToPlanBudgetConfirm, "Confirmer", "Annuler");
            if (!confirmed)
                return;

            try
            {
                await _periodUseCase.UpdateBudgetAsync(CollectionId, 0);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
                return;
            }

            await GetDashBoardCollectionAsync(CollectionId);
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DetailsToggleText))]
        private bool isDetailsOpen;

        /// <summary>« ▸ Détails » fermé, « ▾ Détails » ouvert.</summary>
        public string DetailsToggleText => $"{(IsDetailsOpen ? "▾" : "▸")} {FigureTexts.Details}";

        [RelayCommand]
        private void ToggleDetails() => IsDetailsOpen = !IsDetailsOpen;

        public int CollectionId { get; set; }

    
        public bool _isClosed = false;
        public bool IsClosed
        {
            get => _isClosed;
            set
            {
                _isClosed = value;
                OnPropertyChanged(nameof(IsClosed));
                OnPropertyChanged(nameof(CanClose));
                OnPropertyChanged(nameof(CanReopen));
                OnPropertyChanged(nameof(CanEditBudget));
                NotifyBudgetState();
            }
        }

        public bool _isClosedVisible = false;
        public bool IsClosedVisible
        {
            get => _isClosedVisible;
            set { _isClosedVisible = value; OnPropertyChanged(nameof(IsClosedVisible)); }
        }

         private string _collectionImage;
        public string CollectionImage
        {
            get => _collectionImage;
            set { _collectionImage = value; OnPropertyChanged(nameof(CollectionImage)); }
        }

        [ObservableProperty]
        private string? collectionName;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanClose))]
        [NotifyPropertyChangedFor(nameof(CanReopen))]
        [NotifyPropertyChangedFor(nameof(CloseButtonText))]
        [NotifyPropertyChangedFor(nameof(CanEditBudget))]
        private bool isPeriod;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanClose))]
        private bool isReopened;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPeriodResult))]
        private PeriodResult? periodResult;

        public bool HasPeriodResult => PeriodResult != null;

        // --- Suivi du plan de prévisions (clé « plan » du tableau de bord : période en cours ou finie ; null à venir ou sans plan) ---

        public PlanFollowUpViewModel PlanFollowUp { get; } = new();

        /// <summary>Suivi lu dans la clé « plan » ; null quand il n'y a rien à suivre (rien ne change alors à l'écran).</summary>
        [ObservableProperty]
        private PrevTracking? planTracking;

        /// <summary>« En bref » en tête de l'écran (clé « summary » du bloc « plan ») ; null = rien d'affiché.</summary>
        [ObservableProperty]
        private PrevSummary? planSummary;

        private bool HasFixedCosts => PeriodResult?.HasFixedCosts == true;

        /// <summary>Pastille du compteur affiché sous ce titre (voir PrevRules.DashboardCounter) ; null sans pastille.</summary>
        public PrevBadge? CounterBadge(string counter) =>
            PlanTracking?.Badges.Values.FirstOrDefault(badge => PrevRules.DashboardCounter(badge.Key, HasFixedCosts) == counter);

        /// <summary>Pastille de rentabilité, à côté du résultat en titre (LISIBILITÉ C).</summary>
        public PrevBadge? HeadlineBadge => PlanTracking?.Badge("profitability");

        public PrevBadge? SalesBadge => CounterBadge(PrevRules.CounterSales);
        public PrevBadge? ResultBadge => CounterBadge(PrevRules.CounterResult);
        public PrevBadge? ResultAfterFixedBadge => CounterBadge(PrevRules.CounterResultAfterFixed);
        public PrevBadge? PurchasesBadge => CounterBadge(PrevRules.CounterPurchases);
        public PrevBadge? NotesBadge => CounterBadge(PrevRules.CounterNotes);
        public PrevBadge? ShippingBadge => CounterBadge(PrevRules.CounterShipping);

        partial void OnPlanTrackingChanged(PrevTracking? value) => NotifyBadges();

        partial void OnPeriodResultChanged(PeriodResult? value) => NotifyBadges();

        private void NotifyBadges()
        {
            OnPropertyChanged(nameof(HeadlineBadge));
            OnPropertyChanged(nameof(SalesBadge));
            OnPropertyChanged(nameof(ResultBadge));
            OnPropertyChanged(nameof(ResultAfterFixedBadge));
            OnPropertyChanged(nameof(PurchasesBadge));
            OnPropertyChanged(nameof(NotesBadge));
            OnPropertyChanged(nameof(ShippingBadge));
        }

        private void ApplyPlan(Newtonsoft.Json.Linq.JToken? plan)
        {
            var tracking = PrevRules.ReadDashboardPlan(plan);
            PlanSummary = SummaryRules.Read((plan as Newtonsoft.Json.Linq.JObject)?["summary"]);
            PlanTracking = tracking?.HasTracking == true ? tracking : null;
            PlanFollowUp.Apply(PlanTracking, SiteCurrency.CurrentCurrency);
        }

        /// <summary>Toucher une pastille : son explication s'il y en a une, puis le poste dans « Suivi du plan ».</summary>
        [RelayCommand]
        private async Task OpenPlanBadge(PrevBadge? badge)
        {
            if (badge == null)
                return;

            if (badge.ReasonText is { } reason)
                await _dialogService.ShowInfoAsync(reason, badge.Label);

            if (PlanFollowUp.HasTracking)
                await ScrollToPlanAsync(badge.Key);
        }

        /// <summary>« Ouvrir mes prévisions » : l'écran « Prévisions » (Mon plan, Puis-je dépenser ?, Nouveau plan).</summary>
        [RelayCommand]
        private Task OpenForecasts() => NavigateAsync(nameof(PrevPlanPage));

        private async Task LoadPeriodResultAsync()
        {
            PeriodResult = null;
            if (!IsPeriod)
                return;

            try
            {
                PeriodResult = await _getPeriodResultUseCase.ExecuteAsync(CollectionId);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
            }
        }

        // Une période se clôture seule : le bouton ne sert qu'aux collections manuelles et aux périodes rouvertes.
        public bool CanClose => !IsClosed && (!IsPeriod || IsReopened);
        public string CloseButtonText => IsPeriod ? "Clôturer la période" : "Clôturer la collection";
        public bool CanReopen => IsClosed && IsPeriod;
        public bool CanEditBudget => IsPeriod && !IsClosed;

        /// <summary>
        /// À l'ouverture de l'écran : la période demandée (code « periode » avec periodId) si elle est trouvée, sinon, sans
        /// choix préalable, la période en cours.
        /// </summary>
        public async Task SelectPeriodOnAppearingAsync()
        {
            var requested = RequestedPeriodId;
            RequestedPeriodId = 0;
            if (requested > 0 && requested != CollectionId)
            {
                try
                {
                    var collections = await _getListCollectionsUseCase.ExecuteAsync();
                    if (collections?.FirstOrDefault(collection => collection.id == requested) is { } period)
                    {
                        await SelectCollectionAsync(period);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            }

            await SelectCurrentPeriodIfNoneAsync();
        }

        /// <summary>À l'ouverture de l'écran, sans choix préalable : la période en cours.</summary>
        public async Task SelectCurrentPeriodIfNoneAsync()
        {
            if (CollectionId != 0)
                return;

            try
            {
                var current = await _periodUseCase.GetCurrentPeriodAsync();
                if (current != null && CollectionId == 0)
                {
                    await SelectCollectionAsync(current);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        public async Task SelectCollectionAsync(ListCollection collection)
        {
            CollectionId = collection.id;
            CollectionImage = collection.Photo;
            CollectionName = collection.Name;
            IsClosed = collection.IsClosed;
            IsPeriod = collection.IsPeriod;
            IsReopened = collection.reopenedAt != null;
            ApplyPlan(null);
            await GetDashBoardCollectionAsync(collection.id);
            await LoadPeriodResultAsync();
            IsClosedVisible = true;
        }

        [RelayCommand]
        private async Task OpenBudgetLines()
        {
            if (CollectionId <= 0 || !IsPeriod)
                return;

            var route = $"{nameof(PeriodBudgetPage)}?PeriodId={CollectionId}&ReadOnly={(IsClosed ? 1 : 0)}";
            if (PlanTracking is { Badges.Count: > 0 } tracking)
            {
                // Les pastilles des postes suivent dans « Budget par poste ».
                await NavigateWithAsync(route, new Dictionary<string, object>
                {
                    ["Badges"] = new Dictionary<string, PrevBadge>(tracking.Badges),
                });
                return;
            }

            await NavigateAsync(route);
        }

        /// <summary>Simulateur : seulement pour une période ouverte (une période fermée n'a plus rien à décider).</summary>
        [RelayCommand]
        private async Task OpenSimulation()
        {
            if (CollectionId <= 0 || !CanEditBudget)
                return;

            await NavigateAsync($"{nameof(PeriodSimulationPage)}?PeriodId={CollectionId}");
        }

        [RelayCommand]
        private async Task EditBudget()
        {
            if (IsBusy)
                return;

            var text = await _dialogService.PromptAsync("Budget de la période", CollectionName ?? string.Empty, keyboard: Keyboard.Numeric);
            if (string.IsNullOrWhiteSpace(text))
                return;

            // Accepte « 1 500,50 » comme « 1500.50 » (même lecture que les autres montants saisis).
            if (Easymakemoney.Converters.DecimalInputConverter.Parse(text) is not { } amount || amount < 0)
            {
                await _dialogService.ShowInfoAsync("Montant invalide.");
                return;
            }

            try
            {
                await _periodUseCase.UpdateBudgetAsync(CollectionId, amount);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
                return;
            }

            await GetDashBoardCollectionAsync(CollectionId);
        }

        [RelayCommand]
        public async Task ReopenCollection()
        {
            if (IsBusy)
                return;

            bool confirmed = await _dialogService.ConfirmAsync(
                "Rouvrir la période",
                "Les chiffres ne seront plus figés et de nouvelles saisies seront possibles.",
                "Rouvrir",
                "Annuler");
            if (!confirmed)
                return;

            IsBusy = true;
            try
            {
                await _getCollectionCloseUseCase.ReopenCollectionAsync(CollectionId);
                IsReopened = true;
                IsClosed = false;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
                return;
            }
            finally
            {
                IsBusy = false;
            }

            await GetDashBoardCollectionAsync(CollectionId);
            await LoadPeriodResultAsync();
        }
         [RelayCommand]
        public async Task CloseCollection()
        {
            if (IsBusy)
                return;

            // Clôturer fige les chiffres de la période : confirmation, comme pour la réouverture.
            var confirmed = await _dialogService.ConfirmAsync(
                IsPeriod ? "Clôturer la période" : "Clôturer la collection",
                IsPeriod
                    ? "Clôturer cette période ? Ses chiffres seront figés ; vous pourrez la rouvrir si besoin."
                    : "Clôturer cette collection ? Ses chiffres seront figés ; vous pourrez la rouvrir si besoin.",
                "Clôturer",
                "Annuler");
            if (!confirmed)
                return;

            IsBusy = true;
            try
            {
                await _getCollectionCloseUseCase.CloseCollectionAsync(CollectionId);
                await _dialogService.ShowInfoAsync(IsPeriod ? "Période clôturée" : "Collection clôturée");
                await GetDashBoardCollectionAsync(CollectionId);
                IsClosed = true;
                await LoadPeriodResultAsync();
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

        


        public async Task GetDashBoardCollectionAsync(int CollectionId)
        {
            if (IsBusy)
                return;

            IsBusy = true;
            try
            {
                DashBoardCollection = await _getDashBoardCollectionUseCase.ExecuteAsync(CollectionId);
                ApplyPlan(DashBoardCollection?.plan);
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
        public async Task ShowBottomSheetPopupListView()
        {
            var viewModel = new BottomSheetPopupListViewViewModel(
                getItemsFunc: async () => await _getListCollectionsUseCase.ExecuteAsync(),
                onItemTappedAction: async (item) =>
                {
                    var collection = item as ListCollection;
                    if (collection != null)
                    {
                        await SelectCollectionAsync(collection);
                    }
                });

            var popup = new BottomSheetPopupListView(viewModel);
            if (Easymakemoney.Utilities.AppPage.Current != null)
                await Easymakemoney.Utilities.AppPage.Current!.ShowPopupAsync(popup);
        }

         [RelayCommand]
        public async Task ShowBottomSheetCreateList()
        {
            try
            {
                var viewModel = new BottomSheetPopupViewModel(
                    popup: new Popup(),
                    saveCollectionUseCase: _saveCollectionUseCase,
                    isCollectionForm: true,
                    collectionViewModel: _listNewCollectionViewModel,
                    collectionFormModel: _collectionFormModel,
                    dialogService: _dialogService);

                var popup = new BottomSheetPopup(viewModel);
                var mainPage = Easymakemoney.Utilities.AppPage.Current;
                if (mainPage != null)
                {
                    Console.WriteLine("AShowPopupAsync");
                    await mainPage.ShowPopupAsync(popup);
                }
            }
            catch (Exception ex)
            {
                await _dialogService.ShowErrorAsync(ex);
                Console.WriteLine($"Exception: {ex}");
            }
        }
        [RelayCommand]
        private async Task ItemTapped()
        {
            if (CollectionId == 0)
                return;

            // Navigate to the ListNewCommandPage and pass the collection ID
            await NavigateAsync($"{nameof(DashBoardCommandPage)}?CollectionId={CollectionId}");
        }
     
    }
}