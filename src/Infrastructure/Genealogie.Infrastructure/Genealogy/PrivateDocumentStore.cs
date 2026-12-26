using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Infrastructure.PersonalData;
using Microsoft.Extensions.Options;

namespace Genealogie.Infrastructure.Genealogy;

public sealed class DocumentStoreOptions
{
    public string Directory { get; set; } = "data/documents";
}

public sealed class PrivateDocumentStore(FileDataKeyStore keys, IOptions<DocumentStoreOptions> options) : IDocumentStore
{
    public async Task Store(Document document, byte[] contents, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(options.Value.Directory);
        var path = PathOf(document);
        var temporary = path + ".staging";
        var ciphertext = AesGcmEnvelope.Seal(keys.GetOrCreate(new AccountId(document.SourceId)), contents, document.Id.ToByteArray());
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await stream.WriteAsync(ciphertext, cancellationToken);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public async Task<byte[]> Read(Document document, CancellationToken cancellationToken) =>
        AesGcmEnvelope.Open(keys.Get(new AccountId(document.SourceId)),
            await File.ReadAllBytesAsync(PathOf(document), cancellationToken), document.Id.ToByteArray());

    public void Erase(Document document) => File.Delete(PathOf(document));

    private string PathOf(Document document) => Path.Combine(options.Value.Directory, $"{document.Id:N}.bin");
}
