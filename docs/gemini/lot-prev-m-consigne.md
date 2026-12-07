# Lot PREV-M : les prévisions dans l'application de gestion (et « Qui est là »)

Consigne de Claude du 04/12/2026. Lot de la file d'attente (`GEMINI.md` § 1 ter) : **plan d'abord**, aucun code avant « plan validé,
code » dans la boîte aux lettres. Plan : `docs/gemini/lot-prev-m-plan.md`. Code ensuite sur `feature/lot-prev-m`, depuis `main` à jour.

C'est un lot de **fonction** (écrans et services), pas seulement des tests. Les règles de `GEMINI.md` § 2 restent toutes valables.

## Pourquoi ce lot

Le backend sait maintenant faire des **prévisions** (lots PREV) : simuler 1 à 12 mois, valider un plan qui écrit les budgets des périodes,
faire proposer trois scénarios par l'IA, et suivre le plan en direct. Le gérant les a sur le web. Le propriétaire les veut aussi sur le
téléphone, **en réutilisant ce qui existe déjà dans l'application** : les vignettes d'accueil et les conseils (comme « baissez les prix »).
Pas de nouvel univers graphique : mêmes cartes, mêmes couleurs, même navigation par `ScreenNavigator`.

## Ce que porte ce lot (périmètre décidé)

