# Contrat NOTIF-VIGNETTES (backend Izzipro, NV-0, reçu le 11/12/2026)

GET /api/gestion/accueil/vignettes?locale=fr|en&limit=N
- limit 1..20, absent = 3 ; sinon 422 {error:"VALIDATION_FAILED", fields:{limit:"INVALID_VALUE"}}.
- Liste longue = prolongement de la courte, même ordre (priorité décroissante).
POST /api/gestion/accueil/vignettes/{id}/ecarter : inchangée (204 ou 404 TILE_NOT_FOUND).

Forme inchangée {id, kind, priority, title, text, action{screen, params}, sources, dismissible, figures, currency}
+ severity : "indispensable" | "urgent" | "followup" | "first_steps".
Écran inconnu de l'appli : vignette affichée sans lien.

Vignettes à venir (id : écran) :
- NV-1 : email-down (indispensable, gérant) courriels.envoi ; email-fallback (followup, gérant) courriels.envoi ;
  access-urgent (indispensable, gérant) forfait ; trial-ending (followup, gérant) forfait ; pos-health (urgent) caisse.sante
- NV-2 : orders-to-ship commandes.a_expedier (code de « Ma journée ») ; bookings-pending reservations ; abo-messages abonnements.messages ;
  invoice-duplicate documents.review ; aid-due aides ; loss-box-confirm (indispensable) pertes.boitiers
- NV-3 : group-invitation / group-same-company (indispensable, gérant) groupe.invitations ; group-transfers (indispensable) groupe.transferts
- NV-4 (followup, gérant sauf mention) : team-week-to-validate equipe.feuilles ; team-clock-to-fix equipe.pointages ;
  team-next-week-unpublished equipe.planning ; team-mail-failed (urgent) equipe ; sale-overdue ventes-projets ; tax-filing-due (tous) taux
Écrans nouveaux : courriels.envoi, forfait, caisse.sante, reservations, abonnements.messages, groupe.invitations, groupe.transferts.
Params de chaque vignette : avec son lot.

Mise à jour 11/12 (Izzipro) :
- orders-to-ship → commandes.a_expedier (déjà servi par « Ma journée », docs/journee-gestion.md).
- params : reservations {status:"pending"} ; documents.review {documentId} si une seule, sinon {} ; aides {aidId} si une seule, sinon {} ; autres NV-1/NV-2 : {}.
- figures (nombres, dates, codes, ids seulement) : pos-health {code, level, since} ; access-urgent / trial-ending {feature (ex. module.pos), status, until} ; loss-box-confirm {shipmentId, pluggedAt, confirmBefore}.
- Détail : docs/vignettes-gestion.md § 7-8 du backend (branches notif-vignettes-*).

NV-4 (backend § 10), dates AAAA-MM-JJ jour du magasin, aucun prénom/nom/id de fiche :
- team-week-to-validate → equipe.feuilles {week} ; figures [{week, members}]
- team-clock-to-fix → equipe.pointages {date} ; figures [{date, count}]
- team-next-week-unpublished → equipe.planning {week} ; figures [{week, published, shifts}]
- team-mail-failed (urgent) → equipe {week} ; figures [{week, failed}]
- sale-overdue → ventes-projets {projectId} si un seul, sinon {} ; figures [{invoiceId, projectId, dueOn, dueCents}]
- tax-filing-due (tous) → taux {du, au} ; figures [{from, to, dueOn, toRemit, toDate}]
Vignettes Équipe : seulement si mode démo ou interrupteur Équipe allumé.
