# Presenters Layer

The entry points of the application: user interfaces, APIs, command-line tools, and background
jobs. It also holds the composition root, which wires each port to its infrastructure
implementation.

## Rules

- A presenter receives an input, calls a use case, and renders its result. It holds no business
  rule.
- External input is validated for shape and converted into the use case's input model at this
  boundary; business validation stays in the business layer.
- Business failures returned by a use case are turned into user-facing feedback, not handled as
  errors.
- Dependency wiring and per-environment configuration live in the composition root, and only there.
- Presentation concerns (layout, formatting, localisation, styling) stay here and never leak into
  the business layer.

## In this project

- How a person proves who they are is up to each presenter: the API uses short access tokens renewed by a session
  (`Genealogie.Api/Authentication`). Use cases only ever receive the `AccountId` of the person acting.
- The MCP tools of the API (`Genealogie.Api/Mcp`) are one more presenter of the use cases, for assistants such as Claude and
  ChatGPT: a business failure becomes an `McpException` whose message the assistant reads. It gets its tokens,
  valid for `/mcp` only, through OAuth (`Genealogie.Api/OAuth`),
  whose authorization page is the client's `/authorize`. The web host relays `/mcp` and `/.well-known/*` with
  `/api`, and `OAuth:PublicUrl` must be the address people reach Genealogie at.
- The API returns a business failure as problem details whose `code` extension is the `Error.Code`; clients turn
  the code into a message. A code added to the API needs its message in the web client
  (`ClientApp/src/app/core/error-messages.ts`).
- The three presenters of a use case are the API endpoint, the CLI command and the MCP tool. A use case worth
  reaching from an assistant or a terminal gets all three, and they change together.
