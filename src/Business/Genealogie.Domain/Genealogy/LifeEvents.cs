using Genealogie.Domain.Accounts;

namespace Genealogie.Domain.Genealogy;

/// <summary>A date as its source words it, normalized when it can be. Its certainty, when given, replaces the fact's.</summary>
public sealed record HistoricalDate(string Wording, string? Value = null, string? Precision = null, string? Certainty = null);

/// <summary>
/// Where a fact happened: a recorded place when it is identified, the wording of the source, and a detail such as a
/// street or a hamlet. Its certainty, when given, replaces the fact's.
/// </summary>
public sealed record Location(Guid? PlaceId, string Wording = "", string Detail = "", string? Certainty = null);

/// <summary>A place facts refer to. Its coordinates are known together with how precisely they locate it, or not at all.</summary>
public sealed record Place(Guid Id, string Name, string Kind, string Within = "", string OfficialCode = "",
    double? Latitude = null, double? Longitude = null, string? PointPrecision = null, string Note = "");

/// <summary>
/// What is known of a fact in someone's life. Which of the optional fields a kind of fact takes, and who its people
/// are, is described by its <see cref="LifeEventKindTerm"/>. The used surnames are those a union gave its partners.
/// </summary>
public sealed record LifeEventDetails(Guid Id, Guid PersonId, HistoricalDate? Date, Location? Location, string Certainty, string Note = "",
    IReadOnlyList<Guid>? RelatedIds = null, string? Type = null, string? Text = null, HistoricalDate? EndDate = null,
    Location? Origin = null, Guid? UnionId = null, string? PersonUsedSurname = null, string? PartnerUsedSurname = null)
{
    public IReadOnlyList<Guid> Related() => RelatedIds ?? [];

    /// <summary>Compares the related people one by one, which record equality does not.</summary>
    public bool IsSameAs(LifeEventDetails other) =>
        this with { RelatedIds = null } == other with { RelatedIds = null } && Related().SequenceEqual(other.Related());
}

public sealed record LifeEvent(string Kind, LifeEventDetails Details)
{
    /// <summary>The event that records this checked fact.</summary>
    public LifeEventRecorded Recorded(AccountId actor, DateTimeOffset now) => Kind switch
    {
        GenealogyVocabulary.Birth => new BirthRecorded(Details, actor, now),
        GenealogyVocabulary.Baptism => new BaptismRecorded(Details, actor, now),
        GenealogyVocabulary.Death => new DeathRecorded(Details, actor, now),
        GenealogyVocabulary.Burial => new BurialRecorded(Details, actor, now),
        GenealogyVocabulary.Cremation => new CremationRecorded(Details, actor, now),
        GenealogyVocabulary.BurialTransfer => new BurialTransferred(Details, actor, now),
        GenealogyVocabulary.Parentage => new ParentageRecorded(Details, actor, now),
        GenealogyVocabulary.Adoption => new AdoptionRecorded(Details, actor, now),
        GenealogyVocabulary.Sibling => new SiblingRecorded(Details, actor, now),
        GenealogyVocabulary.Union => new UnionRecorded(Details, actor, now),
        GenealogyVocabulary.UnionEnd => new UnionEnded(Details, actor, now),
        GenealogyVocabulary.Move => new MoveRecorded(Details, actor, now),
        GenealogyVocabulary.Residence => new ResidenceRecorded(Details, actor, now),
        GenealogyVocabulary.Occupation => new OccupationRecorded(Details, actor, now),
        GenealogyVocabulary.NameVariant => new NameVariantRecorded(Details, actor, now),
        GenealogyVocabulary.OtherLifeEvent => new OtherLifeEventRecorded(Details, actor, now),
        _ => throw new InvalidOperationException($"No event records a life event of kind '{Kind}'."),
    };
}

/// <summary>Someone a record names besides its subject: a recorded person, a name as written, or both.</summary>
public sealed record Participant(Guid Id, Guid LifeEventId, Guid? PersonId, string Name, string Role, string Note = "");