1. **La vignette « plan » de l'accueil.** La route existante `gestion/accueil/vignettes` renvoie une vignette `id: "plan"`, `figures[0] =
   {color, sales, salesEarly, profitability, linesOver, linesWarning}`, `action {screen: "simulateur"}` **sans** `periodId`.
   Aujourd'hui `ScreenNavigator` ne connaît que `simulateur` **avec** `periodId` (l'ancien simulateur d'une période,
   `PeriodSimulationPage`) : sans `periodId`, il renvoie `false`. Il faut un nouveau cas qui ouvre l'écran de suivi ci-dessous, **sans
   casser** l'ancien.
2. **L'écran « Mon plan » (suivi en direct, lecture seule).** `GET /api/gestion/prev/suivi?locale=fr`. Résumé du contrat en annexe A.
   Quatre postes (achats, voyage, publicité, autres) avec prévu, réel, « il vous reste », couleur ; les ventes attendues et réelles ;
   la rentabilité. Sans plan : un état vide qui explique, avec un bouton « Me faire proposer des budgets » (point 3).
3. **« Proposez-moi des budgets » (l'IA propose, le gérant confirme).** `GET /api/gestion/prev/propositions/options`, puis
   `POST /api/gestion/prev/propositions` → trois scénarios (forte, moyenne, prudente) en cartes, avec le commentaire de l'IA lu par
   `GET /api/gestion/console/conversations/{id}`. « Confirmer » = `POST /api/gestion/prev/plans` avec les `inputs` et le `previewHash`
   du scénario choisi. **L'IA ne valide jamais** : la validation est un geste du gérant, avec une fenêtre de confirmation qui dit ce qui
   sera écrit (budgets des périodes, voyage d'achat).
4. **« Qui est là ».** Une simple liste des personnes présentes en ce moment dans la boutique (le pointage se fait au terminal de la
   caisse, pas ici). Route : `GET /api/site/equipe/presents`. **Pas** de planning, **pas** de pointage, **pas** de salaire sur le
   téléphone (décision du propriétaire). Route **en ligne** depuis le 28/11 : contrat en annexe B.

**Hors périmètre** (ne pas faire, même si c'est tentant) : le formulaire complet de simulation (mois, achats, publicité, promotions,
voyage…), qui reste sur le web ; les préférences d'alerte par courriel (pas encore figées côté serveur, un lot suivant) ; la
notification sur le téléphone (PREV-5b, pas codée) ; les repères du secteur (PREV-8).

## Règles propres à ce lot

- **Ce sont des estimations.** Chaque écran porte la mention « Estimations » (le serveur renvoie `notice: "ESTIMATES"`).
- **Montants en cents entiers** dans la devise du site : mise en forme par `MoneyHelper`, jamais de `double` pour un montant.
- **Codes à traduire** (jamais montrés bruts) : les `caveats` (ESTIMATES, NO_MARGIN_HISTORY, ADS_EFFECT_ASSUMED_ZERO, SHORT_HISTORY,
  NO_CASH_BALANCE, CASH_BALANCE_DATED, LAST_YEAR_MISSING_USED_PACE, STOCK_RUNS_OUT), les `status` et `reason`, `EARLY_IN_PERIOD`.
  Un code inconnu donne un texte neutre, pas un plantage.
- **Refus du serveur**, chacun avec un texte en français pour le gérant :
  - 429 `TOO_MANY_REQUESTS` (en-tête `Retry-After`) ;
  - 403 `AI_NOT_INCLUDED` ;
  - 402 `AI_CREDITS_EXHAUSTED` ;
  - 429 `AI_DAILY_LIMIT` ;
  - 409 `PREVIEW_CHANGED` : le corps porte une `simulation` à jour. On la montre, et le gérant confirme à nouveau ; aucun nouvel envoi
    automatique ;
  - 409 `TRIP_OVERLAP` ;
  - 404 `NO_PLAN`.
- **Jamais afficher `validatedBy`** (c'est un courriel).
- **Rôles** : le gérant a tout. Le directeur peut lire le suivi, mais pas « Proposez-moi des budgets » (le serveur le refuse) : le bouton
  est caché pour lui, et un 403 reste géré proprement.
- **Pas de double envoi** : `IsBusy` posé avant l'appel et levé dans un `finally` (voir les constats de R1).
- **Hors connexion** : le suivi peut être servi par le cache des lectures (`OfflineCacheHandler`), avec la date de la dernière lecture.
  Aucune écriture hors connexion.
- **Tests** : chaque ViewModel neuf a ses tests (chargement, état vide, chaque refus ci-dessus, confirmation, directeur). Le nouveau
  cas de `ScreenNavigator` et l'ancien `simulateur` avec `periodId` sont testés tous les deux.

## Ce que le plan doit contenir

1. Les fichiers créés et modifiés, en réutilisant les services, modèles et contrôles existants (`HomeTile`, `AdviceViewModel`,
   `AdvicePage`, `HttpService`, `MoneyHelper`, `OfflineCacheHandler`, `ScreenNavigator`) : dis ce que tu réutilises, et pourquoi tu crées
   le reste.
2. Le dessin de chaque écran en quelques lignes (ce que voit le gérant, dans l'ordre).
3. La liste des tests, au plus 40.
4. Tes questions, en particulier si un champ du contrat ne suffit pas à l'écran.

Le point 2 (suivi) dépend de PREV-4, **pas encore en ligne** : code-le sur le contrat, la mise en service suivra son train. Les points
3 et 4 s'appuient sur des routes en ligne. La vignette « plan » arrive avec PREV-4.

## Annexe A : résumé du contrat (source : `docs/prev-gestion.md` du backend, transmis par le chaperon le 04/12)

**Règles communes**
- Accès : rôle ROLE_ADMIN (le gérant) et module de la gestion. L'agence est fermée. Le directeur entré peut simuler, valider et lire
  le suivi ; PREV-6 lui est fermé.
- Dates au format AAAA-MM-JJ, en jours du magasin.
- Limite : 30 appels par minute et par site.

**PREV-4, le suivi** : `GET /api/gestion/prev/suivi?locale=fr|en`. Lecture seule, sans coût d'IA.
- Jamais d'erreur sans plan : `200 {plan: null, reason: NO_PLAN | NO_PERIOD | PERIOD_NOT_IN_PLAN, color: "none"}`.
- Sinon : `{plan, period, window{from, to, days, elapsedDays}, color, lines[], sales, profitability}`.
- `lines[]` (purchases, trip, advertising, other) :
  - `planned`, `actual` ;
  - `remaining` (« il vous reste », négatif si dépassé) ;
  - `ratio` (1.0 = 100 %, `null` si le prévu vaut 0) ;
  - `status` `ok | warning` (80 %) `| over` (100 %) `| none` ;
  - `color` `green | orange | red | none`.
- `sales` :
  - `expected`, `actual`, `planned` ;
  - `gap` (ratio, `null` le premier jour) ;
  - `status` `on_track | behind` (plus de 10 % de retard) `| far_behind` (plus de 25 %) `| none` ;
  - `color`, `early`, et `notice: "EARLY_IN_PERIOD"` avant le 7e jour ou avec moins de 3 jours de ventes.
- `profitability` :
  - `resultToDate`, `grossMarginToDate`, `fixedCostsToDate` ;
  - `projectedResult`, `projectedSales` ;
  - `breakEvenSales` (`null` possible) ;
  - `status` `profitable | below_break_even`, `color`, `early`.
- `color` est la pire couleur du jour. Tôt dans la période, les ventes et la rentabilité n'entrent pas dans `color`.

**PREV-6, les propositions de l'IA**
- `GET /api/gestion/prev/propositions/options` : les bornes par défaut (forte ×1,2, moyenne ×1, prudente ×0,8 sans promotion), à
  afficher et à rendre modifiables.
- `POST /api/gestion/prev/propositions {inputs?, bounds?, locale?}` → 202 :
  - trois scénarios tout de suite, chacun `{key, bounds, inputs, simulation}`, avec un `previewHash` dans la simulation ;
  - `commentary {conversationId, messageId}`.
- Coût : 2 unités d'IA, rendues en cas d'échec.

**La simulation d'un scénario** : `{notice, from, to, months[], assumptions, caveats[], previewHash}`.
- Un mois contient : `index`, `from`, `to`, `sales{central, low, high, …}`, `grossMargin`, `charges{fixed, ads, trip, expenseNotes,
  total}`, `purchases`, `result{central, low, high}`, `breakEvenSales`, `stockEnd`, `treasury{central, low, high}` (`null` sans solde).
- Montre la valeur centrale et la fourchette (basse et haute), sans graphique compliqué.

**PREV-2, valider**
- `POST /api/gestion/prev/plans` : corps = les `inputs` du scénario + le `previewHash`. Réponse `201 {plan, skipped[]}`.
- `skipped[]` : `{periodId, periodKey, reason: PERIOD_CLOSED}`, une période fermée n'est pas touchée. Il faut le dire au gérant.
- Tout ou rien.
- `GET /api/gestion/prev/plans/current` : la version, les entrées, la simulation et les budgets. Sans plan : `404 NO_PLAN`.

## Annexe B : « Qui est là » (source : `docs/equipe.md` § 16.1 du backend, transmis par le chaperon le 04/12)

`GET /api/site/equipe/presents`. En ligne depuis le train 252 (EQ-6d). Lecture seule, aucun appel à l'IA.

**Rôles**
- Gérant : ROLE_ADMIN du site.
- Directeur d'un groupe entré dans la boutique : admis, mais il ne voit que les prénoms.
- Employé et agence : fermés.

**Réponse 200** (`Cache-Control: private, no-store`) : `{ at, presents: [ { memberId, firstName, since, onBreak } ] }`.
- `at` : l'heure du serveur, en UTC (ATOM).
- `memberId` : entier, **absent pour le directeur**. Le modèle le tolère nul.
- `firstName` : le prénom seul.
- `since` : l'heure de la dernière arrivée, à l'heure du magasin (ATOM), ou `null`.
- `onBreak` : vrai si la personne est en pause.

L'ordre est stable : par prénom, puis par fiche. La liste vide est un 200 avec `presents: []`, à montrer comme « Personne n'est pointé
en ce moment ».

**Refus**
- 401 : le jeton est expiré, on suit le circuit habituel de renouvellement.
- 403 `MODULE_INACTIVE` : le module Équipe est coupé. On cache la section, sans message d'erreur.
- Autre 403 : rôle insuffisant.

**Rafraîchissement** : à l'ouverture de l'écran et en tirant la liste vers le bas. **Pas de sondage automatique.** Hors connexion :
pas de cache de cette liste. Une présence d'hier n'a aucun sens : on affiche « hors connexion ».

**Jamais sur le téléphone** : les coordonnées, les taux, le brut, les motifs des corrections, les codes de pointage.

## Ajout du 07/12/2026 (message 27) : périmètre confirmé par le propriétaire, et « Est-ce que je peux dépenser… ? »

**Ce qui a changé côté serveur depuis le 04/12**
- PREV-4 (le suivi) et la vignette « plan » sont **en ligne** depuis le 06/12 (train 313). Unités du contrat § 8 r2 : tous les
  montants en **cents entiers** ; `lines[].ratio` = réel / prévu (`null` sans prévu). Le reste de l'annexe A est inchangé.
- PREV-7 (« Est-ce que je peux dépenser… ? ») est **en ligne** depuis le 06/12. Il entre dans ce lot : point 5 ci-dessous et annexe C.

**Périmètre sur le téléphone, décidé par le propriétaire le 07/12** : on regarde et on décide vite ; on prépare sur le web.
1. Vignette « plan » (inchangé).
2. « Mon plan » : le suivi en direct, plus le plan suivi en lecture (`GET /api/gestion/prev/plans/current` : version, dates, budgets
   par période ; 404 `NO_PLAN` = pas d'erreur).
3. « Proposez-moi des budgets » (inchangé) : c'est le seul moyen de créer un plan depuis le téléphone, puisque le formulaire complet
   reste sur le web.
4. « Qui est là » (inchangé).
5. **NOUVEAU : « Est-ce que je peux dépenser… ? »** sur l'écran « Mon plan », sous le suivi (annexe C). Cas d'usage : le gérant est en
   voyage d'achat ou devant un fournisseur.

Toujours hors périmètre : le simulateur complet, « Comparer deux variantes », les repères du secteur, les préférences d'alerte, la
notification sur le téléphone (PREV-5b, pas codée côté serveur).

Tests : au plus **50** (au lieu de 40) pour couvrir le point 5.

## Annexe C : « Est-ce que je peux dépenser… ? » (source : `docs/prev-gestion.md` § 9 du backend, exemple § 9.1)

`POST /api/gestion/prev/depense` corps `{ amount, category, date, locale? }` → **202**.
- `amount` : cents entiers, strictement positif. `category` : `purchases | advertising | trip | other` (rien d'autre).
  `date` : de **aujourd'hui** (jour du magasin) à la **fin du plan suivi** ; hors de cette plage, refuser avant l'envoi.
- Coût : **1 unité d'IA**, à écrire sur le bouton (« Vérifier (1 unité d'IA) »).
- Exemple de réponse (§ 9.1) :

```json
{ "notice": "ESTIMATES", "spend": { "amount": 25000, "category": "other", "date": "2026-12-08" },
  "plan": { "version": 1, "from": "2026-12-03", "to": "2027-02-21" }, "period": { "id": 1, "name": "Hiver 2026-2027" },
  "budget": { "planned": 10000, "actual": 0, "remaining": 10000, "plan": 10000 }, "beyondPlan": 15000, "threshold": 0,
  "verdict": "affordable",
  "before": { "treasuryLowest": 99945500, "treasuryEnd": 99945500, "result": -4500, "sales": 0, "breakEven": null },
  "after":  { "treasuryLowest": 99930500, "treasuryEnd": 99930500, "result": -19500, "sales": 0, "breakEven": null },
  "caveats": ["ESTIMATES", "NO_MARGIN_HISTORY", "ADS_EFFECT_ASSUMED_ZERO", "SHORT_HISTORY"],
  "commentary": { "conversationId": 2, "messageId": 4, "state": "pending" }, "cost": 1,
  "credits": { "monthly": 100, "used": 2, "remaining": 98, "resetAt": "2027-01-01T00:00:00-05:00", "base": 100, "fromForfaits": 0 } }
