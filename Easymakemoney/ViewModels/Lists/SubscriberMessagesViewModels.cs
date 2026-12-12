using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// Écran « Messages des abonnés » (vignette abonnements.messages) : un fil par abonnement, les non lus mis en avant.
    /// Le directeur d'un groupe reçoit la vignette mais pas l'écran (403) : le message le dit, sans plantage.
    /// </summary>
    public partial class SubscriberThreadsViewModel : BaseViewModel
    {
        public const string EmptyText = "Aucun message d'abonné.";
        public const string OfflineText = "Hors connexion : les messages ne sont pas disponibles.";

        private readonly ISubscriberMessageService _service;
        private readonly IDialogService _dialogService;

        public SubscriberThreadsViewModel(ISubscriberMessageService service, IDialogService dialogService)
        {
            _service = service;
            _dialogService = dialogService;
        }

        /// <summary>Navigation (point d'entrée des tests).</summary>
        public Func<string, Task> NavigateAsync { get; set; } = route => Shell.Current?.GoToAsync(route) ?? Task.CompletedTask;

        public ObservableCollection<SubscriberThread> Threads { get; } = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNotice))]
        private string _notice = string.Empty;

        public bool HasNotice => Notice.Length > 0;

        public async Task LoadAsync()
        {
            if (IsBusy)
                return;

            IsBusy = true;
            try
            {
                var threads = await _service.GetThreadsAsync();
                Threads.Clear();
                foreach (var thread in threads)
                    Threads.Add(thread);
                Notice = Threads.Count == 0 ? EmptyText : string.Empty;
            }
            catch (ApiException ex) when (ex.ApiError.Code == "NO_CONNECTION")
            {
                Clear(OfflineText);
            }
            catch (ApiException ex) when (SubscriberMessageErrors.IsManagerOnly(ex))
            {
                Clear(SubscriberMessageErrors.ManagerOnlyText);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                Clear(string.Empty);
                await _dialogService.ShowErrorAsync(ex);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void Clear(string notice)
        {
            Threads.Clear();
            Notice = notice;
        }

        [RelayCommand]
        private Task Refresh() => LoadAsync();

        [RelayCommand]
        private Task Open(SubscriberThread? thread) =>
            thread == null ? Task.CompletedTask : NavigateAsync($"{nameof(SubscriberThreadPage)}?SubscriptionId={thread.SubscriptionId}");
    }

    /// <summary>
    /// Fil d'un abonnement : les messages du plus ancien au plus récent, 50 par page (« Messages plus anciens »), et la réponse
    /// de la boutique (1 à 2000 caractères). Lire le fil marque ses messages lus côté serveur.
    /// </summary>
    public partial class SubscriberThreadViewModel : BaseViewModel
    {
        public const string OfflineText = "Hors connexion : le fil n'est pas disponible.";
        public const string SentTitle = "Réponse envoyée";

        private readonly ISubscriberMessageService _service;
        private readonly IDialogService _dialogService;

        public SubscriberThreadViewModel(ISubscriberMessageService service, IDialogService dialogService)
        {
            _service = service;
            _dialogService = dialogService;
        }

        public int SubscriptionId { get; set; }

        public ObservableCollection<SubscriberMessage> Messages { get; } = new();

        /// <summary>Vrai quand la dernière page lue était pleine : il peut rester des messages plus anciens.</summary>
        [ObservableProperty]
        private bool _hasOlder;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNotice), nameof(CanReply))]
        private string _notice = string.Empty;

        public bool HasNotice => Notice.Length > 0;

        /// <summary>La réponse n'est possible que si le fil s'affiche (pas de 403, pas d'abonnement disparu).</summary>
        public bool CanReply => !HasNotice;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CountText))]
        private string? _replyText;

        public string CountText => $"{ReplyText?.Trim().Length ?? 0} / {SubscriberMessageErrors.MaxBody}";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasReplyError))]
        private string _replyError = string.Empty;

        public bool HasReplyError => ReplyError.Length > 0;

        /// <summary>Après l'envoi : « L'abonné est prévenu par courriel » ou « Courriel déjà envoyé dans l'heure ».</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasReplyNotice))]
        private string _replyNotice = string.Empty;

        public bool HasReplyNotice => ReplyNotice.Length > 0;

        /// <summary>Envoi en cours : verrou contre le double envoi.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsIdle))]
        private bool _isSending;

        public bool IsIdle => !IsSending;

        public async Task LoadAsync()
        {
            if (IsBusy || SubscriptionId <= 0)
                return;

            IsBusy = true;
            try
            {
                var page = await _service.GetMessagesAsync(SubscriptionId);
                Show(page);
                HasOlder = page.Count >= SubscriberMessageErrors.PageSize;
                Notice = string.Empty;
            }
            catch (ApiException ex) when (ex.ApiError.Code == "NO_CONNECTION")
            {
                Clear(OfflineText);
            }
            catch (ApiException ex)
            {
                Clear(SubscriberMessageErrors.Message(ex));
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                Clear(string.Empty);
                await _dialogService.ShowErrorAsync(ex);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void Show(IEnumerable<SubscriberMessage> messages)
        {
            var ordered = SubscriberMessage.Chronological(messages.GroupBy(message => message.Id).Select(group => group.Last())).ToList();
            Messages.Clear();
            foreach (var message in ordered)
                Messages.Add(message);
        }

        private void Clear(string notice)
        {
            Messages.Clear();
            HasOlder = false;
            Notice = notice;
        }

        [RelayCommand]
        private Task Refresh() => LoadAsync();

        [RelayCommand]
        private async Task LoadOlder()
        {
            if (IsBusy || !HasOlder || Messages.Count == 0)
                return;

            IsBusy = true;
            try
            {
                var oldest = Messages.Min(message => message.Id);
                var page = await _service.GetMessagesAsync(SubscriptionId, oldest);
                Show(page.Concat(Messages));
                HasOlder = page.Count >= SubscriberMessageErrors.PageSize;
            }
            catch (ApiException ex) when (ex.ApiError.Code != "NO_CONNECTION")
            {
                await _dialogService.ShowInfoAsync(SubscriberMessageErrors.Message(ex), "Messages");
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
        private async Task Send()
        {
            if (IsSending || !CanReply)
                return;

            ReplyNotice = string.Empty;
            var error = SubscriberMessageErrors.ValidateBody(ReplyText);
            ReplyError = error;
            if (error.Length > 0)
                return;

            IsSending = true;
            try
            {
                var result = await _service.ReplyAsync(SubscriptionId, ReplyText!.Trim());
                ReplyText = string.Empty;
                ReplyNotice = result.Notice;
                if (result.Message != null)
                    Show(Messages.Append(result.Message));
                else
                    await LoadAsync();
            }
            catch (ApiException ex) when (ex.ApiError.Code != "NO_CONNECTION")
            {
                if (SubscriberMessageErrors.IsManagerOnly(ex) || ex.ApiError.Code == "SUBSCRIPTION_NOT_FOUND")
                    Clear(SubscriberMessageErrors.Message(ex));
                else
                    ReplyError = SubscriberMessageErrors.Message(ex);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                ReplyError = ex is ApiException api ? api.ApiError.Message : "Une erreur est survenue, réessayez.";
            }
            finally
            {
                IsSending = false;
            }
        }
    }
}
