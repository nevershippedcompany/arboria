# Contributing

How to develop on this project. Contributions are welcome in French or in English: open an issue before a large change,
then a pull request against `main`. Its checks must pass. A contribution is published under the license of the project,
[AGPL-3.0](LICENSE).

Never put real family data in a test, a screenshot or an issue, and report a vulnerability
[privately](SECURITY.md).

Read the documents below before modifying code.

- [ARCHITECTURE.md](docs/ARCHITECTURE.md) — the architectural choices: Clean Architecture, the Use Case
  pattern, Event Sourcing with consistency boundaries (DCB), monads, the Result pattern, and monadic
  combinators.
- [PRINCIPLES.md](docs/PRINCIPLES.md) — the coding principles every change must respect: KISS, YAGNI,
  SOLID, design patterns, and Clean Code.
- [SECURITY.md](docs/SECURITY.md) — the security rules: user information is encrypted in the event
  store in production, and may stay in clear for local development.
- [STRUCTURE.md](docs/STRUCTURE.md) — where things live in the repository.

## Checking a change

You need the .NET SDK named in `global.json` and Node.js 24.

```sh
dotnet test
cd src/Presenters/Genealogie.Web/ClientApp && npm ci && npm test -- --watch=false && npm run build
```

## Committing

Commits follow [Conventional Commits](https://www.conventionalcommits.org/) and go on the current
branch. Agents must use the project's `commit` skill ([`.claude/skills/commit`](.claude/skills/commit/SKILL.md))
rather than an ad hoc `git commit`.
