# Exploitation

Ce guide s’adresse à qui héberge Arboria avec `compose.production.yaml`. Un reverse proxy (Traefik, Caddy, Coolify…)
termine TLS et publie le port interne 8080 de `web`. L’API et ses volumes
restent sur le réseau du projet. Utiliser une seule instance d’API pour le
journal JSON Lines et les tickets conservés en mémoire. Attribuer une image
API propre à chaque environnement si recette et production partagent un hôte.

## Configuration

| Variable de Compose | Valeur |
| --- | --- |
| `PUBLIC_URL` | Origine HTTPS publique, sans barre finale. Elle sert aussi d’émetteur OAuth. |
| `FORMER_HOSTS` | Anciens noms d’hôte, séparés par des virgules, redirigés vers `PUBLIC_URL`. Facultatif. |
| `ONE_TIME_CODES_SENDER` | `Loops` pour que chacun puisse s’inscrire. `File`, par défaut, réserve l’inscription à qui a accès au serveur. |
| `LOOPS_API_KEY` | Clé Loops, requise avec cet expéditeur. |
| `LOOPS_TRANSACTIONAL_ID` | Identifiant du message transactionnel de code, requis avec Loops. |
| `LOOPS_INVITATION_TRANSACTIONAL_ID` | Identifiant du message transactionnel d’invitation. Facultatif : sans lui, ou sans l’expéditeur `Loops`, chacun écrit lui-même à ses proches. |
| `JWT_SIGNING_KEY` | Clé de signature des jetons, Base64. |
| `EMAIL_FINGERPRINT_KEY` | Clé Base64 des index d’adresses. À conserver avec l’historique. |
| `PERSONAL_DATA_MASTER_KEY` | Clé Base64 qui enveloppe les clés de sujet. À conserver séparément des volumes. |
| `BUILD_SHA` | SHA complet du commit livré, communiqué par `X-Genealogy-Version`. |
| `SOURCE_URL` | Dépôt public du code en service, ouvert par le lien « Code source ». À définir si le code est modifié : l’AGPL demande de proposer cette version à ses utilisateurs. |
| `GENEALOGIE_API_IMAGE` | Référence de l’image construite par Compose et partagée avec le service `snapshot`. |

Générer trois valeurs distinctes avec `openssl rand -base64 32`. Les
renseigner comme secrets dans l’outil de déploiement ou dans un fichier
protégé hors dépôt passé avec `--env-file`. Les variables
Compose alimentent les options .NET, dont `OneTimeCodes__Sender`.

## Inscription

L’inscription est libre : une adresse email et un code suffisent, et chaque compte reçoit un arbre vide.
Avec l’expéditeur `Loops`, le code arrive par email. Avec `File`, il se lit sur le serveur :

1. Ouvrir `/login`, choisir **Inscrivez-vous**, puis saisir son nom et
   son adresse.
2. Copier la référence affichée sous le formulaire. Depuis un accès
   administratif privé à l’hôte, lire le code temporaire du conteneur API.

   ```bash
   docker compose -f compose.production.yaml exec -T api \
     bash /app/read-one-time-code.sh <référence-affichée>
   ```

3. Saisir le code dans la page de confirmation. Il expire au bout de dix
   minutes et ne fonctionne qu’une fois. La lecture consomme le fichier
   temporaire. Si nécessaire, demander un nouveau code.
4. Une fois le compte activé, utiliser **Connexion** ou
   `genealogie login <adresse>`, qui affiche aussi une référence. Définir
   `GENEALOGIE_API_URL="$PUBLIC_URL"` sur le poste qui exécute la CLI. Les
   sessions CLI restent dans le profil local. La variable
   `GENEALOGIE_SESSION_FILE` permet d’isoler les sessions de recette.

