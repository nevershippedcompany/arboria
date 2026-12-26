using Genealogie.Domain.Accounts;

namespace Genealogie.Domain.Genealogy;

/// <summary>A fact in the life of one or several people was established. Recording the same ID again corrects it.</summary>
public abstract record LifeEventRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public abstract string Kind { get; }
    // A fact shared by several people belongs to none of them alone: it has a key of its own.
    public AccountId DataSubject => new(Details.UnionId ?? (Details.Related().Count > 0 ? Details.Id : Details.PersonId));
    public void Apply(GenealogyState state) => state.LifeEvents[Details.Id] = new LifeEvent(Kind, Details);
}

public sealed record BirthRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.Birth;
}

public sealed record BaptismRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.Baptism;
}

public sealed record DeathRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.Death;
}

public sealed record BurialRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.Burial;
}

public sealed record CremationRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.Cremation;
}

public sealed record BurialTransferred(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.BurialTransfer;
}

public sealed record ParentageRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.Parentage;
}

public sealed record AdoptionRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.Adoption;
}

public sealed record SiblingRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.Sibling;
}

public sealed record UnionRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.Union;
}

public sealed record UnionEnded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.UnionEnd;
}

public sealed record MoveRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.Move;
}

public sealed record ResidenceRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.Residence;
}

public sealed record OccupationRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.Occupation;
}

public sealed record NameVariantRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.NameVariant;
}

public sealed record OtherLifeEventRecorded(LifeEventDetails Details, AccountId InitiatedBy, DateTimeOffset OccurredAt)
    : LifeEventRecorded(Details, InitiatedBy, OccurredAt)
{
    public override string Kind => GenealogyVocabulary.OtherLifeEvent;
}

/// <summary>The account holder retained this candidate among those of the same person and kind.</summary>
public sealed record LifeEventPreferred(Guid LifeEventId, Guid PersonId, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(PersonId);
    public void Apply(GenealogyState state) => state.PreferredLifeEvents[(PersonId, state.LifeEvents[LifeEventId].Kind)] = LifeEventId;
}

/// <summary>A candidate was studied and dismissed. It stays visible, so that it is not studied again.</summary>
public sealed record LifeEventRuledOut(Guid LifeEventId, Guid PersonId, string Reason, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(PersonId);
    public void Apply(GenealogyState state) => state.RuledOutLifeEvents[LifeEventId] = Reason;
}

/// <summary>A dismissed candidate is worth studying again.</summary>
public sealed record LifeEventReopened(Guid LifeEventId, Guid PersonId, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(PersonId);
    public void Apply(GenealogyState state) => state.RuledOutLifeEvents.Remove(LifeEventId);
}

/// <summary>The record was a mistake: unlike a dismissed candidate, it is no longer shown.</summary>
public sealed record LifeEventWithdrawn(Guid LifeEventId, Guid PersonId, string Reason, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(PersonId);
    public void Apply(GenealogyState state)
    {
        state.LifeEvents.Remove(LifeEventId);
        // The end of a union means nothing without it.
        foreach (var end in state.LifeEvents.Values.Where(lifeEvent => lifeEvent.Details.UnionId == LifeEventId).ToArray())
        {
            state.LifeEvents.Remove(end.Details.Id);
        }
    }
}

public sealed record PlaceRecorded(Place Place, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(Place.Id);
    public void Apply(GenealogyState state) => state.Places[Place.Id] = Place;
}

/// <summary>Recording the same ID again corrects the participant, for example once the name is matched to a person.</summary>
public sealed record ParticipantRecorded(Participant Participant, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    // A participant known by name only is not a recorded person: their data has its own key.
    public AccountId DataSubject => new(Participant.PersonId ?? Participant.Id);
    public void Apply(GenealogyState state) => state.Participants[Participant.Id] = Participant;
}

public sealed record ParticipantWithdrawn(Guid ParticipantId, string Reason, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(ParticipantId);
    public void Apply(GenealogyState state) => state.Participants.Remove(ParticipantId);
}

public sealed record EvidenceWithdrawn(Evidence Evidence, Guid PersonId, string Reason, AccountId InitiatedBy, DateTimeOffset OccurredAt) : IGenealogyEvent
{
    public AccountId DataSubject => new(PersonId);
    public void Apply(GenealogyState state) => state.Evidence.Remove(Evidence.Key());
}
