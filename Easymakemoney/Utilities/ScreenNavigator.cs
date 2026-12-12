using Newtonsoft.Json.Linq;

namespace Easymakemoney.Utilities
{
    /// <summary>
    /// Traduit un code d'écran du backend (vignettes d'accueil, conseils du guide) en navigation dans l'application.
    /// Un code inconnu ne fait rien : la carte reste informative.
    /// </summary>
    public static class ScreenNavigator
    {
        /// <summary>
        /// Vrai si <see cref="OpenAsync"/> sait ouvrir ce code avec ces paramètres (mêmes conditions que le switch) ; sinon la vignette
        /// renvoie à la gestion web. À tenir à jour avec le switch : un essai vérifie les codes connus.
        /// </summary>
        public static bool CanOpen(string? screen, JToken? parameters)
        {
            var values = parameters as JObject;
            int Int(string name) => values?.Value<int?>(name) ?? 0;
            return screen switch
            {
                "documents.scan" or "campagnes.new" or "stock.low" or "articles" or "locations" or "pertes.home" or "pertes.constats"
                    or "pertes.exercices" or "tresorerie" or "conseils" or "simulateur" or "groupe.transferts" or "pertes.boitiers"
                    or "commandes.a_expedier" or "caisse.sante" or "groupe.invitations" or "abonnements.messages"
                    or "equipe.feuilles" or "equipe.pointages" or "equipe.planning" or "equipe" or "periode"
                    or "preparation" or "periode.preparation" => true,
                "reservations" => IsPendingReservations(values),
                "periode.budget" => Int("periodId") > 0,
                "pertes.constat" => Int("id") > 0,
                "voyages.suivi" => Int("tripId") > 0,
                "documents.review" => Int("documentId") > 0,
                _ => false,
            };
        }

        /// <summary>L'écran des réservations ne montre que celles en attente : status absent ou « pending ».</summary>
        private static bool IsPendingReservations(JObject? values) =>
            values?.Value<string?>("status") is null or "pending";

        /// <summary>« Page?Week=2026-12-07 » si la valeur est une date AAAA-MM-JJ ; sinon la page seule (semaine ou jour en cours).</summary>
        public static string WithParameter(string page, string name, string? value) =>
            Models.TeamTime.Day(value) is { } day ? $"{page}?{name}={Models.TeamTime.Iso(day)}" : page;

        /// <summary>Route du tableau de bord d'une période ; sans identifiant, l'écran ouvre la période en cours.</summary>
        public static string PeriodRoute(int periodId) =>
            periodId > 0 ? $"{nameof(DashBoardCollectionPage)}?PeriodId={periodId}" : nameof(DashBoardCollectionPage);

        /// <summary>Route du raccourci « Préparer une période » ; sans identifiant, la période en cours.</summary>
        public static string PreparationRoute(int periodId) =>
            periodId > 0 ? $"{nameof(PreparationPage)}?PeriodId={periodId}" : nameof(PreparationPage);

