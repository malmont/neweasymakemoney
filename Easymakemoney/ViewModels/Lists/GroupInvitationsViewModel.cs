using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>Une invitation affichée, avec ses cases à cocher.</summary>
    public partial class GroupInvitationItem : ObservableObject
    {
        public GroupInvitationItem(GroupInvitation invitation)
        {
            Invitation = invitation;
        }

        public GroupInvitation Invitation { get; }

        /// <summary>« J'ai lu et j'accepte » : obligatoire pour accepter.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanAccept))]
        private bool _isConsentChecked;

        /// <summary>« Même entreprise » : facultative, seulement si le serveur sert ce texte.</summary>
        [ObservableProperty]
        private bool _isSameCompanyChecked;

        public bool CanAccept => IsConsentChecked;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasError))]
        private string _error = string.Empty;

        public bool HasError => Error.Length > 0;
    }

    /// <summary>
    /// Écran « Invitations du groupe » (vignette groupe.invitations ; vignettes group-invitation et group-same-company),
    /// administrateur du site seul : les invitations à rejoindre un groupe, puis le lien « même entreprise » avec le siège.
    /// Les textes de consentement sont montrés en entier ; rien ne part sans la case « J'ai lu et j'accepte ».
    /// </summary>
    public partial class GroupInvitationsViewModel : BaseViewModel
    {
        public const string EmptyText = "Aucune invitation.";
        public const string NoSameCompanyText = "Votre boutique n'est pas liée au siège, et aucune demande n'est en attente.";
        public const string OfflineText = "Hors connexion : les invitations ne sont pas disponibles.";
        public const string ConsentRequiredText = "Cochez « J'ai lu et j'accepte » pour continuer.";
        public const string AcceptedText = "Invitation acceptée : votre boutique fait maintenant partie du groupe.";
        public const string RefusedText = "Invitation refusée.";
        public const string SameCompanyConfirmedText = "Lien « même entreprise » confirmé.";
        public const string SameCompanyRefusedText = "Demande refusée.";
        public const string SameCompanyRemovedText = "Lien « même entreprise » retiré.";
        public const string RemoveWarning = "Votre boutique ne sera plus reconnue comme faisant partie de la même entreprise que le siège. Les transferts de stock seulement demandés seront annulés.";

        private readonly IGroupInvitationService _service;
        private readonly IDialogService _dialogService;

        public GroupInvitationsViewModel(IGroupInvitationService service, IDialogService dialogService)
        {
            _service = service;
            _dialogService = dialogService;
        }

        public ObservableCollection<GroupInvitationItem> Invitations { get; } = new();

        [ObservableProperty]
        private bool _isInvitationsEmpty;

        /// <summary>Texte à la place de l'écran (hors connexion, réservé au gérant) ; vide quand il s'affiche.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNotice), nameof(ShowContent), nameof(ShowNoSameCompany))]
        private string _notice = string.Empty;

        public bool HasNotice => Notice.Length > 0;

        public bool ShowContent => !HasNotice;

        // Même entreprise

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSameCompanyRequest), nameof(SameCompanyRequestTitle), nameof(ShowNoSameCompany))]
        private SameCompanyRequest? _sameCompanyRequest;

        public bool HasSameCompanyRequest => SameCompanyRequest != null;

        public string SameCompanyRequestTitle => SameCompanyRequest?.GroupText ?? string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanConfirmSameCompany))]
        private bool _isSameCompanyConsentChecked;

        public bool CanConfirmSameCompany => IsSameCompanyConsentChecked;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSameCompanyError))]
        private string _sameCompanyError = string.Empty;

        public bool HasSameCompanyError => SameCompanyError.Length > 0;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsNotLinked), nameof(ShowNoSameCompany))]
        private bool _isLinked;

        public bool IsNotLinked => !IsLinked;

        /// <summary>Ni lien ni demande du siège : une phrase le dit.</summary>
        public bool ShowNoSameCompany => HasLoaded && ShowContent && !IsLinked && !HasSameCompanyRequest;

        /// <summary>Vrai après une lecture réussie (évite d'afficher « pas liée » avant la réponse).</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowNoSameCompany))]
        private bool _hasLoaded;

        [ObservableProperty]
        private string _linkedText = string.Empty;

        /// <summary>Geste en cours : un second appui ne part pas.</summary>
        [ObservableProperty]
        private bool _isActing;

        public async Task LoadAsync()
        {
            if (IsBusy)
                return;

            IsBusy = true;
            try
            {
                var invitations = await _service.GetInvitationsAsync();
                var sameCompany = await _service.GetSameCompanyAsync();

                Invitations.Clear();
                foreach (var invitation in invitations)
                    Invitations.Add(new GroupInvitationItem(invitation));
                IsInvitationsEmpty = Invitations.Count == 0;

                SameCompanyRequest = sameCompany.Request;
                IsSameCompanyConsentChecked = false;
                SameCompanyError = string.Empty;
                IsLinked = sameCompany.SameCompany;
                LinkedText = sameCompany.SameCompany ? sameCompany.SinceText : string.Empty;
                Notice = string.Empty;
                HasLoaded = true;
            }
            catch (ApiException ex) when (ex.ApiError.Code == "NO_CONNECTION")
            {
                Clear(OfflineText);
            }
            catch (ApiException ex) when (GroupInvitationErrors.IsManagerOnly(ex))
            {
                Clear(GroupInvitationErrors.ManagerOnlyText);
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
            Invitations.Clear();
            IsInvitationsEmpty = false;
            SameCompanyRequest = null;
            IsLinked = false;
            LinkedText = string.Empty;
            HasLoaded = false;
            Notice = notice;
        }

        [RelayCommand]
        private Task Refresh() => LoadAsync();

        [RelayCommand]
        private async Task Accept(GroupInvitationItem? item)
        {
            if (item == null || IsActing)
                return;
            if (!item.IsConsentChecked)
            {
                item.Error = ConsentRequiredText;
                return;
            }

            item.Error = string.Empty;
            await ActAsync(() => _service.AcceptAsync(item.Invitation, item.IsSameCompanyChecked), AcceptedText, "Invitation",
                message => item.Error = message);
        }

        [RelayCommand]
        private async Task Refuse(GroupInvitationItem? item)
        {
            if (item == null || IsActing)
                return;

            IsActing = true;
            bool confirmed;
            try
            {
                confirmed = await _dialogService.ConfirmAsync("Refuser l'invitation",
                    $"Refuser l'invitation de « {item.Invitation.GroupText} » ?", "Refuser", "Annuler");
            }
            finally
            {
                IsActing = false;
            }
            if (confirmed)
                await ActAsync(() => _service.RefuseAsync(item.Invitation.Id), RefusedText, "Invitation", message => item.Error = message);
        }

        [RelayCommand]
        private async Task ConfirmSameCompany()
        {
            if (SameCompanyRequest is not { } request || IsActing)
                return;
            if (!IsSameCompanyConsentChecked)
            {
                SameCompanyError = ConsentRequiredText;
                return;
            }

            SameCompanyError = string.Empty;
            await ActAsync(() => _service.ConfirmSameCompanyAsync(request), SameCompanyConfirmedText, "Même entreprise",
                message => SameCompanyError = message);
        }

        [RelayCommand]
        private async Task RefuseSameCompany()
        {
            if (SameCompanyRequest is not { } request || IsActing)
                return;

            IsActing = true;
            bool confirmed;
            try
            {
                confirmed = await _dialogService.ConfirmAsync("Refuser la demande",
                    $"Refuser la demande « même entreprise » de « {request.GroupText} » ?", "Refuser", "Annuler");
            }
            finally
            {
                IsActing = false;
            }
            if (confirmed)
                await ActAsync(() => _service.RefuseSameCompanyAsync(request.Id), SameCompanyRefusedText, "Même entreprise",
                    message => SameCompanyError = message);
        }

        [RelayCommand]
        private async Task RemoveSameCompany()
        {
            if (!IsLinked || IsActing)
                return;

            IsActing = true;
            bool confirmed;
            try
            {
                confirmed = await _dialogService.ConfirmAsync("Retirer le lien", RemoveWarning, "Retirer le lien", "Annuler");
            }
            finally
            {
                IsActing = false;
            }
            if (confirmed)
                await ActAsync(() => _service.RemoveSameCompanyAsync(), SameCompanyRemovedText, "Même entreprise",
                    message => SameCompanyError = message);
        }

        /// <summary>Un geste, verrouillé ; réussite : message puis relecture. Refus traduit (voir <see cref="GroupInvitationErrors"/>).</summary>
        private async Task ActAsync(Func<Task> action, string doneText, string title, Action<string> showOnItem)
        {
            if (IsActing)
                return;

            IsActing = true;
            try
            {
                try
                {
                    await action();
                }
                catch (ApiException ex) when (ex.ApiError.Code != "NO_CONNECTION")
                {
                    var refusal = GroupInvitationErrors.From(ex);
                    switch (refusal.Outcome)
                    {
                        case TileActionOutcome.ReadOnly:
                            Clear(refusal.Message);
                            break;
                        case TileActionOutcome.Validation:
                            showOnItem(refusal.Message);
                            break;
                        case TileActionOutcome.Reload:
                            await _dialogService.ShowInfoAsync(refusal.Message, title);
                            await LoadAsync();
                            break;
                        default:
                            await _dialogService.ShowInfoAsync(refusal.Message, title);
                            break;
                    }
                    return;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                    await _dialogService.ShowErrorAsync(ex);
                    return;
                }

                await _dialogService.ShowInfoAsync(doneText, title);
                await LoadAsync();
            }
            finally
            {
                IsActing = false;
            }
        }
    }
}
