using System.Globalization;
using Genealogie.Cli.Sessions;

namespace Genealogie.Cli;

// An explicit entry point, in its namespace, so that it does not clash with the Program of Genealogie.Api in the tests.
internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        // The texts of the command line library follow the language of the machine; the CLI speaks English throughout.
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        var address = ApiAddress.FromEnvironment();
        if (address is null)
        {
            await Console.Error.WriteLineAsync($"{ApiAddress.Variable} must be an absolute http(s) address, such as http://localhost:5287.");
            return 1;
        }

        using var http = new HttpClient { BaseAddress = address };
        return await GenealogieCli.Create(http, SessionStore.InUserProfile(), Console.In).Parse(args).InvokeAsync();
    }
}
