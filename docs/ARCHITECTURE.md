# Architecture

The architectural choices the project is built on, and the reasons behind them. Where each piece
lives on disk is described in [STRUCTURE.md](STRUCTURE.md).

## Clean Architecture

The code is split into three layers, and dependencies always point inwards, towards the business:

- **Business** — the domain (business concepts and their invariants) and the application (use cases
  and the ports they need). It depends on nothing external.
- **Infrastructure** — implementations of the ports: storage, external services, clock, … It depends
  on Business.
- **Presenters** — entry points (UI, API, CLI, background jobs) and the composition root that wires
  each port to its implementation. It depends on Business and Infrastructure.

The business layer never knows how it is stored, displayed, or called. A technical detail can
therefore be replaced without touching a business rule, and business rules can be tested without
any infrastructure.

## Use Case pattern

Every operation the application offers is a **use case**: one unit per user intent, named after
what the user wants to do (for example *register an account*, *log a feeding*), not after a
technical action.

- **One use case, one operation.** A use case does one thing and has a single entry point.
- **An explicit input model.** Each use case receives its own command (for a write) or query (for a
  read), carrying already-parsed input values and no logic.
- **Orchestration, not business rules.** A use case loads what it needs through ports, lets the
  domain decide, and records the outcome. Invariants belong to the domain.
