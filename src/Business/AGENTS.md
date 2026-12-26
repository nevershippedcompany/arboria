# Business Layer

The core of the application: the business concepts and the operations users can perform. It is made
of two parts:

- **Domain** — the business concepts and the rules that always hold for them. It depends on nothing.
- **Application** — the use cases that orchestrate the domain to fulfil a user intent, and the ports
  (interfaces) describing what they need from the outside world. It depends only on the domain.

## Rules

- No dependency on the infrastructure or presenters layers, nor on any framework, library, or I/O
  concern (storage, network, UI, clock, randomness). Anything external is reached through a port
  declared here and implemented in the infrastructure layer.
- Business rules live here and only here. If a rule is duplicated in another layer, it belongs here.
- One use case per operation, with its own input model and a single entry point.
- Expected business failures are returned as explicit results, not raised as errors. Only
  unexpected technical failures surface as errors.
- The code speaks the language of the business: names come from the domain, not from technical
  concepts.
