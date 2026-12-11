using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// Écran « Alertes » (lot NOTIF-VIGNETTES) : jusqu'à 20 vignettes, les plus importantes d'abord, la même liste que l'accueil en plus
    /// longue. Une alerte dont l'écran n'existe pas dans l'application renvoie à la gestion web. Hors connexion, aucune liste ancienne.
    /// </summary>
    public partial class AlertsViewModel : BaseViewModel
    {
        public const int Limit = 20;
        public const string EmptyText = "Aucune alerte en ce moment.";
        public const string OfflineText = "Hors connexion : les alertes ne sont pas disponibles.";
        public const string WebOnlyMessage = "Cette alerte se règle dans la gestion web, depuis un ordinateur.";
        public const string DismissFailedText = "L'alerte n'a pas pu être masquée. Réessayez plus tard.";

        private readonly IHomeTilesService _service;
        private readonly IDialogService _dialogService;

        public AlertsViewModel(IHomeTilesService service, IDialogService dialogService)
        {
            _service = service;
            _dialogService = dialogService;
        }

        public ObservableCollection<HomeTile> Tiles { get; } = new();

        /// <summary>Texte à la place de la liste : aucune alerte ou hors connexion ; vide quand la liste s'affiche.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNotice))]
        private string _notice = string.Empty;

        public bool HasNotice => Notice.Length > 0;

        [ObservableProperty]
        private string _countText = string.Empty;

        /// <summary>Point d'entrée des essais : ouverture d'un écran de l'application (vrai si l'écran a été ouvert).</summary>
        public Func<HomeTile, Task<bool>> OpenScreenAsync { get; set; } = tile =>
            Utilities.ScreenNavigator.OpenAsync(tile.Screen, tile.action?.@params, tile.figures, tile.title, tile.text, tile.currency, tile);

        public async Task LoadAsync()
        {
            if (IsBusy)
                return;

            IsBusy = true;
            try
            {
                // L'application est en français : les textes du serveur aussi, quelle que soit la langue du téléphone.
                var tiles = await _service.GetTilesAsync("fr", Limit);
                Tiles.Clear();
                foreach (var tile in tiles.OrderByDescending(tile => tile.priority).Take(Limit))
                    Tiles.Add(tile);
                Count();
            }
            catch (ApiException ex) when (ex.ApiError.Code == "NO_CONNECTION")
            {
                Clear(OfflineText);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                Clear(OfflineText);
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

        [RelayCommand]
        private async Task Open(HomeTile? tile)
        {
            if (tile == null || string.IsNullOrWhiteSpace(tile.Screen))
                return;

            if (tile.IsWebOnly)
            {
                await _dialogService.ShowInfoAsync(WebOnlyMessage, tile.title ?? "Alerte");
                return;
            }

            await OpenScreenAsync(tile);
        }

        [RelayCommand]
        private async Task Dismiss(HomeTile? tile)
        {
            if (tile == null || !tile.dismissible)
                return;

            try
            {
                await _service.DismissAsync(tile.id);
                Tiles.Remove(tile);
                Count();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Alerte non écartée : {ex.Message}");
                await _dialogService.ShowInfoAsync(DismissFailedText);
            }
        }

        private void Count()
        {
            var count = Tiles.Count;
            CountText = count == 0 ? string.Empty : count == 1 ? "1 alerte" : $"{count} alertes";
            Notice = count == 0 ? EmptyText : string.Empty;
        }

        private void Clear(string notice)
        {
            Tiles.Clear();
            CountText = string.Empty;
            Notice = notice;
        }
    }
}
