# Infrastructure Layer

Implementations of the ports declared by the application layer: how events are stored and
encrypted, how emails and push notifications are sent, where one-time codes are kept.

## Rules

- Depends on the business layer, never on presenters. Every public class here implements a port from business layer or supports one (options, helpers).
- No business rule lives here. An adapter translates between a port and an external system; it does not decide what is allowed.
- Adapters come in pairs by environment where useful: a local one for development (plaintext
  payloads, logged emails) and a real one for production. The choice is made in the presenter's
  composition root, not here.
- The event store is append-only. An adapter never edits or deletes a stored event; erasure is done
  by destroying the subject's data key.
- Secrets (master key, API keys, tokens) come from configuration and never appear in logs,
  exceptions, or test fixtures.
