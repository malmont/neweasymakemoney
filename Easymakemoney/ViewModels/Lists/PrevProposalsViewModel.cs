using System.Net;
using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// « Nouveau plan » (lots PREV-M puis PREV-CLAIR) : étape 1, le gérant choisit « de [période] à [période] » (1 à maxPeriods périodes
    /// consécutives, jamais des mois) et la méthode des ventes ; puis « Me proposer 3 scénarios » : le serveur calcule trois scénarios
    /// (forte, moyenne, prudente), l'IA les commente (2 unités d'IA). Le gérant choisit un scénario, lit ce qu'il reprend aux plans suivis
    /// et confirme : c'est lui qui valide, jamais l'IA. Le directeur entré et l'agence n'écrivent rien (le serveur refuse, l'écran se ferme
    /// sans erreur). Aucune relance automatique : chaque demande est un geste du gérant. Les dépenses et hypothèses détaillées restent
    /// dans la gestion web (formulaire complet hors du périmètre mobile).
    /// </summary>
    public partial class PrevProposalsViewModel : BaseViewModel
    {
        private readonly IPrevService _prevService;
        private readonly IPreparationService _preparationService;
        private readonly IDialogService _dialogService;
        private CancellationTokenSource? _pollCancellation;
        private PrevPlannable? _plannable;
        private bool _applyingRange;

        public PrevProposalsViewModel(IPrevService prevService, IPreparationService preparationService, IDialogService dialogService)
        {
            _prevService = prevService;
            _preparationService = preparationService;
            _dialogService = dialogService;
            SalesMethodLabels = PrevPeriodRules.SalesMethods.Select(PrevPeriodRules.MethodLabel).ToList();
        }

        /// <summary>Période pré-choisie (codes d'écran « preparation », « periode.preparation », lien d'une période) ; 0 = aucune.</summary>
        public int PeriodId { get; set; }

        // --- Étape 1 : les périodes et la méthode des ventes ---

        /// <summary>Périodes qu'on peut prendre comme début.</summary>
        public ObservableCollection<PrevPlannablePeriod> FromChoices { get; } = new();

        /// <summary>Périodes qu'on peut prendre comme fin, à partir du début choisi (consécutives, au plus maxPeriods, 12 mois).</summary>
        public ObservableCollection<PrevPlannablePeriod> ToChoices { get; } = new();

        [ObservableProperty]
        private PrevPlannablePeriod? _selectedFrom;

        [ObservableProperty]
        private PrevPlannablePeriod? _selectedTo;

        public IReadOnlyList<string> SalesMethodLabels { get; }

        [ObservableProperty]
        private int _salesMethodIndex;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowNoPeriods))]
        private bool _isLoaded;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanPropose))]
        [NotifyPropertyChangedFor(nameof(HasPeriods))]
        [NotifyPropertyChangedFor(nameof(ShowNoPeriods))]
        private int _periodCount;

        public bool HasPeriods => PeriodCount > 0;

        /// <summary>Lecture faite, aucune période à planifier : on le dit au lieu d'un choix vide.</summary>
        public bool ShowNoPeriods => IsLoaded && !HasPeriods && !IsClosed;

        public string NoPeriodsText => "Aucune période en cours ou à venir à planifier pour l'instant.";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasRangeProblem))]
        private string _rangeProblem = string.Empty;

        public bool HasRangeProblem => RangeProblem.Length > 0;

        [ObservableProperty]
        private string _rangeText = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPlannedInRange))]
        private string _plannedInRangeText = string.Empty;

        public bool HasPlannedInRange => PlannedInRangeText.Length > 0;

        /// <summary>Plage choisie, prête à partir ; null sans choix.</summary>
        public PrevPlanInputs? Inputs => SelectedFrom is { } from && SelectedTo is { } to
            ? new PrevPlanInputs
            {
                FromId = from.id,
                ToId = to.id,
                SalesMethod = SalesMethodIndex > 0 && SalesMethodIndex < PrevPeriodRules.SalesMethods.Count ? PrevPeriodRules.SalesMethods[SalesMethodIndex] : null,
            }
            : null;

        partial void OnSelectedFromChanged(PrevPlannablePeriod? value)
        {
            if (_applyingRange)
                return;
            // Changer le début garde la fin si elle reste un choix proposé, sinon la ramène au début.
            ApplyRange(value?.id ?? 0, SelectedTo?.id ?? 0);
        }

        partial void OnSelectedToChanged(PrevPlannablePeriod? value)
        {
            if (!_applyingRange)
                RangeChanged();
        }

        partial void OnSalesMethodIndexChanged(int value) => ClearScenarios();

        /// <summary>À l'ouverture : la liste des périodes, puis la plage pré-choisie (période demandée, sinon en cours, sinon la première).</summary>
        public async Task LoadAsync()
        {
            if (IsBusy || IsLoaded)
                return;

            IsBusy = true;
            try
            {
                _plannable = await _prevService.GetPeriodsAsync();
                FromChoices.Clear();
                foreach (var period in PrevPeriodRules.Usable(_plannable))
                    FromChoices.Add(period);
                PeriodCount = FromChoices.Count;

                var range = PrevPeriodRules.DefaultRange(_plannable, PeriodId);
                if (PeriodId > 0 && FromChoices.All(period => period.id != PeriodId))
                    range = await ShortcutRangeAsync(PeriodId) ?? range;
                if (range is { } chosen)
                    ApplyRange(chosen.FromId, chosen.ToId);
                IsLoaded = true;
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
            {
                IsClosed = true;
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

        /// <summary>
        /// La période demandée n'est pas dans la liste : le raccourci du serveur dit la plage à pré-choisir, ou pourquoi elle ne se
        /// planifie pas (clôturée, terminée…). Null quand il n'y a rien à pré-choisir.
        /// </summary>
        private async Task<(int FromId, int ToId)?> ShortcutRangeAsync(int periodId)
        {
            try
            {
                var shortcut = await _preparationService.GetShortcutAsync(periodId);
                if (shortcut.inputs?.periods is { fromId: > 0, toId: > 0 } periods
                    && PrevPeriodRules.Range(_plannable, periods.fromId, periods.toId).Count > 0)
                    return (periods.fromId, periods.toId);
                RangeProblem = "Cette période ne se planifie pas d'ici : choisissez les périodes ci-dessous.";
            }
            catch (ApiException ex) when (PrevPeriodRules.RefusalText(ex.ApiError.Body, ex.ApiError.Code) is { } text)
            {
                RangeProblem = text;
            }
            return null;
        }

        private void ApplyRange(int fromId, int toId)
        {
            _applyingRange = true;
            try
            {
                var choices = PrevPeriodRules.ToChoices(_plannable, fromId);
                ToChoices.Clear();
                foreach (var period in choices)
                    ToChoices.Add(period);
                SelectedFrom = FromChoices.FirstOrDefault(period => period.id == fromId);
                SelectedTo = ToChoices.FirstOrDefault(period => period.id == toId) ?? ToChoices.FirstOrDefault();
            }
            finally
            {
                _applyingRange = false;
            }
            RangeChanged();
        }

        private void RangeChanged()
        {
            var fromId = SelectedFrom?.id ?? 0;
            var toId = SelectedTo?.id ?? 0;
            RangeText = PrevPeriodRules.RangeText(_plannable, fromId, toId);
            PlannedInRangeText = PrevPeriodRules.PlannedInRangeText(_plannable, fromId, toId);
            OnPropertyChanged(nameof(CanPropose));
            ClearScenarios();
        }

        /// <summary>Les scénarios valent pour une plage et une méthode : en changer les retire (jamais de validation d'une ancienne plage).</summary>
        private void ClearScenarios()
        {
            if (Scenarios.Count == 0)
                return;
            StopPolling();
            Scenarios.Clear();
            ScenarioCount = 0;
            Caveats.Clear();
            HasCaveats = false;
            CommentaryText = string.Empty;
            IsCommentaryStopped = false;
            _commentary = null;
        }

        /// <summary>Retour à « Mon plan » après une validation (point d'entrée des tests).</summary>
        public Func<Task> GoBackAsync { get; set; } = () => Shell.Current?.GoToAsync("..") ?? Task.CompletedTask;

        /// <summary>Attente entre deux relectures du commentaire (point d'entrée des tests).</summary>
        public Func<TimeSpan, CancellationToken, Task> DelayAsync { get; set; } = (delay, token) => Task.Delay(delay, token);

        public string EstimatesText => PrevRules.EstimatesText;

        public string ProposeButtonText => $"Me proposer 3 scénarios ({Utilities.FigureTexts.AiCredits(PrevProposalRules.Cost)})";

        public string IntroText => "Choisissez les périodes du plan et la méthode des ventes. L'application part de vos ventes, de votre stock et de vos frais, et calcule trois scénarios : fort, moyen et prudent. Vous choisissez, puis vous validez.";

        public ObservableCollection<PrevScenario> Scenarios { get; } = new();

        /// <summary>Mises en garde des scénarios, en clair (stock insuffisant, coûts inconnus, impôts…).</summary>
        public ObservableCollection<string> Caveats { get; } = new();

        [ObservableProperty]
        private bool _hasCaveats;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasScenarios))]
        private int _scenarioCount;

        public bool HasScenarios => ScenarioCount > 0;

        [ObservableProperty]
        private bool _isProposing;

        [ObservableProperty]
        private bool _isValidating;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanPropose))]
        private bool _isClosed;

        /// <summary>Caché pendant une issue incertaine (seul « Relancer quand même » redemande, 2 unités d'IA) et sans périodes choisies.</summary>
        public bool CanPropose => !IsClosed && !IsUncertain && HasPeriods;

        public string ClosedText => "« Nouveau plan » est réservé au gérant de la boutique.";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanPropose))]
        private bool _isUncertain;

        public string UncertainText => "La réponse n'est pas arrivée. La demande a peut-être été faite (2 crédits IA) : relancez seulement si vous le voulez.";

        // Commentaire de l'IA
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasCommentary))]
        private string _commentaryText = string.Empty;

        public bool HasCommentary => CommentaryText.Length > 0;

        [ObservableProperty]
        private bool _isCommentaryPending;

        [ObservableProperty]
        private bool _isCommentaryStopped;

        public string CommentaryPendingText => "L'IA rédige son commentaire…";

        public string CommentaryStoppedText => "Le commentaire n'est pas encore arrivé.";

        private PrevCommentaryRef? _commentary;

        [RelayCommand]
        private Task Propose() => IsUncertain ? Task.CompletedTask : RunProposeAsync();

        /// <summary>Geste voulu du gérant après une issue incertaine.</summary>
        [RelayCommand]
        private Task RetryPropose() => RunProposeAsync();

        private async Task RunProposeAsync()
        {
            if (IsProposing || IsClosed || Inputs is not { } inputs)
                return;

            IsProposing = true;
            IsUncertain = false;
            StopPolling();
            try
            {
                RangeProblem = string.Empty;
                var response = await _prevService.ProposeAsync(inputs);
                var currency = SiteCurrency.CurrentCurrency;
                Scenarios.Clear();
                foreach (var scenario in response.scenarios)
                {
                    scenario.Currency = currency;
                    Scenarios.Add(scenario);
                }
                ScenarioCount = Scenarios.Count;
                Caveats.Clear();
                foreach (var caveat in PrevProposalRules.Caveats(response))
                    Caveats.Add(caveat);
                HasCaveats = Caveats.Count > 0;
                CommentaryText = string.Empty;
                IsCommentaryStopped = false;
                _commentary = response.commentary;
                if (_commentary is { conversationId: > 0, messageId: > 0 })
                    _ = PollCommentaryAsync(_commentary, StartPolling());
            }
            catch (ApiException ex) when (ex.ApiError.Code == "NO_CONNECTION")
            {
                IsUncertain = true;
            }
            catch (Exception ex) when (ex is TaskCanceledException or HttpRequestException)
            {
                IsUncertain = true;
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Forbidden && ex.ApiError.Code != "AI_NOT_INCLUDED")
            {
                IsClosed = true;
            }
            catch (ApiException ex) when (PrevPeriodRules.RefusalText(ex.ApiError.Body, ex.ApiError.Code) is { } text)
            {
                // Refus des périodes : dit sous le choix des périodes, à corriger avant de redemander.
                RangeProblem = text;
            }
            catch (ApiException ex) when (PrevProposalRules.RefusalText(ex.ApiError.Code) is { } text)
            {
                await _dialogService.ShowInfoAsync(text, "Nouveau plan");
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
            }
            finally
            {
                IsProposing = false;
            }
        }

        /// <summary>Relit le commentaire tant qu'il est en attente, au plus MaxPolls fois ; jamais après la fermeture de l'écran.</summary>
        public async Task PollCommentaryAsync(PrevCommentaryRef commentary, CancellationToken token)
        {
            IsCommentaryPending = true;
            IsCommentaryStopped = false;
            try
            {
                for (var polls = 0; polls < PrevProposalRules.MaxPolls; polls++)
                {
                    await DelayAsync(PrevProposalRules.PollDelay(polls), token);
                    token.ThrowIfCancellationRequested();
                    var conversation = await _prevService.GetConversationAsync(commentary.conversationId);
                    var message = conversation.messages.FirstOrDefault(item => item.messageId == commentary.messageId);
                    if (message?.state == "done")
                    {
                        CommentaryText = message.Text.Length > 0 ? message.Text : "L'IA n'a rien ajouté aux chiffres.";
                        return;
                    }
                    if (message?.state == "failed")
                    {
                        CommentaryText = "L'IA n'a pas pu commenter ces scénarios ; les chiffres restent valables.";
                        return;
                    }
                }
                IsCommentaryStopped = true;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                IsCommentaryStopped = true;
            }
            finally
            {
                IsCommentaryPending = false;
            }
        }

        [RelayCommand]
        private Task RereadCommentary() =>
            _commentary is { conversationId: > 0, messageId: > 0 } commentary ? PollCommentaryAsync(commentary, StartPolling()) : Task.CompletedTask;

        private CancellationToken StartPolling()
        {
            StopPolling();
            _pollCancellation = new CancellationTokenSource();
            return _pollCancellation.Token;
        }

        /// <summary>Appelé quand l'écran se ferme : plus aucune relecture.</summary>
        public void StopPolling()
        {
            _pollCancellation?.Cancel();
            _pollCancellation?.Dispose();
            _pollCancellation = null;
        }

        [RelayCommand]
        private async Task Choose(PrevScenario? scenario)
        {
            if (scenario == null || IsValidating || !scenario.CanChoose)
                return;

            // La garde est posée avant la fenêtre : un double appui n'ouvre pas deux confirmations (ni deux plans).
            IsValidating = true;
            try
            {
                if (!await _dialogService.ConfirmAsync("Valider ce plan ?", PrevProposalRules.ConfirmText(scenario), "Valider ce plan", "Annuler"))
                    return;

                var created = await _prevService.ValidatePlanAsync(PrevProposalRules.ValidationBody(scenario.inputs!, scenario.simulation!.previewHash!));
                var skipped = PrevProposalRules.SkippedText(created.skipped);
                await _dialogService.ShowInfoAsync(
                    $"Plan validé (version {created.plan?.version}). Les budgets des périodes sont écrits.{(skipped.Length > 0 ? " " + skipped : string.Empty)}",
                    "Nouveau plan");
                StopPolling();
                await GoBackAsync();
            }
            catch (ApiException ex) when (ex.ApiError.Code == "PREVIEW_CHANGED")
            {
                // La simulation à jour remplace l'ancienne ; le gérant revoit et confirme à nouveau (aucun envoi automatique).
                if (PrevProposalRules.SimulationFromBody(ex.ApiError.Body) is { } simulation)
                    ReplaceSimulation(scenario, simulation);
                await _dialogService.ShowInfoAsync(PrevProposalRules.RefusalText("PREVIEW_CHANGED")!, "Nouveau plan");
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Forbidden && ex.ApiError.Code != "AI_NOT_INCLUDED")
            {
                IsClosed = true;
            }
            catch (ApiException ex) when (PrevProposalRules.RefusalText(ex.ApiError.Code, ex.ApiError.Body) is { } text)
            {
                await _dialogService.ShowInfoAsync(text, "Nouveau plan");
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                await _dialogService.ShowErrorAsync(ex);
            }
            finally
            {
                IsValidating = false;
            }
        }

        private void ReplaceSimulation(PrevScenario scenario, PrevSimulation simulation)
        {
            var index = Scenarios.IndexOf(scenario);
            var updated = new PrevScenario
            {
                key = scenario.key,
                bounds = scenario.bounds,
                inputs = scenario.inputs,
                candidates = scenario.candidates,
                simulation = simulation,
                Currency = scenario.Currency,
            };
            if (index >= 0)
                Scenarios[index] = updated;
        }
    }
}
