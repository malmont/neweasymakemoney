using System.Net;
using Easymakemoney.Services.Api;
using Easymakemoney.Services.Dialog;

namespace Easymakemoney.ViewModels.Lists
{
    /// <summary>
    /// « Qui est là » (lot PREV-M) : les personnes pointées en ce moment dans la boutique, en lecture seule. Le pointage se fait au
    /// terminal de la caisse. Lu à l'ouverture et sur « Actualiser », jamais en boucle ; hors connexion, aucune liste ancienne.
    /// </summary>
    public partial class TeamPresenceViewModel : BaseViewModel
    {
        private readonly ITeamPresenceService _service;
        private readonly IDialogService _dialogService;

        public TeamPresenceViewModel(ITeamPresenceService service, IDialogService dialogService)
        {
            _service = service;
            _dialogService = dialogService;
        }

        public ObservableCollection<TeamPresent> Presents { get; } = new();

        /// <summary>Texte à la place de la liste : personne, module coupé, accès refusé ou hors connexion ; vide quand la liste s'affiche.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNotice))]
        private string _notice = string.Empty;

        public bool HasNotice => Notice.Length > 0;

        [ObservableProperty]
        private string _countText = string.Empty;

        public const string EmptyText = "Personne n'est pointé en ce moment.";
        public const string ModuleInactiveText = "Le module Équipe n'est pas actif pour cette boutique.";
        public const string ForbiddenText = "La liste « Qui est là » est réservée au gérant de la boutique.";
        public const string OfflineText = "Hors connexion : la liste « Qui est là » n'est pas disponible.";

        public async Task LoadAsync()
        {
            if (IsBusy)
                return;

            IsBusy = true;
            try
            {
                var result = await _service.GetPresentsAsync();
                Presents.Clear();
                foreach (var present in result.presents)
                    Presents.Add(present);
                var count = Presents.Count;
                CountText = count == 0 ? string.Empty : count == 1 ? "1 personne pointée" : $"{count} personnes pointées";
                Notice = count == 0 ? EmptyText : string.Empty;
            }
            catch (ApiException ex) when (ex.ApiError.Code == "MODULE_INACTIVE")
            {
                Clear(ModuleInactiveText);
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
            {
                Clear(ForbiddenText);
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

        private void Clear(string notice)
        {
            Presents.Clear();
            CountText = string.Empty;
            Notice = notice;
        }
    }
}
