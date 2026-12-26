using System.Text.Json.Nodes;
using FluentAssertions;
using Genealogie.Domain;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Identification;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Sharing;
using Genealogie.Infrastructure.EventStore;
using Genealogie.Infrastructure.Tests.Shared;

namespace Genealogie.Infrastructure.Tests.EventStore;

public sealed class EventSerializerTests
{
    private static readonly AccountId Operator = new(Guid.Parse("a0000000-0000-0000-0000-000000000001"));
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Id = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid Other = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly LifeEventDetails Details = new(Id, Other, new HistoricalDate("mars 1842", "1842-03", "month", "PISTE"),
        new Location(Id, "la Ville Fictive", "rue Fictive", "ATTESTE"), "HYPOTHESE", "Note fictive.");

    private static readonly ShareLinkLabel Label =
        ShareLinkLabel.Create("Cousins").Match(label => label, error => throw new InvalidOperationException(error.Code));

    private static readonly LifeEventDetails Shared = Details with
    {
        RelatedIds = [Id, Other],
        Type = "marriage",
        Text = "Texte fictif",
        EndDate = new HistoricalDate("fin 1850"),
        Origin = new Location(null, "Hameau-Exemple"),
    };

    private static readonly IDomainEvent[] Events =
    [
        Fixtures.Registration() with
        {
            Name = AccountName.Create("Ada", "de Fictive").Match(name => name, error => throw new InvalidOperationException(error.Code)),
        },
        new PersonRecorded(new Person(Id, "Ada Fictive", "person", "historical", "Note.", "Ada", "Marie Rose", "Fictive"), Operator, Now),
        new PersonWithdrawn(Id, "Erreur.", Operator, Now),
        new PeopleMerged(Id, Other, "Doublon.", Operator, Now),
        new BirthRecorded(Details, Operator, Now),
        new BaptismRecorded(Details, Operator, Now),
        new DeathRecorded(Details, Operator, Now),
        new BurialRecorded(Details with { Date = null, Location = null }, Operator, Now),
        new CremationRecorded(Details, Operator, Now),
        new BurialTransferred(Shared with { RelatedIds = null }, Operator, Now),
        new ParentageRecorded(Shared, Operator, Now),
        new AdoptionRecorded(Shared, Operator, Now),
        new SiblingRecorded(Shared, Operator, Now),
        new UnionRecorded(Shared with { PersonUsedSurname = "Exemple", PartnerUsedSurname = "Fictive-Exemple" }, Operator, Now),
        new UnionEnded(Details with { UnionId = Id }, Operator, Now),
        new MoveRecorded(Shared, Operator, Now),
        new ResidenceRecorded(Shared, Operator, Now),
        new OccupationRecorded(Shared, Operator, Now),
        new NameVariantRecorded(Shared, Operator, Now),
        new OtherLifeEventRecorded(Shared, Operator, Now),
        new LifeEventPreferred(Id, Other, Operator, Now),
        new LifeEventRuledOut(Id, Other, "Homonyme.", Operator, Now),
        new LifeEventReopened(Id, Other, Operator, Now),
        new LifeEventWithdrawn(Id, Other, "Erreur.", Operator, Now),
        new DocumentWithdrawn(Id, Other, "Mauvais fichier.", Operator, Now),
        new PlaceRecorded(new Place(Id, "Ville-Fictive", "commune", "France", "00000", 48.5, -0.5, "commune", "Note."), Operator, Now),
        new ParticipantRecorded(new Participant(Id, Other, null, "B. Fictif", "witness", "Note."), Operator, Now),
        new ParticipantWithdrawn(Id, "Erreur.", Operator, Now),
        new EvidenceAttached(new Evidence(Id, Other, "supports", "Note.", "date", "acte 12"), Other, Operator, Now),
        new EvidenceWithdrawn(new Evidence(Id, Other, "supports", "Note.", "date", "acte 12"), Other, "Erreur.", Operator, Now),
        new ShareLinkCreated(new ShareLinkId(Id), Label, "empreinte", Operator, Now),
        new ShareLinkRevoked(new ShareLinkId(Id), Operator, Now),
        new AccountIdentified(Id, Operator, Now),
        new AccountIdentificationWithdrawn(Operator, Now),
        new RelativeInvited(new InvitationId(Id), Other, Fixtures.Email("grace@example.com"), Operator, Now),
        new InvitationEmailRequested(new InvitationId(Id), Operator, Now),
        new InvitationAccepted(new InvitationId(Id), Operator, Now),
        new InvitationWithdrawn(new InvitationId(Id), Operator, Now),
    ];

    [Fact]
    public void Stored_events_read_back_identical()
    {
        foreach (var @event in Events)
        {
            var name = EventSerializer.NameOf(@event.GetType());

            EventSerializer.Deserialize(name, EventSerializer.Serialize(@event)).Should().BeEquivalentTo(@event, options => options.RespectingRuntimeTypes());
        }
    }

    [Fact]
    public void An_account_opened_before_names_had_parts_reads_back_with_the_whole_name_only()
    {
        var json = JsonNode.Parse(EventSerializer.Serialize(Fixtures.Registration()))!;
        json["name"] = "Ada de Fictive";

        var registered = (AccountRegistered)EventSerializer.Deserialize("AccountRegistered", json.ToJsonString());

        registered.Name.Value.Should().Be("Ada de Fictive");
        registered.Name.Parts.Should().BeNull();
    }

    [Fact]
    public void A_person_recorded_before_names_had_parts_reads_back_with_empty_ones()
    {
        var recorded = new PersonRecorded(new Person(Id, "Ada Fictive", "person", "historical"), Operator, Now);
        var json = JsonNode.Parse(EventSerializer.Serialize(recorded))!;
        foreach (var part in new[] { "givenName", "otherGivenNames", "surname" })
        {
            json["person"]!.AsObject().Remove(part).Should().BeTrue();
        }

        EventSerializer.Deserialize("PersonRecorded", json.ToJsonString()).Should().Be(recorded);
    }

    [Fact]
    public void A_union_recorded_before_it_had_used_surnames_reads_back_without_any()
    {
        var recorded = new UnionRecorded(Shared, Operator, Now);
        var json = JsonNode.Parse(EventSerializer.Serialize(recorded))!;
        foreach (var surname in new[] { "personUsedSurname", "partnerUsedSurname" })
        {
            json["details"]!.AsObject().Remove(surname);
        }

        EventSerializer.Deserialize("UnionRecorded", json.ToJsonString()).Should().BeEquivalentTo(recorded);
    }
}
