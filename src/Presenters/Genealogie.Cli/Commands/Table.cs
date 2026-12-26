namespace Genealogie.Cli.Commands;

/// <summary>Writes rows as aligned columns, each as wide as its widest value; amounts are aligned on the right.</summary>
internal static class Table
{
    private const string Gap = "  ";

    public static async Task Write(TextWriter output, string[] headers, IReadOnlyList<string[]> rows, params int[] rightAligned)
    {
        var widths = headers.Select((header, column) => rows.Select(row => row[column].Length).Append(header.Length).Max()).ToArray();

        string Line(string[] cells) =>
            string.Join(Gap, cells.Select((cell, column) => rightAligned.Contains(column) ? cell.PadLeft(widths[column]) : cell.PadRight(widths[column])))
                .TrimEnd();

        await output.WriteLineAsync(Line(headers));
        foreach (var row in rows)
        {
            await output.WriteLineAsync(Line(row));
        }
    }
}
