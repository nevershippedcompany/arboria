# Coding Principles

The principles every change must respect. They apply to all layers and all languages; the
architectural choices they build on are described in [ARCHITECTURE.md](ARCHITECTURE.md).

When two principles pull in different directions, prefer the simplest code that keeps the business
readable and the change easy to make next time.

## KISS — Keep It Simple

- Write the simplest code that solves today's problem. Clever code is a cost, not a feature.
- Prefer plain, explicit control flow over indirection, reflection, or configuration-driven magic.
- If a solution needs a long explanation, look for a simpler one first.

## YAGNI — You Aren't Gonna Need It

- Build what is needed now, not what might be needed later.
- No speculative parameters, extension points, generic abstractions, or unused options.
- An abstraction is introduced when a second real use appears, not in anticipation of it.
- Delete dead code instead of keeping it "just in case" — version control remembers it.

## SOLID

- **Single Responsibility** — a unit has one reason to change. If it serves two actors or two
  concerns, split it.
- **Open/Closed** — extend behaviour by adding code, not by modifying stable code. Apply it where
  variation actually exists, not everywhere.
- **Liskov Substitution** — an implementation must honour the full contract of its abstraction: no
  stronger preconditions, no weaker guarantees, no surprising exceptions.
- **Interface Segregation** — keep interfaces small and shaped by their clients. A client must not
  depend on methods it does not use.
- **Dependency Inversion** — high-level policy depends on abstractions it owns; details implement
  them. This is what lets the business layer declare ports and the infrastructure implement them.

## Design Patterns

- Use a known design pattern when it names and solves the problem at hand: it gives the reader a
  shared vocabulary and a predictable shape.
- Name the pattern in the code (`…Factory`, `…Strategy`, `…Adapter`, …) so it is recognisable.
- Never force a pattern where a plain function or class is enough — KISS and YAGNI come first.
- The patterns the architecture already relies on — use cases, ports and adapters, event sourcing,
  result monad — are the default answers; follow them before introducing a new one.

## Clean Code

The principles of Robert C. Martin (*Uncle Bob*) apply as a general rule.

### Names

- Names reveal intent: a reader understands what something is for without reading its body.
- Use the vocabulary of the business in the business layer, and one word per concept across the
  codebase.
- No abbreviations, encodings, or type prefixes. Pronounceable, searchable names.
- Classes and types are nouns; functions and methods are verbs.

### Functions

- Small, and doing one thing at one level of abstraction.
- Few arguments. Many related arguments call for an input model; a boolean flag argument means the
  function does two things and should be split.
- No hidden side effects: a function does what its name says, and nothing else.
- Separate commands (change state) from queries (return information).
- Read top-down: a function is followed by the lower-level functions it calls.

### Comments

- The code explains *what* and *how*; a comment is reserved for *why* — an intent, a constraint, a
  non-obvious consequence.
- No commented-out code, no redundant or noise comments. A comment that needs updating is a sign
  the code should be clearer instead.

### Errors

- Expected business failures are values (see [Result pattern](ARCHITECTURE.md#result-pattern)).
- Unexpected failures are errors with enough context to act on; never swallow them silently.
- Do not return or accept null where an explicit absent value or a failure can express the case.

### Structure

- Keep related code close together and unrelated code apart.
- Depend on abstractions at boundaries; do not let a detail leak across a layer.
- Follow the Law of Demeter: talk to direct collaborators, not to their internals.
- No duplication of knowledge (DRY): a rule lives in one place. Similar-looking code that expresses
  different rules is not duplication.

### Tests

- Tests are first-class code: same care for naming, readability, and simplicity.
- One behaviour per test, named after that behaviour.
- Tests are fast, independent, repeatable, and self-validating.

### Boy Scout Rule

- Leave the code a little cleaner than you found it — within the scope of the change at hand.
