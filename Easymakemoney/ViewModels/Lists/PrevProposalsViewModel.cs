using System.Net;
using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// « Proposez-moi des budgets » (lot PREV-M) : le serveur calcule trois scénarios (forte, moyenne, prudente) à partir de vos
    /// chiffres, l'IA les commente (2 unités d'IA). Le gérant choisit un scénario et confirme : c'est lui qui valide, jamais l'IA.
    /// Fermé au directeur entré (le serveur refuse). Aucune relance automatique : chaque demande est un geste du gérant.
    /// </summary>
    public partial class PrevProposalsViewModel : BaseViewModel
    {
        private readonly IPrevService _prevService;
        private readonly IDialogService _dialogService;
        private CancellationTokenSource? _pollCancellation;

        public PrevProposalsViewModel(IPrevService prevService, IDialogService dialogService)
        {
            _prevService = prevService;
            _dialogService = dialogService;
        }

        /// <summary>Retour à « Mon plan » après une validation (point d'entrée des tests).</summary>
        public Func<Task> GoBackAsync { get; set; } = () => Shell.Current?.GoToAsync("..") ?? Task.CompletedTask;

        /// <summary>Attente entre deux relectures du commentaire (point d'entrée des tests).</summary>
        public Func<TimeSpan, CancellationToken, Task> DelayAsync { get; set; } = (delay, token) => Task.Delay(delay, token);

        public string EstimatesText => PrevRules.EstimatesText;

        public string ProposeButtonText => $"Proposer trois budgets ({PrevProposalRules.Cost} unités d'IA)";

        public string IntroText => "Le serveur part de vos ventes, de votre stock et de vos frais, et calcule trois hypothèses : forte, moyenne et prudente. Vous choisissez, puis vous confirmez.";

        public ObservableCollection<PrevScenario> Scenarios { get; } = new();

        /// <summary>Entrées du raccourci « Préparer une période » (début, mois, méthode des ventes) ; null depuis « Mon plan ».</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasInputs))]
        private PrevProposalInputs? _inputs;

        public bool HasInputs => Inputs != null;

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

        /// <summary>Caché pendant une issue incertaine : seul « Relancer quand même » redemande (2 unités d'IA).</summary>
        public bool CanPropose => !IsClosed && !IsUncertain;

        public string ClosedText => "« Proposez-moi des budgets » est réservé au gérant de la boutique.";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanPropose))]
        private bool _isUncertain;

        public string UncertainText => "La réponse n'est pas arrivée. La demande a peut-être été faite (2 unités d'IA) : relancez seulement si vous le voulez.";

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
            if (IsProposing || IsClosed)
                return;

            IsProposing = true;
            IsUncertain = false;
            StopPolling();
            try
            {
                var response = await _prevService.ProposeAsync(Inputs);
                var currency = SiteCurrency.CurrentCurrency;
                Scenarios.Clear();
                // Les trois hypothèses, puis « Trésorerie sûre » et « Assez de stock » quand le serveur les donne.
                foreach (var scenario in response.scenarios.Concat(PrevProposalRules.Candidates(response)))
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
            catch (ApiException ex) when (PrevProposalRules.RefusalText(ex.ApiError.Code) is { } text)
            {
                await _dialogService.ShowInfoAsync(text, "Budgets proposés");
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
                if (!await _dialogService.ConfirmAsync("Valider ce plan ?", PrevProposalRules.ConfirmText(scenario), "Valider le plan", "Annuler"))
                    return;

                var created = await _prevService.ValidatePlanAsync(PrevProposalRules.ValidationBody(scenario.inputs!, scenario.simulation!.previewHash!));
                var skipped = PrevProposalRules.SkippedText(created.skipped);
                await _dialogService.ShowInfoAsync(
                    $"Plan validé (version {created.plan?.version}). Les budgets des périodes sont écrits.{(skipped.Length > 0 ? " " + skipped : string.Empty)}",
                    "Budgets proposés");
                StopPolling();
                await GoBackAsync();
            }
            catch (ApiException ex) when (ex.ApiError.Code == "PREVIEW_CHANGED")
            {
                // La simulation à jour remplace l'ancienne ; le gérant revoit et confirme à nouveau (aucun envoi automatique).
                if (PrevProposalRules.SimulationFromBody(ex.ApiError.Body) is { } simulation)
                    ReplaceSimulation(scenario, simulation);
                await _dialogService.ShowInfoAsync(PrevProposalRules.RefusalText("PREVIEW_CHANGED")!, "Budgets proposés");
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Forbidden && ex.ApiError.Code != "AI_NOT_INCLUDED")
            {
                IsClosed = true;
            }
            catch (ApiException ex) when (PrevProposalRules.RefusalText(ex.ApiError.Code) is { } text)
            {
                await _dialogService.ShowInfoAsync(text, "Budgets proposés");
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
