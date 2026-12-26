using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;

namespace Genealogie.Application.Tests.Shared;

/// <summary>
/// The genealogy use cases wired to an in-memory event log, acting as the owner of one tree. Unless asked for an empty
/// journal, the owner has already recorded the fictional certainty levels <see cref="Certainties"/>.
/// </summary>
public sealed class GenealogyApplication
{
    public static readonly AccountId Owner = new(Guid.Parse("a0000000-0000-0000-0000-000000000001"));
    public static readonly string[] Certainties = ["ATTESTE", "TEMOIGNAGE", "HYPOTHESE", "PISTE", "DIVERGENCE"];

    private readonly int seeded;

    public GenealogyApplication(bool emptyJournal = false)
    {
        if (!emptyJournal)
        {
            foreach (var (code, order) in Certainties.Select((code, order) => (code, order)))
            {
                EventStore.Seed(new TaggedEvent(new CertaintyRecorded(
                    new Certainty(Guid.NewGuid(), code, $"Libellé {code}", $"Définition fictive de {code}.", order), Owner, Clock.Now), [GenealogyTags.TreeOf(Owner)]));
            }
        }

        seeded = EventStore.Appended.Count();
        Journal = new GenealogyJournal(EventStore);
        RecordPerson = new RecordPerson(Journal, Clock, Identifiers);
        WithdrawPerson = new WithdrawPerson(EventStore, Journal, Clock);
        MergePeople = new MergePeople(EventStore, Journal, Clock);
        RecordSource = new RecordSource(Journal, Clock, Identifiers);
        AttachEvidence = new AttachEvidence(Journal, Clock);
        WithdrawEvidence = new WithdrawEvidence(Journal, Clock);
        RecordPlace = new RecordPlace(Journal, Clock, Identifiers);
        RecordLifeEvent = new RecordLifeEvent(Journal, Clock, Identifiers);
        PreferLifeEvent = new PreferLifeEvent(Journal, Clock);
        RuleOutLifeEvent = new RuleOutLifeEvent(Journal, Clock);
        ReopenLifeEvent = new ReopenLifeEvent(Journal, Clock);
        WithdrawLifeEvent = new WithdrawLifeEvent(Journal, Clock);
        RecordParticipant = new RecordParticipant(Journal, Clock, Identifiers);
        WithdrawParticipant = new WithdrawParticipant(Journal, Clock);
        ApplyBatch = new ApplyGenealogyBatch(Journal, Clock);
        RecordCertainty = new RecordCertainty(Journal, Identifiers, Clock);
        ReadVocabulary = new ReadVocabulary(Journal);
        ReadTree = new ReadTree(Journal);
    }

    public InMemoryEventStore EventStore { get; } = new();
    public FakeClock Clock { get; } = new();
    public SequentialIdentifierGenerator Identifiers { get; } = new();
    public GenealogyJournal Journal { get; }
    public RecordPerson RecordPerson { get; }
    public WithdrawPerson WithdrawPerson { get; }
    public MergePeople MergePeople { get; }
    public RecordSource RecordSource { get; }
    public AttachEvidence AttachEvidence { get; }
    public WithdrawEvidence WithdrawEvidence { get; }
    public RecordPlace RecordPlace { get; }
    public RecordLifeEvent RecordLifeEvent { get; }
    public PreferLifeEvent PreferLifeEvent { get; }
    public RuleOutLifeEvent RuleOutLifeEvent { get; }
    public ReopenLifeEvent ReopenLifeEvent { get; }
    public WithdrawLifeEvent WithdrawLifeEvent { get; }
    public RecordParticipant RecordParticipant { get; }
    public WithdrawParticipant WithdrawParticipant { get; }
    public ApplyGenealogyBatch ApplyBatch { get; }
    public RecordCertainty RecordCertainty { get; }
    public ReadVocabulary ReadVocabulary { get; }
    public ReadTree ReadTree { get; }

    /// <summary>The events written by the use cases under test, without the certainty levels seeded beforehand.</summary>
    public IEnumerable<TaggedEvent> Written =>
        EventStore.Appended.Skip(seeded);

    public async Task<Guid> Person(string name, string privacy = "historical") =>
        (await RecordPerson.Execute(
            new RecordPersonCommand(Owner, new Person(Guid.Empty, name, "person", privacy), IsCorrection: false),
            CancellationToken.None)).ShouldSucceed();

    public async Task<Domain.Results.Result<Guid>> Parentage(Guid parent, Guid child, string certainty = "HYPOTHESE") =>
        (await Record("parentage", Fact(parent, [child]) with { Certainty = certainty })).Match<Domain.Results.Result<Guid>>(
            saved => saved.Id, error => error);

    /// <summary>A fact about a person, and possibly others, to complete with what its kind expects.</summary>
    public static LifeEventDetails Fact(Guid person, params Guid[] related) =>
        new(Guid.Empty, person, null, null, "HYPOTHESE", RelatedIds: related.Length == 0 ? null : related);

    public Task<Domain.Results.Result<SavedLifeEvent>> Record(string kind, LifeEventDetails details) =>
        RecordLifeEvent.Execute(new RecordLifeEventCommand(Owner, new LifeEvent(kind, details), IsCorrection: false), CancellationToken.None);

    public Task<Domain.Results.Result<SavedLifeEvent>> LifeEvent(Guid person, string kind = "birth", string certainty = "HYPOTHESE",
        HistoricalDate? date = null, Location? location = null, string note = "") =>
        RecordLifeEvent.Execute(
            new RecordLifeEventCommand(Owner, new LifeEvent(kind,
                new LifeEventDetails(Guid.Empty, person, date, location, certainty, note)), IsCorrection: false),
            CancellationToken.None);

    public Task<Domain.Results.Result<Guid>> Place(Place place) =>
        RecordPlace.Execute(new RecordPlaceCommand(Owner, place, IsCorrection: false), CancellationToken.None);

    public Task<Domain.Results.Result<Guid>> Participant(Participant participant) =>
        RecordParticipant.Execute(new RecordParticipantCommand(Owner, participant, IsCorrection: false), CancellationToken.None);

    public Task<Tree> Tree(AccountId? owner = null) => ReadTree.Execute(new ReadTreeQuery(owner ?? Owner), CancellationToken.None);
}
