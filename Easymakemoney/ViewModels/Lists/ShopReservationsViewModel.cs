using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// Écran « Réservations en attente » (vignette reservations, params { status: "pending" }) : accepter ou refuser chaque
    /// demande, après une confirmation ; la liste est relue après chaque geste.
    /// </summary>
    public partial class ShopReservationsViewModel : BaseViewModel
    {
        public const string EmptyText = "Aucune réservation en attente.";
        public const string OfflineText = "Hors connexion : les réservations ne sont pas disponibles.";

        private readonly IShopReservationService _service;
        private readonly IDialogService _dialogService;

        public ShopReservationsViewModel(IShopReservationService service, IDialogService dialogService)
        {
            _service = service;
            _dialogService = dialogService;
        }

        public ObservableCollection<ShopReservation> Items { get; } = new();

        /// <summary>Texte à la place de la liste : aucune réservation, hors connexion ; vide quand la liste s'affiche.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNotice))]
        private string _notice = string.Empty;

        public bool HasNotice => Notice.Length > 0;

        [ObservableProperty]
        private string _countText = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanWrite))]
        private bool _isReadOnly;

        public bool CanWrite => !IsReadOnly;

        public string ReadOnlyText => ShopReservationErrors.ReadOnlyText;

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
                var list = await _service.GetPendingAsync();
                Items.Clear();
                foreach (var reservation in list.Items)
                    Items.Add(reservation);
                CountText = Count(list.Total, Items.Count);
                Notice = Items.Count == 0 ? EmptyText : string.Empty;
            }
            catch (ApiException ex) when (ex.ApiError.Code == "NO_CONNECTION")
            {
                Clear(OfflineText);
            }
            catch (ApiException ex) when (ex.ApiError.Code == "MODE_FORBIDDEN")
            {
                IsReadOnly = true;
                Clear(ShopReservationErrors.ReadOnlyText);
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

        /// <summary>« 3 réservations en attente » ; au-delà de la limite, « 50 affichées sur 72 ».</summary>
        public static string Count(int total, int shown)
        {
            if (shown == 0)
                return string.Empty;
            var text = total == 1 ? "1 réservation en attente" : $"{total} réservations en attente";
            return total > shown ? $"{text} ({shown} affichées)" : text;
        }

        private void Clear(string notice)
        {
            Items.Clear();
            CountText = string.Empty;
            Notice = notice;
        }

        [RelayCommand]
        private Task Refresh() => LoadAsync();

        [RelayCommand]
        private Task Accept(ShopReservation? reservation) => ActAsync(reservation, accept: true);

        [RelayCommand]
        private Task Refuse(ShopReservation? reservation) => ActAsync(reservation, accept: false);

        private async Task ActAsync(ShopReservation? reservation, bool accept)
        {
            if (reservation == null || IsReadOnly || IsActing)
                return;

            IsActing = true;
            try
            {
                var who = reservation.HasClientName ? $" de {reservation.ClientName}" : string.Empty;
                var confirmed = accept
                    ? await _dialogService.ConfirmAsync("Accepter la réservation", $"Accepter la réservation{who} ({reservation.TitleText}) ?", "Accepter", "Annuler")
                    : await _dialogService.ConfirmAsync("Refuser la réservation", $"Refuser la réservation{who} ({reservation.TitleText}) ?", "Refuser", "Annuler");
                if (!confirmed)
                    return;

                const string title = "Réservations";
                try
                {
                    var change = accept ? await _service.AcceptAsync(reservation.Id) : await _service.RefuseAsync(reservation.Id);
                    await _dialogService.ShowInfoAsync(change.Message(accept), title);
                }
                catch (ApiException ex) when (ex.ApiError.Code != "NO_CONNECTION")
                {
                    var refusal = ShopReservationErrors.From(ex);
                    if (refusal.Outcome == TileActionOutcome.ReadOnly)
                    {
                        IsReadOnly = true;
                        await _dialogService.ShowInfoAsync(refusal.Message, title);
                        return;
                    }
                    await _dialogService.ShowInfoAsync(refusal.Message, title);
                    if (refusal.Outcome != TileActionOutcome.Reload)
                        return;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                    await _dialogService.ShowErrorAsync(ex);
                    return;
                }

                await LoadAsync();
            }
            finally
            {
                IsActing = false;
            }
        }
    }
}
