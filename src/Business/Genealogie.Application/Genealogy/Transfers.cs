using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Genealogy;

public static class DocumentLimits
{
    public const int MaximumBytes = 8 * 1024 * 1024;
    public const long MaximumBytesPerTree = 500L * 1024 * 1024;

    internal static bool HasRoomFor(this GenealogyState state, int bytes) =>
        state.Documents.Values.Sum(document => (long)document.Size) + bytes <= MaximumBytesPerTree;
}

public sealed record DocumentDraft(Guid SourceId, string Title, string Reference);
public sealed record TransferTicket(Guid Ticket, DateTimeOffset ExpiresAt, int MaximumBytes);
public sealed record Transfer(Guid Id, AccountId Actor, DateTimeOffset ExpiresAt, DocumentDraft Document);
public sealed record TransferReceipt(Guid Id);

public interface ITransferStore
{
    bool Create(Transfer transfer);
    Transfer? Find(Guid id);
    bool Remove(Transfer transfer);
}

public interface IDocumentStore
{
    Task Store(Document document, byte[] contents, CancellationToken cancellationToken);
    Task<byte[]> Read(Document document, CancellationToken cancellationToken);
    void Erase(Document document);
}

public interface IDocumentMedia
{
    Result<(string MediaType, string Extension)> Inspect(byte[] contents);
}

public static class TransferErrors
{
    public static readonly Error Missing = new("transfer.missing", "The transfer ticket is invalid, expired or belongs to another account.");
    public static readonly Error Used = new("transfer.used", "This transfer has already been used.");
    public static readonly Error Limit = new("transfer.limit", "Too many open transfers. Wait for a ticket to expire.");
    public static readonly Error Size = new("transfer.size", "Files must be nonempty and at most 8 MiB.");
    public static readonly Error Storage = new("transfer.storage_full", "This tree already holds 500 MiB of documents. Withdraw some before sending others.");
    public static readonly Error DocumentDetails = new("document.details", "Use a document title and reference of at most 250 characters.");
    public static readonly Error MediaType = new("document.invalid_type", "Only standalone PDF, JPEG and PNG documents are accepted.");
}

public sealed class StartTransfer(GenealogyJournal journal, ITransferStore transfers, IClock clock, IIdentifierGenerator identifiers)
{
    public async Task<Result<TransferTicket>> Execute(AccountId actor, DocumentDraft draft, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(draft.Title) || draft.Title.Length > 250
            || string.IsNullOrWhiteSpace(draft.Reference) || draft.Reference.Length > 250)
        {
            return TransferErrors.DocumentDetails;
        }

        var (state, _) = await journal.Read(actor, cancellationToken);
        if (!state.Sources.ContainsKey(draft.SourceId))
        {
            return GenealogyErrors.MissingSource;
        }

        if (!state.HasRoomFor(1))
        {
            return TransferErrors.Storage;
        }

        var transfer = new Transfer(identifiers.NewIdentifier(), actor, clock.Now.AddMinutes(15), draft);
        return transfers.Create(transfer)
            ? new TransferTicket(transfer.Id, transfer.ExpiresAt, DocumentLimits.MaximumBytes)
            : TransferErrors.Limit;
    }
}

/// <summary>What the holder of a ticket is about to send, shown before they choose the file.</summary>
public sealed record PendingTransfer(string SourceTitle, string Title, string Reference, DateTimeOffset ExpiresAt, int MaximumBytes);

public sealed class ReadTransfer(GenealogyJournal journal, ITransferStore transfers)
{
    public async Task<Result<PendingTransfer>> Execute(AccountId actor, Guid ticket, CancellationToken cancellationToken)
    {
        if (transfers.Find(ticket) is not { } pending || pending.Actor != actor)
        {
            return TransferErrors.Missing;
        }

        var (state, _) = await journal.Read(actor, cancellationToken);
        return state.Sources.TryGetValue(pending.Document.SourceId, out var source)
            ? new PendingTransfer(source.Title, pending.Document.Title, pending.Document.Reference, pending.ExpiresAt, DocumentLimits.MaximumBytes)
            : GenealogyErrors.MissingSource;
    }
}