        public static async Task<bool> OpenAsync(string? screen, JToken? parameters, JToken? figures = null,
            string? title = null, string? intro = null, string? currency = null, HomeTile? tile = null)
        {
            if (Shell.Current is not { } shell || string.IsNullOrWhiteSpace(screen))
                return false;

            var values = parameters as JObject;
            int Int(string name) => values?.Value<int?>(name) ?? 0;

            switch (screen)
            {
                case "documents.scan":
                    var type = values?.Value<string>("type") is "facture" ? "facture" : "note";
                    await shell.GoToAsync($"{nameof(DocumentReadPage)}?Type={type}");
                    return true;

                case "campagnes.new":
                    var from = Int("fromCampaignId");
                    await shell.GoToAsync(from > 0 ? $"{nameof(CampaignFormPage)}?FromCampaignId={from}" : nameof(CampaignFormPage));
                    return true;

                case "stock.low" when tile != null:
                    await shell.GoToAsync(nameof(StockLowPage), new ShellNavigationQueryParameters { ["Tile"] = tile });
                    return true;

                case "stock.low":
                case "articles":
                    var items = figures is JArray array ? array.ToObject<List<LowStockItem>>() ?? new() : new();
                    foreach (var item in items)
                        item.Currency = currency;
                    await shell.GoToAsync(nameof(StockLowPage), new ShellNavigationQueryParameters
                    {
                        ["Items"] = items,
                        ["Title"] = title ?? "Articles",
                        ["Intro"] = intro ?? string.Empty,
                    });
                    return true;

                case "periode.budget" when Int("periodId") > 0:
                    await shell.GoToAsync($"{nameof(PeriodBudgetPage)}?PeriodId={Int("periodId")}");
                    return true;

                case "locations":
                    // Conseils de location (RENT1 à RENT3) : l'écran des statistiques de location.
                    await shell.GoToAsync(nameof(RentalStatisticsPage));
                    return true;

                case "pertes.home":
                case "pertes.constats":
                    var onlyNew = values?["isNew"] is { } isNew && (isNew.Type == JTokenType.Boolean ? isNew.Value<bool>() : isNew.ToString() == "1");
                    await shell.GoToAsync(onlyNew ? $"{nameof(LossFindingListPage)}?Filter=new" : nameof(LossFindingListPage));
                    return true;

                case "pertes.exercices":
                    await shell.GoToAsync(nameof(LossExercisePage));
                    return true;

                case "pertes.constat" when Int("id") > 0:
                    await shell.GoToAsync($"{nameof(LossFindingPage)}?FindingId={Int("id")}");
                    return true;

                case "tresorerie":
                    await shell.GoToAsync(nameof(TreasuryPage));
                    return true;

                case "voyages.suivi" when Int("tripId") > 0:
                    await shell.GoToAsync($"{nameof(TripFollowUpPage)}?TripId={Int("tripId")}");
                    return true;

                case "conseils":
                    var adviceId = Int("adviceId");
                    await shell.GoToAsync(adviceId > 0 ? $"{nameof(AdvicePage)}?AdviceId={adviceId}" : nameof(AdvicePage));
                    return true;

                case "simulateur" when Int("periodId") > 0:
                    var query = new ShellNavigationQueryParameters { ["PeriodId"] = Int("periodId") };
                    if (values?["promotion"] is JObject promotion && promotion.Value<double?>("percent") is { } percent && percent > 0)
                    {
                        query["PromotionPercent"] = percent;
                        query["ProductIds"] = promotion["productIds"] is JArray ids ? ids.Values<int>().ToList() : new List<int>();
                    }
                    await shell.GoToAsync(nameof(PeriodSimulationPage), query);
                    return true;

                case "groupe.transferts":
                    await shell.GoToAsync(nameof(GroupTransfersPage));
                    return true;

                case "pertes.boitiers":
                    await shell.GoToAsync(nameof(LossHardwarePage));
                    return true;

                case "commandes.a_expedier":
                    await shell.GoToAsync(nameof(OrdersToShipPage));
                    return true;

                case "reservations" when IsPendingReservations(values):
                    await shell.GoToAsync(nameof(ShopReservationsPage));
                    return true;

                case "caisse.sante":
                    await shell.GoToAsync(nameof(PosHealthPage));
                    return true;

                case "groupe.invitations":
                    await shell.GoToAsync(nameof(GroupInvitationsPage));
                    return true;

                case "abonnements.messages":
                    await shell.GoToAsync(nameof(SubscriberThreadsPage));
                    return true;

                // Écrans Équipe : week = un lundi AAAA-MM-JJ, date = un jour ; absents, la semaine ou le jour en cours.
                case "equipe.feuilles":
                    await shell.GoToAsync(WithParameter(nameof(TeamTimesheetsPage), "Week", values?.Value<string?>("week")));
                    return true;

                case "equipe.pointages":
                    await shell.GoToAsync(WithParameter(nameof(TeamClockPage), "Date", values?.Value<string?>("date")));
                    return true;

                case "equipe.planning":
                    await shell.GoToAsync(WithParameter(nameof(TeamPlanningPage), "Week", values?.Value<string?>("week")));
                    return true;

                case "equipe":
                    await shell.GoToAsync(WithParameter(nameof(TeamMailsPage), "Week", values?.Value<string?>("week")));
                    return true;

                case "documents.review" when Int("documentId") > 0:
                    await shell.GoToAsync($"{nameof(InvoiceReviewPage)}?DocumentId={Int("documentId")}");
                    return true;

                case "simulateur":
                    // Sans periodId : « Mon plan » (lot PREV-M), budgets du plan et « Est-ce que je peux dépenser… ? ».
                    await shell.GoToAsync(nameof(PrevPlanPage));
                    return true;

                case "preparation":
                case "periode.preparation":
                    // « Préparer une période » : raccourci vers les budgets proposés ; sans periodId, la période en cours.
                    await shell.GoToAsync(PreparationRoute(Int("periodId")));
                    return true;

                case "periode":
                    // Vignettes « plan » et « plan-alerts » : le tableau de bord de la période, qui porte le suivi du plan ;
                    // sans periodId, la période en cours.
                    await shell.GoToAsync(PeriodRoute(Int("periodId")));
                    return true;

                default:
                    return false;
            }
        }
    }
}