```

- **Le verdict affiché est TOUJOURS `verdict` du 202**, jamais déduit du texte de l'IA : `within_plan` (dans le budget),
  `affordable` (au-delà du budget mais supportable), `not_affordable`, `unknown` ; une autre valeur = `unknown`.
- À montrer : la période, le prévu du poste, déjà dépensé, le reste, la part au-delà du plan (`beyondPlan`), puis **avant → après**
  (trésorerie la plus basse, trésorerie de fin, résultat, ventes, point mort ; `null` = « non calculable »), les `caveats` traduits
  (nouveau code : `BUDGET_NOT_FROM_PLAN`), et le commentaire de l'IA lu comme pour les propositions
  (`GET /api/gestion/console/conversations/{id}`, message `messageId`).
- `budget` peut être `null`.
- Refus : 404 `NO_PLAN` (une phrase, pas d'erreur) ; 409 `PLAN_OUTDATED` (le plan a changé : recharger « Mon plan ») ; 422 par champ ;
  402 `AI_CREDITS_EXHAUSTED`, 403 `AI_NOT_INCLUDED`, 429 (`TOO_MANY_REQUESTS` avec `Retry-After`, `AI_DAILY_LIMIT`).
- **Rôles** : fermé au directeur entré (bouton caché ; un 403 reste géré proprement).
- **Issue incertaine** (coupure réseau après l'envoi) : aucune relance automatique ; bouton « Relancer quand même », geste voulu du gérant.
