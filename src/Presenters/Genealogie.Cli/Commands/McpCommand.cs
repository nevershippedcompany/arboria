using System.CommandLine;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Authentication;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Genealogie.Cli.Commands;

internal static class McpCommand
{
    public static Command Create(Uri address)
    {
        var tool = new Argument<string>("tool");
        var arguments = new Option<string>("--arguments") { Description = "Tool arguments as a JSON object." };
        var call = new Command("call", "Authorize the local MCP client and call a genealogy tool.") { tool, arguments };
        call.SetCliAction(async (args, output, token) =>
        {
            var values = Parse(args.GetValue(arguments));
            try
            {
                var transport = new HttpClientTransport(new HttpClientTransportOptions
                {
                    Endpoint = new Uri(address, "mcp"),
                    TransportMode = HttpTransportMode.StreamableHttp,
                    OAuth = new ClientOAuthOptions
                    {
                        RedirectUri = new Uri("http://127.0.0.1:53682/genealogy"),
                        DynamicClientRegistration = new DynamicClientRegistrationOptions { ClientName = "Arboria CLI" },
                    },
                });
                await using var client = await McpClient.CreateAsync(transport, cancellationToken: token);
                var result = await client.CallToolAsync(args.GetRequiredValue(tool), values, cancellationToken: token);
                var text = string.Join(Environment.NewLine, result.Content.OfType<TextContentBlock>().Select(block => block.Text));
                if (result.IsError == true)
                {
                    throw new CliException(text);
                }
                await output.WriteLineAsync(text);
            }
            catch (Exception exception) when (exception is McpException or HttpRequestException)
            {
                throw new CliException("The private MCP call could not be completed.");
            }
        });
        return new Command("mcp", "Operate the genealogy through the OAuth-protected MCP server.") { call };
    }

    private static Dictionary<string, object?> Parse(string? json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, object?>>(json ?? "{}")
                ?? throw new CliException("Provide MCP arguments as a JSON object.");
        }
        catch (JsonException)
        {
            throw new CliException("Provide MCP arguments as a JSON object.");
        }
    }
}
