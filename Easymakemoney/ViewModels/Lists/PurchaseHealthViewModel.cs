using System.Net;
using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>Une durée proposée : « 6 mois ».</summary>
    public sealed record PurchaseHealthRange(int Months)
    {
        public string Label => Months == 1 ? "1 mois" : $"{Months} mois";
    }

    /// <summary>
    /// Écran « Mes achats » (lot LISIBILITÉ-B), en lecture seule : l'argent placé dans le stock, une carte par commande reçue,
    /// les articles qui dorment. 403 : « Réservé au gérant » ; 429 : attendre une minute ; hors connexion : un texte, sans fenêtre.
    /// </summary>
    public partial class PurchaseHealthViewModel : BaseViewModel
    {
        public const string OfflineText = "Hors connexion : « Mes achats » n'est pas disponible.";

        private readonly IPurchaseHealthService _service;
        private readonly IDialogService _dialogService;
        private bool _reloadPending;

        public PurchaseHealthViewModel(IPurchaseHealthService service, IDialogService dialogService)
        {
            _service = service;
            _dialogService = dialogService;
            Ranges = PurchaseHealth.MonthChoices.Select(months => new PurchaseHealthRange(months)).ToList();
            _selectedRange = Ranges.First(range => range.Months == PurchaseHealth.DefaultMonths);
        }

        public IReadOnlyList<PurchaseHealthRange> Ranges { get; }

        [ObservableProperty]
        private PurchaseHealthRange _selectedRange;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasHealth))]
        private PurchaseHealth? _health;

        public bool HasHealth => Health != null;

        public ObservableCollection<PurchaseOrderHealth> Orders { get; } = new();

        public ObservableCollection<DormantItem> DormantItems { get; } = new();

        public ObservableCollection<string> Caveats { get; } = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNotice))]
        private string _notice = string.Empty;

        public bool HasNotice => Notice.Length > 0;

        public bool HasCaveats => Caveats.Count > 0;

        partial void OnSelectedRangeChanged(PurchaseHealthRange value) => _ = ReloadAsync();

        private async Task ReloadAsync()
        {
            if (IsBusy)
            {
                // Une durée choisie pendant une lecture est relue juste après.
                _reloadPending = true;
                return;
            }
            await LoadAsync();
        }

        public async Task LoadAsync()
        {
            if (IsBusy)
                return;

            IsBusy = true;
            try
            {
                do
                {
                    _reloadPending = false;
                    await LoadOnceAsync();
                }
                while (_reloadPending);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task LoadOnceAsync()
        {
            try
            {
                var health = await _service.GetAsync(SelectedRange.Months);
                Fill(health);
                Notice = string.Empty;
            }
            catch (ApiException ex) when (ex.ApiError.Code == "NO_CONNECTION")
            {
                Clear(OfflineText);
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
            {
                Clear(PurchaseHealth.ManagerOnlyText);
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.TooManyRequests)
            {
                Clear(PurchaseHealth.TooManyRequestsText);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                Clear(string.Empty);
                await _dialogService.ShowErrorAsync(ex);
            }
        }

        private void Fill(PurchaseHealth health)
        {
            Orders.Clear();
            foreach (var order in health.Orders)
                Orders.Add(order);
            DormantItems.Clear();
            foreach (var item in health.DormantItems)
                DormantItems.Add(item);
            Caveats.Clear();
            foreach (var caveat in health.CaveatTexts)
                Caveats.Add(caveat);
            OnPropertyChanged(nameof(HasCaveats));
            Health = health;
        }

        private void Clear(string notice)
        {
            Orders.Clear();
            DormantItems.Clear();
            Caveats.Clear();
            OnPropertyChanged(nameof(HasCaveats));
            Health = null;
            Notice = notice;
        }

        [RelayCommand]
        private Task Refresh() => LoadAsync();
    }
}
