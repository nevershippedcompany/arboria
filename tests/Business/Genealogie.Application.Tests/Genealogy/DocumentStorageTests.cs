using FluentAssertions;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Tests.Genealogy;

public sealed class DocumentStorageTests
{
    private static readonly AccountId Owner = GenealogyApplication.Owner;
    private static readonly AccountId Other = new(Guid.Parse("a0000000-0000-0000-0000-000000000002"));
    private static readonly Guid Source = Guid.Parse("b0000000-0000-0000-0000-000000000001");
    private static readonly Guid Ticket = Guid.Parse("b0000000-0000-0000-0000-000000000002");
    private static readonly Guid Existing = Guid.Parse("b0000000-0000-0000-0000-000000000003");

    private readonly GenealogyApplication application = new();
    private readonly Files files = new();

    [Fact]
    public async Task A_document_that_exactly_fills_the_tree_is_accepted()
    {
        Fill(Owner, DocumentLimits.MaximumBytesPerTree - 10);

        (await Receive(10)).IsSuccess.Should().BeTrue();
        files.Stored.Should().Equal(Ticket);
    }

    [Fact]
    public async Task A_document_beyond_the_room_left_is_refused_and_leaves_no_file()
    {
        Fill(Owner, DocumentLimits.MaximumBytesPerTree - 10);

        (await Receive(11)).Error.Should().Be(TransferErrors.Storage);
        files.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task A_full_tree_gets_no_ticket_until_a_document_is_withdrawn()
    {
        Fill(Owner, DocumentLimits.MaximumBytesPerTree);
        (await Start()).Error.Should().Be(TransferErrors.Storage);

        (await new WithdrawDocument(Journal, files, application.Clock)
            .Execute(new WithdrawDocumentCommand(Owner, Existing, "Doublon"), CancellationToken.None)).IsSuccess.Should().BeTrue();

        (await Start()).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task The_documents_of_another_tree_take_no_room()
    {
        Fill(Other, DocumentLimits.MaximumBytesPerTree);
        Seed(Owner, SourceOf(Owner));

        (await Receive(10)).IsSuccess.Should().BeTrue();
    }

    private GenealogyJournal Journal => new(application.EventStore);

    private Task<Result<TransferTicket>> Start() =>
        new StartTransfer(Journal, new Tickets(), application.Clock, new SequentialIdentifierGenerator())
            .Execute(Owner, new DocumentDraft(Source, "Acte", "1"), CancellationToken.None);

    private Task<Result<TransferReceipt>> Receive(int bytes) =>
        new ReceiveTransfer(new Tickets(new Transfer(Ticket, Owner, application.Clock.Now.AddMinutes(15), new DocumentDraft(Source, "Acte", "1"))),
            new AnyPdf(), files, Journal, application.Clock).Execute(Owner, Ticket, "acte.pdf", new byte[bytes], CancellationToken.None);

    private void Fill(AccountId owner, long bytes)
    {
        var half = (int)(bytes / 2);
        Seed(owner, SourceOf(owner),
            new DocumentAttached(new Document(Existing, Source, "Acte", "1", "a.pdf", "application/pdf", half), owner, application.Clock.Now),
            new DocumentAttached(new Document(Guid.NewGuid(), Source, "Acte", "2", "b.pdf", "application/pdf", (int)(bytes - half)), owner, application.Clock.Now));
    }

    private void Seed(AccountId owner, params IGenealogyEvent[] events) =>
        application.EventStore.Seed([.. events.Select(@event => new TaggedEvent(@event, [GenealogyTags.TreeOf(owner)]))]);

    private SourceRecorded SourceOf(AccountId owner) =>
        new(new Source(Source, "Registre", "civil", "private"), owner, application.Clock.Now);

    private sealed class Tickets(Transfer? open = null) : ITransferStore
    {
        public bool Create(Transfer transfer) => true;
        public Transfer? Find(Guid id) => open;
        public bool Remove(Transfer transfer) => true;
    }

    private sealed class AnyPdf : IDocumentMedia
    {
        public Result<(string MediaType, string Extension)> Inspect(byte[] contents) => ("application/pdf", "pdf");
    }

    private sealed class Files : IDocumentStore
    {
        public List<Guid> Stored { get; } = [];

        public Task Store(Document document, byte[] contents, CancellationToken cancellationToken)
        {
            Stored.Add(document.Id);
            return Task.CompletedTask;
        }

        public Task<byte[]> Read(Document document, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void Erase(Document document) => Stored.Remove(document.Id);
    }
}
