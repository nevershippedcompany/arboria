using Genealogie.Domain.Accounts;

namespace Genealogie.Domain.Genealogy;

public interface IGenealogyEvent : IUserInitiatedEvent, IPersonalDataEvent
{
    void Apply(GenealogyState state);
}

public sealed record PersonRecorded(Person Person, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(Person.Id);
    public void Apply(GenealogyState state) => state.People[Person.Id] = Person;
}

/// <summary>The record was a mistake and nothing referred to it.</summary>
public sealed record PersonWithdrawn(Guid PersonId, string Reason, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(PersonId);
    public void Apply(GenealogyState state) => state.People.Remove(PersonId);
}

/// <summary>Two records were about the same person: whatever referred to the absorbed one is about the kept one.</summary>
public sealed record PeopleMerged(Guid KeptId, Guid AbsorbedId, string Reason, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(KeptId);
    public void Apply(GenealogyState state) => state.Merge(KeptId, AbsorbedId);
}

public sealed record SourceRecorded(Source Source, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(Source.Id);
    public void Apply(GenealogyState state) => state.Sources[Source.Id] = Source;
}

public sealed record EvidenceAttached(Evidence Evidence, Guid PersonId, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(PersonId);
    public void Apply(GenealogyState state) => state.Evidence[Evidence.Key()] = Evidence;
}

public sealed record CertaintyRecorded(Certainty Certainty, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(Certainty.Id);
    public void Apply(GenealogyState state) => state.Certainties[Certainty.Code] = Certainty;
}

public sealed record DocumentaryRecordPreserved(DocumentaryRecord Record, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(Record.PersonId ?? Record.SourceId ?? Record.ProfileId ?? Record.Id);
    public void Apply(GenealogyState state) => state.References[Record.Id] = Record;
}

public sealed record DocumentAttached(Document Document, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(Document.SourceId);
    public void Apply(GenealogyState state) => state.Documents[Document.Id] = Document;
}

/// <summary>A document was attached by mistake. Its contents are erased; only this trace of it remains.</summary>
public sealed record DocumentWithdrawn(Guid DocumentId, Guid SourceId, string Reason, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(SourceId);
    public void Apply(GenealogyState state) => state.Documents.Remove(DocumentId);
}
