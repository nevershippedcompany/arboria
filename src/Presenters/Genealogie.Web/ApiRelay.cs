using Yarp.ReverseProxy.Configuration;

namespace Genealogie.Web;

/// <summary>
/// Relays <c>/api</c> to Genealogie.Api when <c>Api:Url</c> is set, so a deployment serves the client and the API from
/// one origin and the API stays on the private network. In development the client calls the API directly.
/// </summary>
/// <remarks>
/// The MCP endpoint and the OAuth discovery documents are relayed too: assistants such as Claude find them at the address people enter,
/// next to the authorization page of the client.
/// </remarks>
public static class ApiRelay
{
    private const string Cluster = "api";

    public static bool IsEnabled(IConfiguration configuration) => !string.IsNullOrEmpty(configuration["Api:Url"]);

    public static IServiceCollection AddApiRelay(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddReverseProxy().LoadFromMemory(
            [
                Route("api", "/api/{**rest}"),
                Route("mcp", "/mcp"),
                Route("oauth-discovery", "/.well-known/{**rest}"),
            ],
            [
                new ClusterConfig
                {
                    ClusterId = Cluster,
                    Destinations = new Dictionary<string, DestinationConfig>
                    {
                        [Cluster] = new() { Address = configuration["Api:Url"]! },
                    },
                },
            ]);
        return services;
    }

    private static RouteConfig Route(string id, string path) =>
        new() { RouteId = id, ClusterId = Cluster, Match = new RouteMatch { Path = path } };
}
