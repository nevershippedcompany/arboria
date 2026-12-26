using Microsoft.AspNetCore.Http.Extensions;

namespace Genealogie.Web;

/// <summary>
/// Sends whoever still uses a former address of the application to the same page of its current one, so that the links
/// already given to relatives keep working.
/// </summary>
public static class FormerAddress
{
    /// <summary>The host names the application used to be reached at, separated by commas; none when unset.</summary>
    public const string Setting = "FormerHosts";

    public static void UseFormerAddressRedirection(this WebApplication app)
    {
        var formerHosts = (app.Configuration[Setting] ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (formerHosts.Count == 0)
        {
            return;
        }

        var currentAddress = app.Configuration[$"{ClientConfiguration.Section}:{nameof(ClientConfiguration.ApiUrl)}"]!.TrimEnd('/');
        app.Use((context, next) =>
        {
            if (!formerHosts.Contains(context.Request.Host.Host))
            {
                return next(context);
            }

            // Temporary, so that no browser remembers it if the application has to go back to its former address.
            context.Response.Redirect(currentAddress + context.Request.GetEncodedPathAndQuery(), permanent: false, preserveMethod: true);
            return Task.CompletedTask;
        });
    }
}
