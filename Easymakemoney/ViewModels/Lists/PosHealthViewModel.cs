using System.Net;
using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// Écran « Santé de la caisse » (vignette caisse.sante), en lecture seule : l'état global, l'heure de la vérification,
    /// le dernier rapprochement et la liste des points vérifiés. 403 : « Réservé au gérant ».
    /// </summary>
    public partial class PosHealthViewModel : BaseViewModel
    {
        public const string OfflineText = "Hors connexion : l'état de la caisse n'est pas disponible.";
        public const string NoCheckText = "Aucun point à signaler.";

        private readonly IPosHealthService _service;
        private readonly IDialogService _dialogService;

        public PosHealthViewModel(IPosHealthService service, IDialogService dialogService)
        {
            _service = service;
            _dialogService = dialogService;
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasHealth), nameof(HasReconcile), nameof(HasNoCheck))]
        private PosHealth? _health;

        public bool HasHealth => Health != null;

        public bool HasReconcile => Health?.Reconcile != null;

        public ObservableCollection<PosHealthCheck> Checks { get; } = new();

        public bool HasNoCheck => Health != null && Checks.Count == 0;

        /// <summary>Texte à la place de l'état (hors connexion, réservé au gérant) ; vide quand l'état s'affiche.</summary>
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
                var health = await _service.GetAsync();
                Checks.Clear();
                foreach (var check in health.Checks)
                    Checks.Add(check);
                Notice = string.Empty;
                Health = health;
            }
            catch (ApiException ex) when (ex.ApiError.Code == "NO_CONNECTION")
            {
                Clear(OfflineText);
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
            {
                Clear(PosHealthErrors.ManagerOnlyText);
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
            Checks.Clear();
            Health = null;
            Notice = notice;
        }

        [RelayCommand]
        private Task Refresh() => LoadAsync();
    }
}
