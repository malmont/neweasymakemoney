using System.Net;
using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// Mise en ligne d'un article depuis la commande fournisseur (lot EN-LIGNE-CANAUX, 17/12/2026) : deux interrupteurs en tête
    /// de l'écran du produit, « En ligne sur le web (et l'appli) » (isWeb) et « En vente en caisse » (isPos).
    /// Envoi immédiat de la seule clé changée ; interrupteurs bloqués pendant l'envoi ; refus = retour à l'ancienne valeur et
    /// message en clair. Couper le web demande une confirmation. Les droits restent au serveur (un 403 s'affiche en clair).
    /// </summary>
    public partial class ProductChannelsViewModel : ObservableObject
    {
        public const string ConfirmOfflineTitle = "Retirer de la boutique ?";
        public const string ConfirmOfflineMessage = "Le produit ne sera plus visible sur la boutique ni dans l'appli.";

        private readonly IProductChannelsService _service;
        private readonly IDialogService _dialogService;
        private bool _applying;

        public ProductChannelsViewModel(IProductChannelsService service, IDialogService dialogService)
        {
            _service = service;
            _dialogService = dialogService;
        }

        public int ProductId { get; private set; }

        /// <summary>Dernier changement lancé par un interrupteur (attendu par les essais).</summary>
        public Task LastChange { get; private set; } = Task.CompletedTask;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanToggleWeb), nameof(CanTogglePos))]
        private bool isLoaded;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanToggleWeb), nameof(CanTogglePos))]
        private bool isSending;

        [ObservableProperty]
        private bool isWeb;

        [ObservableProperty]
        private bool isPos;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanToggleWeb))]
        private bool webLocked;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanTogglePos))]
        private bool posLocked;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasLockText))]
        private string lockText = string.Empty;

        /// <summary>Lecture refusée (403) : une ligne discrète au lieu des interrupteurs.</summary>
        [ObservableProperty]
        private bool noAccess;

        public bool CanToggleWeb => IsLoaded && !IsSending && !WebLocked;
        public bool CanTogglePos => IsLoaded && !IsSending && !PosLocked;
        public bool HasLockText => LockText.Length > 0;
        public string NoAccessText => ProductChannelErrors.NoAccessText;

        public async Task LoadAsync(int productId)
        {
            ProductId = productId;
            NoAccess = false;
            try
            {
                var channels = ProductChannels.Parse(await _service.GetAsync(productId));
                if (channels == null)
                {
                    IsLoaded = false;
                    return;
                }
                Apply(channels);
                IsLoaded = true;
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
            {
                IsLoaded = false;
                NoAccess = true;
            }
            catch (Exception ex)
            {
                // Lecture impossible : la section reste cachée, l'écran des variantes fonctionne comme avant.
                Debug.WriteLine($"[ProductChannels] lecture impossible : {ex.Message}");
                IsLoaded = false;
            }
        }

        partial void OnIsWebChanged(bool oldValue, bool newValue)
        {
            if (!_applying)
                LastChange = ChangeAsync(ProductChannelsService.KeyWeb, oldValue, newValue);
        }

        partial void OnIsPosChanged(bool oldValue, bool newValue)
        {
            if (!_applying)
                LastChange = ChangeAsync(ProductChannelsService.KeyPos, oldValue, newValue);
        }

        private async Task ChangeAsync(string key, bool oldValue, bool newValue)
        {
            var allowed = key == ProductChannelsService.KeyWeb ? CanToggleWeb : CanTogglePos;
            if (!allowed)
            {
                Set(key, oldValue);
                return;
            }

            if (key == ProductChannelsService.KeyWeb && !newValue)
            {
                var confirmed = await _dialogService.ConfirmAsync(ConfirmOfflineTitle, ConfirmOfflineMessage, "Retirer", "Annuler");
                if (!confirmed)
                {
                    Set(key, oldValue);
                    return;
                }
            }

            IsSending = true;
            try
            {
                var channels = ProductChannels.Parse(await _service.SetAsync(ProductId, key, newValue));
                if (channels != null)
                    Apply(channels);
            }
            catch (ApiException ex)
            {
                Set(key, oldValue);
                var text = ProductChannelErrors.Text(ex);
                if (text != null)
                    await _dialogService.ShowInfoAsync(text);
                else
                    await _dialogService.ShowErrorAsync(ex);
                if (ProductChannelErrors.IsLock(ex))
                    await ReloadQuietlyAsync();
            }
            catch (Exception ex)
            {
                // Issue incertaine (réseau) : ancienne valeur, puis relecture de l'état réel.
                Set(key, oldValue);
                await _dialogService.ShowErrorAsync(ex);
                await ReloadQuietlyAsync();
            }
            finally
            {
                IsSending = false;
            }
        }

        private async Task ReloadQuietlyAsync()
        {
            try
            {
                var channels = ProductChannels.Parse(await _service.GetAsync(ProductId));
                if (channels != null)
                    Apply(channels);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ProductChannels] relecture impossible : {ex.Message}");
            }
        }

        private void Apply(ProductChannels channels)
        {
            _applying = true;
            try
            {
                IsWeb = channels.IsWeb;
                IsPos = channels.IsPos;
                WebLocked = channels.WebLocked;
                PosLocked = channels.PosLocked;
                LockText = channels.LockText;
            }
            finally
            {
                _applying = false;
            }
        }

        private void Set(string key, bool value)
        {
            _applying = true;
            try
            {
                if (key == ProductChannelsService.KeyWeb)
                    IsWeb = value;
                else
                    IsPos = value;
            }
            finally
            {
                _applying = false;
            }
        }
    }
}
