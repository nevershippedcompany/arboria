# Publier une version

Fusionner dans `main` ne déploie rien. **Publier une version GitHub la met en production** : le workflow
[`release.yml`](../.github/workflows/release.yml) relance la CI et avance la branche `production`. GitHub en prévient
Coolify par un webhook signé, et Coolify déploie. Le workflow attend que le bon commit soit en ligne, puis lance
`scripts/verify-production.sh`.

## À chaque version

1. Vérifier que la CI de `main` est verte.
2. Si la version change le format des événements, des clés ou des documents, faire une
   [sauvegarde](OPERATIONS.md#sauvegarde-et-restauration) et l’indiquer dans les notes.
3. Dans GitHub, créer une version depuis la tête de `main`, avec une étiquette `vX.Y.Z`, puis la publier. Une
   préversion n’est pas déployée.
4. Suivre le workflow **Release**. L’application est coupée quelques secondes.

## Si le déploiement échoue

Rien ne revient en arrière automatiquement : le journal ne se réécrit pas, et une version antérieure peut ne pas savoir
le relire (voir [Retour arrière et clés](OPERATIONS.md#retour-arrière-et-clés)). Corriger dans `main` et publier une
nouvelle version. La branche `production` n’avance jamais vers un commit plus ancien ; pour y revenir malgré tout,
épingler le commit dans Coolify.

## Mise en place, une seule fois

**Coolify** : l’application suit la branche `production`, sans commit épinglé (`HEAD`), avec le déploiement automatique
activé et les déploiements de PR désactivés. Son secret de webhook GitHub est une valeur aléatoire
(`openssl rand -hex 32`). La variable `BUILD_SHA` vaut `$SOURCE_COMMIT`, sans l’option *literal*. Ne pas citer
`SOURCE_COMMIT` dans `compose.production.yaml` : Coolify créerait une variable de ce nom, qui masquerait la vraie.

**Reverse proxy** : l’interface et l’API de Coolify restent sur le réseau privé. Seul le chemin exact
`/webhooks/source/github/events/manual` est public, en HTTPS.

**GitHub** :
- un webhook vers ce chemin, au format `application/json`, avec le même secret et le seul événement `push` ;
- un environnement `production`, limité aux étiquettes `v*`, avec la variable `PUBLIC_URL` (adresse publique, sans barre
  finale). Il ne contient aucun secret ;
- des règles qui protègent `main` (PR et CI obligatoires), les étiquettes `v*` (création réservée aux mainteneurs, ni
  déplacement ni suppression) et `production` (ni suppression ni poussée forcée).

Qui peut pousser sur `production` peut déployer : ne donner le droit d’écriture sur le dépôt qu’aux mainteneurs.