L’expéditeur `File` place le code dans un tmpfs réservé à l’utilisateur
du conteneur. La commande de lecture renvoie le code à la session
administrative qui l’a lancée. Utiliser un terminal privé sans
enregistrement de sortie. Les logs restent exempts de codes.
Les fichiers non lus expirent, et le conteneur les perd au redémarrage.
Pour envoyer les codes par email, renseigner la clé et l’identifiant Loops,
puis définir `ONE_TIME_CODES_SENDER=Loops`.


## Partager l’arbre

La page **Partage** crée des liens qui ouvrent son propre arbre en lecture seule, sans compte ni
email. Un lien montre tout, y compris les personnes vivantes, les notes et les documents privés, à quiconque le
détient. Créer un lien par destinataire permet de n’en retirer qu’un. L’adresse n’est affichée qu’à la création :
si elle est perdue, retirer le lien et en créer un autre.

## Inviter un proche

Depuis la fiche d’une personne vivante, **Inviter** lui donne accès à sa famille dans l’arbre, par son adresse email.
Avec l’expéditeur `Loops` et `LOOPS_INVITATION_TRANSACTIONAL_ID`, l’invitation part par email, dans la limite de 10 envois
par compte sur 24 heures. La page **Partage** permet de la renvoyer, ou d’ouvrir un message prêt à envoyer soi-même.
La personne crée son compte avec cette adresse, ou se connecte, puis accepte dans **Mes proches**. S’inscrire demande
l’expéditeur `Loops` : avec `File`, il faut lui transmettre son code. L’accès se retire dans **Partage**.

## Connexion MCP

- **Claude sur le web**. Ajouter un connecteur personnalisé avec
  `$PUBLIC_URL/mcp`, ouvrir la connexion proposée et confirmer dans
  `/authorize`.
