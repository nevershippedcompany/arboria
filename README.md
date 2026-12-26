# Arboria

[![CI](https://github.com/nevershippedcompany/arboria/actions/workflows/ci.yml/badge.svg)](https://github.com/nevershippedcompany/arboria/actions/workflows/ci.yml)

Un arbre familial privé, tenu avec l’aide d’un assistant, où chaque fait garde ses sources et son degré de certitude.

*Arboria is a private, self-hostable family tree: every fact keeps its sources and how certain it is, and AI assistants
fill it in through MCP. The interface is in French. Issues and pull requests are welcome in English.*

![L’arbre d’une famille fictive, vu en graphe](docs/images/graph.png)

- **Un arbre par compte**, visible de son seul titulaire tant qu’il ne le partage pas par un lien ou une invitation.
- **Des certitudes, pas seulement des faits** : des versions concurrentes d’une naissance ou d’une filiation
  coexistent, avec les preuves qui les appuient ou les contredisent.
- **Une saisie par assistant** : Claude, ChatGPT ou tout client MCP écrit dans l’arbre, avec l’accord du titulaire.
- **Graphe, éventail, liste et carte** pour parcourir l’arbre. La carte ne contacte aucun fournisseur.
- **Des données chiffrées** : en production, les données personnelles et les documents sont chiffrés sur le disque.

![Les ancêtres d’une personne fictive, en éventail](docs/images/fan.png)

## Essayer sur sa machine

Il faut Docker et `openssl`.

```sh
git clone https://github.com/nevershippedcompany/arboria.git && cd arboria
for key in JWT_SIGNING_KEY EMAIL_FINGERPRINT_KEY PERSONAL_DATA_MASTER_KEY; do
  echo "$key=$(openssl rand -base64 32)"
done > .env
docker compose up --build
```

Ouvrir <http://localhost:5287> et s’inscrire. Aucun email ne part : le code s’affiche dans les logs
(`docker compose logs api | grep "One-time code"`). Cette configuration garde les données en clair et ne convient qu’à un essai.

## Héberger son instance

`compose.production.yaml` est la configuration de production, à placer derrière un reverse proxy HTTPS. Le
[guide d’exploitation](docs/OPERATIONS.md) décrit les variables, l’envoi des codes par email, la connexion d’un
assistant, les sauvegardes et la vérification après livraison. Partir d’une
[version publiée](https://github.com/nevershippedcompany/arboria/releases) plutôt que de `main`.

## Développer

Le serveur est en .NET 10, le client en Angular 22. Le code et l’outil en ligne de commande portent le nom technique `Genealogie`.

- [Contribuer](CONTRIBUTING.md)
- [Organisation du dépôt](docs/STRUCTURE.md), [architecture](docs/ARCHITECTURE.md) et [principes](docs/PRINCIPLES.md)
- [Règles de sécurité](docs/SECURITY.md) et [signalement d’une faille](SECURITY.md)
- [Publier une version](docs/RELEASING.md)

## Licence

[GNU AGPL v3](LICENSE) (`AGPL-3.0-only`). Qui propose une version modifiée d’Arboria en ligne doit en offrir le code
source à ses utilisateurs : la variable `SOURCE_URL` règle l’adresse du lien « Code source » de l’application.

Contours de la carte : IGN Admin Express 2018 (Licence ouverte) et Natural Earth (domaine public).