public sealed class ReceiveTransfer(
    ITransferStore transfers, IDocumentMedia media, IDocumentStore documents, GenealogyJournal journal, IClock clock)
{
    public async Task<Result<TransferReceipt>> Execute(
        AccountId actor, Guid ticket, string? filename, byte[] contents, CancellationToken cancellationToken)
    {
        if (contents.Length is 0 or > DocumentLimits.MaximumBytes)
        {
            return TransferErrors.Size;
        }
        var pending = transfers.Find(ticket);
        return pending is null || pending.Actor != actor
            ? TransferErrors.Missing
            : await media.Inspect(contents).Bind(async format =>
        {
            if (!transfers.Remove(pending))
            {
                return Result<TransferReceipt>.Fail(TransferErrors.Used);
            }

            var draft = pending.Document;
            var document = new Document(ticket, draft.SourceId, draft.Title, draft.Reference,
                SafeFilename(filename, format.Extension), format.MediaType, contents.Length);
            await documents.Store(document, contents, cancellationToken);
            // The room left is checked with the append, so that simultaneous uploads cannot exceed it together.
            var receipt = await journal.Write<TransferReceipt>(actor, GenealogyJournal.All, (state, _) =>
                !state.Sources.ContainsKey(document.SourceId) ? GenealogyErrors.MissingSource
                    : !state.HasRoomFor(document.Size) ? TransferErrors.Storage
                    : new GenealogyDecision<TransferReceipt>(new TransferReceipt(ticket),
                        [new DocumentAttached(document, actor, clock.Now)]), cancellationToken);
            if (!receipt.IsSuccess)
            {
                documents.Erase(document);
            }
            return receipt;
        });
    }

    private static string SafeFilename(string? filename, string extension)
    {
        var leaf = (filename ?? "").Replace('\\', '/').Split('/')[^1];
        var baseName = Path.GetFileNameWithoutExtension(leaf);
        var safe = new string([.. baseName.Take(100).Select(character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_' ? character : '_')]);
        return $"{(safe.Length == 0 ? "document" : safe)}.{extension}";
    }
}

public sealed class ReadDocument(GenealogyJournal journal, IDocumentStore documents)
{
    public async Task<Result<(Document Metadata, byte[] Bytes)>> Execute(AccountId owner, Guid id, CancellationToken cancellationToken)
    {
        var (state, _) = await journal.Read(owner, cancellationToken);
        return state.Documents.TryGetValue(id, out var document)
            ? (document, await documents.Read(document, cancellationToken))
            : GenealogyErrors.MissingDocument;
    }
}

public sealed record WithdrawDocumentCommand(AccountId Actor, Guid Id, string Reason);
public sealed class WithdrawDocument(GenealogyJournal journal, IDocumentStore documents, IClock clock)
{
    private static readonly EventQuery Boundary = EventQuery.For<DocumentWithdrawn>();

    public Task<Result<Guid>> Execute(WithdrawDocumentCommand command, CancellationToken cancellationToken) =>
        journal.Write<Document>(command.Actor, Boundary, (state, _) =>
            !state.Documents.TryGetValue(command.Id, out var document) ? GenealogyErrors.MissingDocument
                : string.IsNullOrWhiteSpace(command.Reason) ? GenealogyErrors.MissingReason
                : new GenealogyDecision<Document>(document,
                    [new DocumentWithdrawn(document.Id, document.SourceId, command.Reason, command.Actor, clock.Now)]), cancellationToken)
            // Erased once withdrawn, so that the journal never points to contents that are gone.
            .Map(document =>
            {
                documents.Erase(document);
                return document.Id;
            });
}
