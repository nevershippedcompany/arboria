# Project Structure

## Global structure

The code follows Clean Architecture: one folder per layer, and dependencies always point inwards,
towards the business layer. Tests live apart from the code, in a tree that mirrors `src/`.

```
src/
├── Business/          business concepts and use cases — depends on nothing external
│   ├── Domain         business concepts and the rules that always hold for them
│   └── Application    use cases and the ports (interfaces) they need
├── Infrastructure/    implementations of the ports — depends on Business
└── Presenters/        entry points and composition root — depends on Business and Infrastructure

tests/                 one test project per project of src/, at the same relative path
```

## Project structure

The solution is `Genealogie.slnx`; shared build settings live in `Directory.Build.props` and `.editorconfig`,
and the SDK is pinned in `global.json`.

```
src/
├── Business/
│   ├── Genealogie.Domain            one folder per bounded context, plus the Result monad
│   └── Genealogie.Application       one folder per use case, grouped by bounded context; event sourcing ports
├── Infrastructure/
│   └── Genealogie.Infrastructure    event store (JSON Lines file), personal data encryption, clock, identifiers
└── Presenters/
    ├── Genealogie.Api               HTTP API, MCP server for assistants with its OAuth authorization server, composition root
    ├── Genealogie.Cli               `genealogie` command-line tool, a client of Genealogie.Api
    └── Genealogie.Web               host of the Angular client (ClientApp/), which also relays the API to Genealogie.Api
```

## Bounded contexts

- **Accounts** — registration and login without password, with a one-time code sent by email. A context is a
  folder in `Genealogie.Domain` and one in `Genealogie.Application`, wired in `Genealogie.Api/Composition/CompositionRoot.cs`.
- **Genealogy** — the trees, one per account: people, life events, places, sources and their documents.
- **Sharing** — links that open the whole tree of an account for reading to people without one, until its owner withdraws
  them.
- **Invitations** — the relatives an account holder invited, by email address, to read the part of the tree about their
  family with their own account.
- **Identification** — which person of their tree an account holder says they are, and the record they start an empty tree with.

## What is already wired

- **Accounts and sessions** — registration and login by one-time code; a short access token renewed by a session key
  (`Genealogie.Api/Authentication`), and a session closed on logout. Rate-limited so the API cannot flood a mailbox.
- **Event store** — a JSON Lines log read into memory, with consistency boundaries (DCB) rather than aggregates, and
  the payload of an event about a person encrypted with a key of their own in production.
- **MCP server** — `/mcp`, open to assistants such as Claude and ChatGPT, with the OAuth authorization server they
  need (`Genealogie.Api/OAuth`) and the client's `/authorize` page. One tool, `whoami`, shows the shape the others
  take (`Genealogie.Api/Mcp`).
- **Angular client** — registration, login, the session kept in `localStorage` and renewed, the authorization page of
  an assistant, and a signed-in frame with one home page to replace.
- **CLI** — `genealogie login`, `logout` and `whoami`, over the same sessions, renewed as commands run side by side.

## Running and deploying

- `compose.yaml` runs the application locally on http://localhost:5287.
- `compose.preview.yaml` runs a branch as a preview on the tailnet (the `preview` skill).
- `compose.production.yaml` is the deployment: only the web service is published.
- `dotnet run --project src/Presenters/Genealogie.Cli -- --help` runs the CLI, against production unless
  `GENEALOGIE_API_URL` says otherwise.
- `.github/workflows/ci.yml` checks every pull request; `release.yml` deploys a published release, see
  [RELEASING.md](RELEASING.md).
