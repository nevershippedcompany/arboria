namespace Genealogie.Api.Mcp;

// What the MCP tools answer an assistant with. A contract of its own, so that what an assistant reads never changes
// by accident when a use case does.

/// <summary>
/// The account of the person who authorized the assistant, and the person of the tree they say they are, or <c>null</c>.
/// </summary>
public sealed record McpAccount(Guid Id, string Email, string Name, McpPerson? Person);

/// <summary>A person of the tree.</summary>
public sealed record McpPerson(Guid Id, string Name);