- **ChatGPT**. Dans un espace dont le forfait et les droits permettent les
  serveurs MCP personnalisés, ajouter `$PUBLIC_URL/mcp` comme serveur OAuth et
  effectuer l’autorisation. Commencer par tester `whoami`. Consulter la
  [documentation ChatGPT](https://help.openai.com/en/articles/12584461-connecting-custom-mcp-servers-in-chatgpt).
- **Claude Code**. Exécuter
  `claude mcp add --transport http genealogie "$PUBLIC_URL/mcp"`, puis
  ouvrir `/mcp`, sélectionner le serveur et se connecter.
- **CLI**. Utiliser par exemple
  `genealogie mcp call search_genealogy --arguments '{"query":"Exemple"}'`.
  Suivre le lien OAuth affiché et restituer l’URL complète de redirection
  à la CLI quand elle la demande. Le jeton MCP reste limité à `/mcp`.

Les deux premières intégrations s’autorisent depuis leurs interfaces.
Les outils
modifient l’arbre au nom du compte qui a donné son accord.

## Vocabulaire et niveaux de certitude

L’outil MCP `get_genealogy_vocabulary`
liste tous les codes acceptés par les écritures :

- les listes fermées : types de fiche, confidentialité, types de fait
  avec ce que chacun attend, rôles de participant, types de lieu, rôles de preuve, accès aux sources, références documentaires, statuts de note ;
- les précisions de date, avec leur format et un exemple ;
- les types de source recommandés ;
- les niveaux de certitude enregistrés.

Les assistants doivent l’appeler avant toute écriture.

Chacun définit les niveaux de certitude de son arbre. Un arbre neuf n’en
contient aucun, et tout fait est refusé tant qu’ils ne sont
pas créés avec `record_certainty` (code, libellé, définition, ordre). Les
codes `HYPOTHESE`, `PISTE`, `DIVERGENCE`, `COLLABORATIF` et `TEMOIGNAGE`
ne sont que des exemples. Rappeler `record_certainty` avec un code existant
en change le libellé ou la définition.

Un type de source hors de la liste recommandée est conservé
tel quel, avec un avertissement (`warnings`, ou `warning` dans un rapport de
lot). Les refus indiquent les valeurs acceptées.

## Saisie en lot

L’outil MCP `apply_genealogy_batch` reçoit un lot JSON typé :
une clé de lot, des personnes (`people`), des lieux (`places`), des sources
(`sources`), des faits (`lifeEvents`), des participants (`participants`) et
des preuves (`evidence`), chacun avec sa propre clé et, pour les faits, un
niveau de certitude du vocabulaire. Les éléments se désignent entre eux par
leur clé dans le lot, ou par l’identifiant de ce qui est déjà enregistré.

1. Appeler l’outil sans `dryRun` (valeur par défaut `true`) : le rapport
   indique pour chaque élément `created`, `unchanged` ou `rejected` avec
   la raison, et rien n’est écrit.
2. Relire le rapport, corriger le lot si besoin, puis rappeler l’outil
   avec `"dryRun": false`. Les éléments acceptés sont ajoutés au journal
   en une seule écriture ; les éléments rejetés ne changent rien.
3. Rejouer le même lot ne crée rien de plus : les mêmes clés désignent les
   mêmes enregistrements. Une clé réutilisée avec un contenu différent est
   rejetée (`genealogy.batch_conflict`) ; la correction passe par les
   outils `correct_*`.

Un lot compte au plus 500 éléments. L’application ne lit aucun fichier de
base de données ni chemin local : toute transformation depuis un document
source se fait en dehors d’elle, sans transmettre de données brutes à un
service tiers.

## Doublons et fiches créées par erreur

L’outil MCP `merge_people` fusionne deux fiches de la même personne : `keptId`
reste, `absorbedId` quitte l’arbre. Comme pour un lot, il ne fait d’abord que
rendre un rapport ; rappeler l’outil avec `"dryRun": false` pour fusionner. Une
fusion ne s’annule pas. Le nom et la note de la fiche absorbée figurent dans le
rapport, mais ne sont pas reportés.

`withdraw_person` retire une fiche que plus rien ne cite ; le refus liste ce
qui la cite encore. Une référence documentaire ne se retire pas : seule une
fusion peut la déplacer.

La fiche du titulaire du compte et celle d’un proche invité ne peuvent être ni
retirées ni absorbées.

## Pièces jointes

Créer ou trouver la source via MCP. Appeler `start_document_upload` avec
son identifiant, le titre et la référence de la pièce. Ouvrir le lien
`uploadPage` renvoyé, sur ordinateur ou téléphone, avec le même compte : la
page `/upload/<ticket>` permet de prendre une photo ou de choisir un fichier.
Une image trop lourde ou d’un autre format y est convertie en JPEG avant
l’envoi. En ligne de commande, utiliser
`genealogie document upload <fichier> --ticket <ticket>`. Un ticket sert une
fois et expire après 15 minutes.
Une pièce valide est rattachée à la source lors du dépôt. Le format est
vérifié sur le contenu. Les formats acceptés sont PDF, JPEG et PNG, avec
une limite de 8 Mio par pièce et de 500 Mio par arbre. Retirer une pièce libère
sa place.

Avec un jeton de **session API** obtenu sur le poste autorisé
(`read -rs API_ACCESS_TOKEN` sous Bash), l’équivalent curl est

```bash
curl --fail-with-body --request PUT \
  --header "Authorization: Bearer ${API_ACCESS_TOKEN}" \
  --header 'Content-Type: application/octet-stream' \
  --header 'X-Document-Filename: acte.pdf' \
  --data-binary '@acte.pdf' \
  "${PUBLIC_URL}/api/genealogy/documents/${TICKET}/upload"
unset API_ACCESS_TOKEN
```

Une pièce rattachée par erreur se retire avec `withdraw_document` et un
motif. Son fichier chiffré est effacé définitivement ; il subsiste dans les
sauvegardes antérieures. Le journal garde la trace du retrait.

Les liens externes sont affichés comme références. Leur ouverture est une
action du lecteur.


## Sauvegarde et restauration

Pendant une fenêtre approuvée, arrêter **l’API du projet concerné** jusqu’à
la fin de la capture. Le service Compose `snapshot` s’exécute sans réseau,
sous le même UID que l’API. Il écrit un dossier par capture dans `backups`,
avec une archive de données et de documents, une archive séparée des clés
de sujet et un manifeste SHA-256.

```bash
docker compose -f compose.production.yaml stop api
docker compose -f compose.production.yaml run --rm snapshot create
docker compose -f compose.production.yaml run --rm snapshot verify <id>
docker compose -f compose.production.yaml up -d --wait api web
```

Pour restaurer, créer un projet isolé avec les volumes `events`, `keys`
et `documents` vides, montés avec leurs mêmes noms de service. Sous
`volumes.backups`, utiliser un override Compose `external: true` et
`name: <volume-des-sauvegardes>` pour monter les captures disponibles.
Utiliser les mêmes clés maîtresse et d’empreinte qu’au moment de la capture.
Exécuter `docker compose -f compose.production.yaml -f <override> run --rm
snapshot restore <id>`, puis démarrer et vérifier l’arbre et une pièce.
La restauration refuse les volumes déjà remplis.

Le volume de sauvegarde reste sur le même serveur. Une perte de l’hôte
peut emporter les deux copies. Une sauvegarde hors site exige un stockage
externe privé. Conserver la clé maîtresse hors du jeu de volumes et ses
copies dans un coffre distinct. Les sessions sont incluses avec le
journal. Les tickets en mémoire ne sont pas sauvegardés.

## Retour arrière et clés

Capturer un point de restauration avant tout changement d’image ou de
format. Le code de cette version relit les objets JSONL des premières versions. Un
SHA antérieur au contexte généalogique ignore le format des nouveaux types
ou des lots. Revenir à un tel SHA exige de remonter les volumes d’une
sauvegarde compatible, ce qui retire du service les écritures postérieures à
la capture. Conserver le jeu de volumes plus récent pour une reprise vers
l’avant.

La rotation de `JWT_SIGNING_KEY` invalide les jetons d’accès existants.
Les sessions valides peuvent en renouveler. Les clés d’empreinte et
maîtresse ne se remplacent pas en changeant simplement les variables.
Leur rotation demande une migration dédiée, testée sur une copie isolée.
La perte de la clé maîtresse ou des clés de sujet exige de retrouver les
clés d’origine. Un journal dont une clé de sujet manque refuse le replay
au lieu de présenter un arbre incomplet.

## Passage à un arbre par compte

Les événements plus anciens ne disent pas à quel arbre ils appartiennent. Au
démarrage, ils sont rattachés au compte qui les a saisis, sans réécrire le
journal. Si plusieurs comptes ont saisi l’ancien arbre commun, il est donc
réparti entre eux : le vérifier sur une copie avant la livraison.

Ne pas revenir à une version antérieure une fois que plusieurs comptes ont
un arbre : elle les afficherait tous mélangés à ses opérateurs. Restaurer alors
la sauvegarde prise avant la livraison.

## Changement d’adresse

1. Faire pointer le DNS du nouveau nom vers le serveur, puis attribuer les deux noms au service `web` dans le reverse proxy.
2. Définir `PUBLIC_URL` avec la nouvelle origine et `FORMER_HOSTS` avec l’ancien nom d’hôte, puis redéployer.
3. Lancer la vérification ci-dessous sur la nouvelle adresse et ouvrir un ancien lien de partage.

Les liens de partage et d’invitation déjà envoyés suivent la redirection. Chacun doit en revanche se reconnecter, et
les connecteurs MCP sont à recréer avec la nouvelle adresse : leur autorisation est liée à l’ancienne. Sur les postes
qui utilisent la CLI, mettre à jour `GENEALOGIE_API_URL`.

## Vérification après livraison

Lancer `scripts/verify-production.sh "$PUBLIC_URL"` depuis un poste avec
`curl`, `jq` et `grep`. Comparer le SHA affiché à celui de la livraison.
La sonde vérifie le refus d’accès anonyme et le refus des codes inconnus, sans
faire partir d’email. Le cloisonnement des arbres est prouvé par les tests.