- **A result, never a business error.** A use case returns a result (see
  [Result pattern](#result-pattern)); an unmet business rule is a failure value.
- **Grouped by bounded context.** Use cases are organised by the part of the business they belong
  to, each in its own folder with its input model.
- **Writes and reads are separate.** A write use case appends events; a read use case replays them
  into a projection and changes nothing.

Presenters only ever talk to the business layer through use cases. The list of use cases is
therefore the list of everything the application can do.

## Event Sourcing

State is not stored; facts are. Every change is recorded as an immutable **event**, and every read
model (**projection**) is derived by replaying the events that concern it.

- **One fact per event, named in the past tense.** If two things can be true independently, or become
  true at different moments, they are two events.
- **Every event carries `OccurredAt`, the moment it was created**, always read from the clock. A date
  the user states about the fact (an operation made last week, …) is never a substitute: it is an
  additional, business-named field of the event.
- **An event created on behalf of a signed-in user implements `IUserInitiatedEvent`** and stores that
  user's account in `InitiatedBy`. The account travels in the command, filled by the presenter from the
  authenticated identity; events created while nobody is signed in (a registration, …) do not implement it.
- **Events are append-only.** They are never edited or deleted. Correcting the past means appending a
  new fact that compensates for the old one.
- **An event carries only what its own subject knows.** Data about another subject is referenced by
  id and resolved at read time, never copied.
- **Projections tolerate history.** An event written before a field existed reads back without it;
  the projection must cope with that, or the stored events must be migrated.
- **An event holds only the business fact.** What the log adds when appending it — a unique id, its
  position, its tags, when it was recorded — lives in the envelope around it (`SequencedEvent`), so
  the domain decides on facts without knowing how they are stored.

The event log is the single source of truth: it gives a complete history for free, and new read
models can be built at any time from existing facts.

### Consistency boundaries (DCB)

Invariants spanning several events are enforced with **Dynamic Consistency Boundaries** rather than
with aggregates.

Events carry **tags** (the subjects they are about). A query made of tags and event types defines a
**boundary**: the exact set of past events a decision depends on. Enforcing an invariant follows
three steps:

1. **Read** the events inside the boundary and remember the position of the last one.
2. **Decide** — check the business rule against those events.
3. **Append** the new events under a condition: *no event matching this boundary was appended after
   that position*. If one was, the append fails and the decision is taken again on fresh data.

A boundary must be as narrow as the invariant it protects. A boundary that matches unrelated events
turns them into false conflicts; one that misses a relevant event lets the invariant be broken.

## Monads

Computations that carry a context — they may fail, be absent, run asynchronously, … — are modelled
as **monads**. A monad wraps a value in that context and offers two operations:

- **wrap** — put a plain value into the context;
- **bind** — chain a step that itself returns a value in the same context.

`bind` handles the context on our behalf: it decides whether and how the next step runs (stop at a
failure, wait for an asynchronous result, …). The monad laws guarantee a chain behaves the same
however its steps are grouped, so a pipeline can be split or extracted freely.

Business code is therefore written as a sequence of steps on a monad, never by unwrapping a value and
testing it in between. The monads the project relies on:

| Monad | Context |
|---|---|
| Result | a computation that may fail for a business reason — see [Result pattern](#result-pattern) |
| Asynchronous task | a computation that completes later |

They compose: an asynchronous step that may fail is an asynchronous task holding a result, and it is
chained exactly like any other step.

## Result pattern

Expected business failures are values, not errors. A use case returns a **result** that is either a
success (optionally carrying a value) or a failure (carrying a reason). Result is a monad: `Ok` wraps
a value, and `Bind` chains a step that may fail, stopping at the first failure.

- A business rule that is not met returns a failure; it never raises an error.
- Only unexpected technical failures (I/O, unavailable service, corrupted data) surface as errors.
- The caller always handles both outcomes explicitly — a failure cannot be silently ignored.

The signature of a use case therefore tells the whole story: what it returns on success, and that it
can fail for business reasons.

## Monadic combinators

Results are composed with combinators instead of being checked by hand after each step. A failure
short-circuits the rest of the chain: the following steps are skipped and the failure is returned
as is.

| Combinator | Purpose |
|---|---|
| `Bind` | Chain a step that can itself fail, optionally using the previous value. |
| `Map` | Transform the value of a success with a step that cannot fail. |
| `Then` | Run a side effect on success and keep the pipeline going. |
| `ToResult` | Drop the value and keep only the success or failure. |

Each combinator also exists for asynchronous steps, and directly on an asynchronous task holding a
result, so a pipeline mixing synchronous and asynchronous steps reads as a single chain without
waiting on intermediate values.

A typical write use case reads as its business steps, in order:

```
validate(input)
  .bind(  → find the actor )
  .bind(  actor → check the actor may act )
  .then(  → append the resulting events )
```

No step needs to test whether the previous one failed: the chain stops at the first failure.

## Genealogy

Every fact of a life is a **life event** with an event of its own: birth,
baptism, death, cremation, burial, transfer of the remains, parentage, adoption,
sibling, union and its end, move, residence, occupation, name variant, and any other fact. They share
their fields, and `GenealogyVocabulary.LifeEventKinds` says which of them each
kind takes: adding a kind means adding its term, its event and its stored name.
A union also takes the surname each partner used through it: the surname of a person is the one at birth.
The date of the fact is a field, apart from `OccurredAt`. Recording the same ID
again corrects a record.

Births, baptisms, deaths, cremations and burials happen once, so several records
of one are candidates: the read model retains the one the owner prefers,
otherwise the most certain, and none when they are equally certain. Ruling a
life event out keeps it visible with its reason; withdrawing it is for mistakes.
Dates that cannot follow each other give a warning, never a refusal.

The parentage decision reads the graph of parentages that are not ruled out,
including tentative and contradicted ones. Candidate parents can coexist as long
as no edge duplicates a pair or creates a cycle, and reopening a parentage checks
it again. Two concurrent edges on otherwise unrelated people can form a cycle
together, so every life event write shares one append boundary, with the
certainty vocabulary. A losing append replays the graph and decides again. Places
are never removed. This follows the optimistic append condition
described by [Dynamic Consistency Boundaries](https://dcb.events/).

An account holder can start their empty tree with their own record. The person,
their birth, its place, the `DECLARE` certainty level and the fact that they are
the holder are appended at once (`StartTree`), under the boundary of the whole
tree: it starts only once. When they do not give their surname at birth, the
record keeps the name in use whole, never as a surname.

A person leaves the tree in two ways. Withdrawing one is refused while a life
event, a participant or a documentary reference names them. Merging two records
appends one `PeopleMerged`, and replaying it moves every reference to the kept
record. Facts that disagree stay as candidates; a parentage both records had is
withdrawn once, after its evidence and participants move to the most certain
one. A merge is refused when a life event is about both people, when it would
create a cycle, and when their record kinds differ. Every write that names a
person has these two events in its boundary. The state remembers which record
absorbed which, so that applying an old batch again does not bring a duplicate
back.

A life event about several people is encrypted under a key of its own, since it
belongs to none of them alone.

A place is recorded once and life events refer to it, next to the wording of
the source. Whoever records it supplies its coordinates. The only geographic
service the application calls is the directory of communes of the French
administration (`ICommuneDirectory`), when an account holder types where they
were born: the API relays the text, and nothing about who types it. Evidence is about a life event, and its key
includes its aspect and citation. The map draws outlines served with the
application (`ClientApp/public/map`): no provider learns which places are viewed.

The JSON Lines journal is the source of truth for genealogy. The web
client reads its projection. The MCP tools submit typed business commands.
Source binaries have a separate private store. Adding one writes the
encrypted binary before appending the reference to it.

A typed batch is decided item by item against the journal and the items
accepted before it, inside the same boundary as every genealogy write,
and its accepted items are appended at once. Each record's ID derives
from the batch key and the item key, so applying the batch again finds
its records already there and appends nothing. A dry run takes the same
decision and appends nothing.
