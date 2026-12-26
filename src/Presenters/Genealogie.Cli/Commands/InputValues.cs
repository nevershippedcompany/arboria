using System.CommandLine.Parsing;
using System.Globalization;

namespace Genealogie.Cli.Commands;

/// <summary>Reads dates and amounts written as in a statement file, whatever the culture of the machine.</summary>
internal static class InputValues
{
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd/MM/yyyy"];

    public static DateOnly? Date(ArgumentResult result)
    {
        var token = result.Tokens.Single().Value;
        if (DateOnly.TryParseExact(token.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        result.AddError($"'{token}' is not a date written YYYY-MM-DD or DD/MM/YYYY.");
        return null;
    }

    public static decimal Amount(ArgumentResult result)
    {
        var token = result.Tokens.Single().Value;
        if (decimal.TryParse(
            token.Trim().Replace(',', '.'),
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out var amount))
        {
            return amount;
        }

        result.AddError($"'{token}' is not an amount, such as -12.50 or 1250,00.");
        return default;
    }
}
