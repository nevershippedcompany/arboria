using System.CommandLine;
using Genealogie.Application.Genealogy;
using Genealogie.Cli.Api;

namespace Genealogie.Cli.Commands;

internal static class DocumentCommand
{
    public static Command Create(GenealogieApi api)
    {
        var file = new Argument<FileInfo>("file");
        var ticket = new Option<Guid>("--ticket") { Required = true, Description = "One-time ticket issued by the MCP server." };
        var upload = new Command("upload", "Send one source document using your authenticated session.") { file, ticket };
        upload.SetCliAction(async (args, output, token) =>
        {
            var path = args.GetRequiredValue(file);
            var contents = await Read(path, token);
            var result = await api.Upload(args.GetRequiredValue(ticket), path.Name, contents, token);
            await output.WriteLineAsync(result.GetRawText());
        });
        return new Command("document", "Transfer a document for a source.") { upload };
    }

    private static async Task<byte[]> Read(FileInfo path, CancellationToken token)
    {
        try
        {
            await using var stream = path.OpenRead();
            if (stream.Length is 0 or > DocumentLimits.MaximumBytes)
            {
                throw new CliException(TransferErrors.Size.Code);
            }
            var bytes = new byte[stream.Length];
            await stream.ReadExactlyAsync(bytes, token);
            return stream.ReadByte() == -1 ? bytes : throw new CliException(TransferErrors.Size.Code);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CliException("transfer.file_unreadable");
        }
    }
}
