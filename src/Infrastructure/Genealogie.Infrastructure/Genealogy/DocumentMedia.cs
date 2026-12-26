using Genealogie.Application.Genealogy;
using Genealogie.Domain.Results;
using MimeDetective;
using MimeDetective.Definitions;

namespace Genealogie.Infrastructure.Genealogy;

public sealed class DocumentMedia : IDocumentMedia
{
    private readonly IContentInspector inspector = new ContentInspectorBuilder { Definitions = DefaultDefinitions.All() }.Build();

    public Result<(string MediaType, string Extension)> Inspect(byte[] contents)
    {
        var mime = inspector.Inspect(contents).Select(match => match.Definition.File.MimeType).Distinct().ToArray();
        return mime.Length != 1 || contents.AsSpan().IndexOf("PK\x05\x06"u8) >= 0
            ? TransferErrors.MediaType : mime[0] switch
            {
                "application/pdf" when contents.AsSpan().StartsWith("%PDF-"u8) && HasPdfTrailer(contents) => ("application/pdf", "pdf"),
                "image/jpeg" when contents.AsSpan().EndsWith(new byte[] { 0xff, 0xd9 }) => ("image/jpeg", "jpg"),
                "image/png" when HasPngTrailer(contents) => ("image/png", "png"),
                _ => TransferErrors.MediaType,
            };
    }

    private static bool HasPngTrailer(ReadOnlySpan<byte> contents) =>
        contents.EndsWith(new byte[] { 0, 0, 0, 0, 0x49, 0x45, 0x4e, 0x44, 0xae, 0x42, 0x60, 0x82 });

    private static bool HasPdfTrailer(ReadOnlySpan<byte> contents)
    {
        var length = contents.Length;
        while (length > 0 && contents[length - 1] is (byte)' ' or (byte)'\r' or (byte)'\n' or (byte)'\t')
        {
            length--;
        }
        return contents[..length].EndsWith("%%EOF"u8);
    }
}
