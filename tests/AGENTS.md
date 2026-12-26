# Tests

The automated tests of the application. Each test project mirrors one project of `src/`, so the
test for a unit is found at the same relative path as the unit itself.

## Rules

- Tests describe behaviour, not implementation: they go through the public entry point of a unit
  (a use case, a domain concept, an adapter) and assert on its observable outcome.
- One behaviour per test, named after that behaviour in business terms.
- Each layer is tested at its own level:
  - **Business** — use cases and domain rules, with no real infrastructure. Ports are replaced by
    simple hand-written fakes (for example an in-memory event store).
  - **Infrastructure** — each adapter against the contract of the port it implements.
  - **Presenters** — input conversion, rendering logic, and the mapping of results to user
    feedback.
- Shared fakes and helpers live in a dedicated shared folder of the test project that uses them,
  never in `src/`.
- Tests are fast, independent, repeatable, and self-validating: no dependency on execution order,
  current time, network, or shared state. Time and randomness are provided through ports.
- Both outcomes of a result are tested: the success and each business failure.
- Test code follows the same principles as production code (see
  [`docs/PRINCIPLES.md`](../docs/PRINCIPLES.md)).
