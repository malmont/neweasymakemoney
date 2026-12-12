using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// Écran « Commandes à expédier » (vignette commandes.a_expedier) : les commandes en ligne à expédier et celles en route.
    /// « Marquer expédiée » passe par un petit formulaire ; « Marquer livrée » par une confirmation. Ni annulation ni étiquette :
    /// elles touchent à l'argent et restent dans la gestion web.
    /// </summary>
    public partial class OrdersToShipViewModel : BaseViewModel
    {
        public const string OfflineText = "Hors connexion : les commandes ne sont pas disponibles.";
        public const string DeliveredMessage = "Commande marquée livrée.";

        private readonly IOrdersToShipService _service;
        private readonly IDialogService _dialogService;

        public OrdersToShipViewModel(IOrdersToShipService service, IDialogService dialogService)
        {
            _service = service;
            _dialogService = dialogService;
        }

        public ObservableCollection<OrderToShip> ToShip { get; } = new();

        public ObservableCollection<OrderToShip> InTransit { get; } = new();

        [ObservableProperty]
        private string _toShipHeader = "À expédier";

        [ObservableProperty]
        private string _inTransitHeader = "En route";

        [ObservableProperty]
        private bool _isToShipEmpty;

        [ObservableProperty]
        private bool _isInTransitEmpty;

        /// <summary>Texte à la place des listes (hors connexion, accès refusé) ; vide quand elles s'affichent.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNotice), nameof(ShowSections))]
        private string _notice = string.Empty;

        public bool HasNotice => Notice.Length > 0;

        /// <summary>Les deux sections s'affichent quand aucun texte ne les remplace.</summary>
        public bool ShowSections => !HasNotice;

        /// <summary>readOnly du serveur, ou 403 : aucun bouton, mention « Lecture seule ».</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanWrite))]
        private bool _isReadOnly;

        public bool CanWrite => !IsReadOnly;

        public string ReadOnlyText => OrderShippingErrors.ReadOnlyText;

        // Formulaire « Marquer expédiée »

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsShipFormOpen), nameof(ShipFormTitle))]
        private OrderToShip? _shipTarget;

        public bool IsShipFormOpen => ShipTarget != null;

        public string ShipFormTitle => ShipTarget == null ? string.Empty : $"Marquer expédiée : {ShipTarget.ReferenceText}";

        [ObservableProperty]
        private string? _carrier;

        [ObservableProperty]
        private string? _trackingNumber;

        [ObservableProperty]
        private string? _trackingUrl;

        [ObservableProperty]
        private bool _notify = true;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasCarrierError))]
        private string _carrierError = string.Empty;

        public bool HasCarrierError => CarrierError.Length > 0;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasTrackingNumberError))]
        private string _trackingNumberError = string.Empty;

        public bool HasTrackingNumberError => TrackingNumberError.Length > 0;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasTrackingUrlError))]
        private string _trackingUrlError = string.Empty;

        public bool HasTrackingUrlError => TrackingUrlError.Length > 0;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasFormError))]
        private string _formError = string.Empty;

        public bool HasFormError => FormError.Length > 0;

        /// <summary>Geste en cours : un second appui ne part pas (verrou contre le double appui).</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsIdle))]
        private bool _isActing;

        public bool IsIdle => !IsActing;

        public async Task LoadAsync()
        {
            if (IsBusy)
                return;

            IsBusy = true;
            try
            {
                Apply(await _service.GetAsync());
                Notice = string.Empty;
            }
            catch (ApiException ex) when (ex.ApiError.Code == "NO_CONNECTION")
            {
                Clear(OfflineText);
            }
            catch (ApiException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                IsReadOnly = true;
                Clear(OrderShippingErrors.MessageFor(ex.ApiError.Code) ?? OrderShippingErrors.ReadOnlyText);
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

        [RelayCommand]
        private Task Refresh() => LoadAsync();

        private void Apply(OrdersToShipList list)
        {
            if (list.ReadOnly)
                IsReadOnly = true;

            ToShip.Clear();
            foreach (var order in list.ToShip)
                ToShip.Add(order);
            InTransit.Clear();
            foreach (var order in list.InTransit)
                InTransit.Add(order);

            ToShipHeader = $"À expédier ({list.ToShipCount})";
            InTransitHeader = $"En route ({list.InTransitCount})";
            IsToShipEmpty = ToShip.Count == 0;
            IsInTransitEmpty = InTransit.Count == 0;
        }

        private void Clear(string notice)
        {
            ToShip.Clear();
            InTransit.Clear();
            ToShipHeader = "À expédier";
            InTransitHeader = "En route";
            IsToShipEmpty = false;
            IsInTransitEmpty = false;
            Notice = notice;
        }

        [RelayCommand]
        private void OpenShipForm(OrderToShip? order)
        {
            if (order == null || IsReadOnly || IsActing)
                return;

            Carrier = string.Empty;
            TrackingNumber = string.Empty;
            TrackingUrl = string.Empty;
            Notify = true;
            SetErrors(new Dictionary<string, string>());
            ShipTarget = order;
        }

        [RelayCommand]
        private void CloseShipForm()
        {
            if (IsActing)
                return;
            ShipTarget = null;
        }

        [RelayCommand]
        private async Task ConfirmShip()
        {
            if (ShipTarget is not { } order || IsReadOnly || IsActing)
                return;

            var input = new ShipFormInput { Carrier = Carrier, TrackingNumber = TrackingNumber, TrackingUrl = TrackingUrl, Notify = Notify };
            var local = input.Validate();
            SetErrors(local);
            if (local.Count > 0)
                return;

            IsActing = true;
            OrderShipResult? result = null;
            TileActionRefusal? refusal = null;
            try
            {
                result = await _service.ShipAsync(order.Id, input);
            }
            catch (ApiException ex) when (ex.ApiError.Code != "NO_CONNECTION")
            {
                refusal = OrderShippingErrors.From(ex);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                FormError = ex is ApiException api ? api.ApiError.Message : "Une erreur est survenue, réessayez.";
                return;
            }
            finally
            {
                IsActing = false;
            }

            if (result != null)
            {
                ShipTarget = null;
                await _dialogService.ShowInfoAsync(result.Message, "Expédition");
                await LoadAsync();
                return;
            }

            await HandleRefusalAsync(refusal!, "Expédition", keepForm: true);
        }

        [RelayCommand]
        private async Task MarkDelivered(OrderToShip? order)
        {
            if (order == null || IsReadOnly || IsActing)
                return;

            IsActing = true;
            try
            {
                var confirmed = await _dialogService.ConfirmAsync("Marquer livrée",
                    $"La commande {order.ReferenceText} sera marquée livrée.", "Marquer livrée", "Annuler");
                if (!confirmed)
                    return;

                TileActionRefusal? refusal = null;
                try
                {
                    await _service.MarkDeliveredAsync(order.Id);
                }
                catch (ApiException ex) when (ex.ApiError.Code != "NO_CONNECTION")
                {
                    refusal = OrderShippingErrors.From(ex);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                    await _dialogService.ShowErrorAsync(ex);
                    return;
                }

                if (refusal == null)
                {
                    await _dialogService.ShowInfoAsync(DeliveredMessage, "Livraison");
                    await LoadAsync();
                    return;
                }

                await HandleRefusalAsync(refusal, "Livraison", keepForm: false);
            }
            finally
            {
                IsActing = false;
            }
        }

        private async Task HandleRefusalAsync(TileActionRefusal refusal, string title, bool keepForm)
        {
            switch (refusal.Outcome)
            {
                case TileActionOutcome.ReadOnly:
                    IsReadOnly = true;
                    ShipTarget = null;
                    await _dialogService.ShowInfoAsync(refusal.Message, title);
                    break;
                case TileActionOutcome.Reload:
                    ShipTarget = null;
                    await _dialogService.ShowInfoAsync(refusal.Message, title);
                    await LoadAsync();
                    break;
                case TileActionOutcome.Validation when keepForm:
                    var errors = new Dictionary<string, string>(refusal.FieldErrors);
                    if (errors.Count == 0)
                        errors["general"] = refusal.Message;
                    SetErrors(errors);
                    break;
                default:
                    if (keepForm && IsShipFormOpen)
                        FormError = refusal.Message;
                    else
                        await _dialogService.ShowInfoAsync(refusal.Message, title);
                    break;
            }
        }

        private void SetErrors(IReadOnlyDictionary<string, string> errors)
        {
            CarrierError = errors.TryGetValue("carrier", out var carrier) ? carrier : string.Empty;
            TrackingNumberError = errors.TryGetValue("trackingNumber", out var number) ? number : string.Empty;
            TrackingUrlError = errors.TryGetValue("trackingUrl", out var url) ? url : string.Empty;
            FormError = errors.TryGetValue("general", out var general) ? general : string.Empty;
        }
    }
}
