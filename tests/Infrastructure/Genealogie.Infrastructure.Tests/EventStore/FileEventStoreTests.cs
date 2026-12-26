using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Infrastructure.Common;
using Genealogie.Infrastructure.EventStore;
using Genealogie.Infrastructure.PersonalData;
using Genealogie.Infrastructure.Tests.Shared;

namespace Genealogie.Infrastructure.Tests.EventStore;

public sealed class FileEventStoreTests : IDisposable
{
    private static readonly Tag Ada = new("account", "ada");
    private static readonly Tag Grace = new("account", "grace");

    private readonly TemporaryDirectory directory = new();

    public void Dispose() => directory.Dispose();

    [Fact]
    public async Task Appended_events_are_read_back_after_a_restart()
    {
        var registered = Fixtures.Registration();
        using (var store = NewStore())
        {
            await store.Append([new TaggedEvent(registered, [Ada])], NoConflictWith(Ada), CancellationToken.None);
        }

        using var restarted = NewStore();
        var history = await restarted.Read(EventQuery.For<AccountRegistered>(Ada), CancellationToken.None);

        history.Events.Should().Equal(registered);
        history.LastPosition.Should().Be(1);
    }

    [Fact]
    public async Task What_the_log_recorded_about_an_event_is_read_back_after_a_restart()
    {
        var clock = new FakeClock();
        using (var store = NewStore(clock: clock))
        {
            await store.Append(
                [new TaggedEvent(Fixtures.Registration(), [Ada]), new TaggedEvent(Fixtures.Registration(), [Ada])],
                NoConflictWith(Ada),
                CancellationToken.None);
        }

        using var restarted = NewStore();
        var history = await restarted.Read(EventQuery.For<AccountRegistered>(Ada), CancellationToken.None);

        history.Entries.Should().SatisfyRespectively(
            entry =>
            {
                entry.Position.Should().Be(1);
                entry.Tags.Should().Equal(Ada);
                entry.RecordedAt.Should().Be(clock.Now);
            },
            entry => entry.Position.Should().Be(2));
        history.Entries.Select(entry => entry.Id).Should().OnlyHaveUniqueItems().And.NotContain(Guid.Empty);
    }

    [Fact]
    public async Task An_event_appended_before_identifiers_existed_reads_back_with_a_stable_identifier()
    {
        var registered = Fixtures.Registration();
        using (var store = NewStore())
        {
            await store.Append([new TaggedEvent(registered, [Ada])], NoConflictWith(Ada), CancellationToken.None);
        }

        var stored = JsonNode.Parse((await File.ReadAllLinesAsync(directory.File("events.jsonl"))).Single())!.AsObject();
        stored.Remove("id");
        await File.WriteAllTextAsync(directory.File("events.jsonl"), stored.ToJsonString());

        using var restarted = NewStore();
        var first = await restarted.Read(EventQuery.For<AccountRegistered>(Ada), CancellationToken.None);
        using var restartedAgain = NewStore();
        var second = await restartedAgain.Read(EventQuery.For<AccountRegistered>(Ada), CancellationToken.None);

        first.Events.Should().Equal(registered);
        first.Entries.Single().Id.Should().NotBe(Guid.Empty).And.Be(second.Entries.Single().Id);
    }

    [Fact]
    public async Task Properties_derived_from_an_event_are_not_stored()
    {
        using var store = NewStore();

        await store.Append([new TaggedEvent(Fixtures.Registration(), [Ada])], NoConflictWith(Ada), CancellationToken.None);

        var payload = JsonNode.Parse((await File.ReadAllLinesAsync(directory.File("events.jsonl"))).Single())!["payload"]!.GetValue<string>();
        JsonNode.Parse(payload)!.AsObject().Select(property => property.Key).Should().NotContain("dataSubject");
    }

    [Fact]
    public async Task An_event_stored_under_a_former_field_name_reads_back_under_the_new_one()
    {
        var registered = Fixtures.Registration();
        using (var store = NewStore())
        {
            await store.Append([new TaggedEvent(registered, [Ada])], NoConflictWith(Ada), CancellationToken.None);
        }

        var stored = JsonNode.Parse((await File.ReadAllLinesAsync(directory.File("events.jsonl"))).Single())!.AsObject();
        stored["payload"] = stored["payload"]!.GetValue<string>().Replace("\"occurredAt\"", "\"registeredAt\"");
        await File.WriteAllTextAsync(directory.File("events.jsonl"), stored.ToJsonString());

        using var restarted = NewStore();

        (await restarted.Read(EventQuery.For<AccountRegistered>(Ada), CancellationToken.None)).Events.Should().Equal(registered);
    }

    [Fact]
    public async Task Only_events_carrying_all_the_queried_tags_are_read()
    {
        using var store = NewStore();
        var ada = Fixtures.Registration("ada@example.com");
        await store.Append([new TaggedEvent(ada, [Ada]), new TaggedEvent(Fixtures.Registration("grace@example.com"), [Grace])], NoConflictWith(Ada), CancellationToken.None);

        var history = await store.Read(EventQuery.For<AccountRegistered>(Ada), CancellationToken.None);

        history.Events.Should().Equal(ada);
        history.LastPosition.Should().Be(1);
    }

    [Fact]
    public async Task Nothing_matching_reads_as_an_empty_history()
    {
        using var store = NewStore();

        var history = await store.Read(EventQuery.For<AccountRegistered>(Ada), CancellationToken.None);

        history.Events.Should().BeEmpty();
        history.LastPosition.Should().BeNull();
    }

    [Fact]
    public async Task An_append_fails_when_the_boundary_changed_since_the_decision()
    {
        using var store = NewStore();
        var seen = await store.Read(EventQuery.For<AccountRegistered>(Ada), CancellationToken.None);
        await store.Append([new TaggedEvent(Fixtures.Registration(), [Ada])], NoConflictWith(Ada), CancellationToken.None);

        var result = await store.Append(
            [new TaggedEvent(Fixtures.Registration(), [Ada])],
            new AppendCondition(EventQuery.For<AccountRegistered>(Ada), seen.LastPosition),
            CancellationToken.None);

        result.Error.Should().Be(EventStoreErrors.ConcurrentChange);
        (await store.Read(EventQuery.For<AccountRegistered>(Ada), CancellationToken.None)).Events.Should().ContainSingle();
    }

    [Fact]
    public async Task An_append_succeeds_when_only_events_outside_the_boundary_changed()
    {
        using var store = NewStore();
        var seen = await store.Read(EventQuery.For<AccountRegistered>(Ada), CancellationToken.None);
        await store.Append([new TaggedEvent(Fixtures.Registration(), [Grace])], NoConflictWith(Grace), CancellationToken.None);

        var result = await store.Append(
            [new TaggedEvent(Fixtures.Registration(), [Ada])],
            new AppendCondition(EventQuery.For<AccountRegistered>(Ada), seen.LastPosition),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Personal_data_never_reaches_the_file_in_clear_when_encryption_is_on()
    {
        var registered = Fixtures.Registration("ada@example.com");
        using var store = NewStore(Encrypted());

        await store.Append([new TaggedEvent(registered, [Ada])], NoConflictWith(Ada), CancellationToken.None);

        (await File.ReadAllTextAsync(directory.File("events.jsonl"))).Should().NotContain("ada@example.com").And.NotContain("Ada\"");
        (await store.Read(EventQuery.For<AccountRegistered>(Ada), CancellationToken.None)).Events.Should().Equal(registered);
    }

    [Fact]
    public async Task Personal_data_can_no_longer_be_read_once_its_key_is_forgotten()
    {
        var registered = Fixtures.Registration();
        using (var store = NewStore(Encrypted()))
        {
            await store.Append([new TaggedEvent(registered, [Ada])], NoConflictWith(Ada), CancellationToken.None);
        }

        File.Delete(Path.Combine(directory.File("keys"), $"{registered.AccountId}.key"));
        using var restarted = NewStore(Encrypted());

        await restarted.Invoking(store => store.Read(EventQuery.For<AccountRegistered>(Ada), CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*erased*");
    }

    [Fact]
    public async Task What_was_recorded_before_trees_were_separate_belongs_to_whoever_recorded_it()
    {
        AccountId romain = new(Guid.NewGuid()), other = new(Guid.NewGuid());
        var boundary = new AppendCondition(EventQuery.For<PersonRecorded>(new Tag("none", "none")), null);
        var mine = new PersonRecorded(new Person(Guid.NewGuid(), "Personne Fictive A", "person", "historical"), romain, new FakeClock().Now);
        var theirs = mine with { Person = mine.Person with { Id = Guid.NewGuid() }, InitiatedBy = other };
        using (var store = NewStore(Encrypted()))
        {
            await store.Append([new TaggedEvent(mine, []), new TaggedEvent(theirs, [])], boundary, CancellationToken.None);
        }
        var before = await File.ReadAllTextAsync(directory.File("events.jsonl"));

        using var restarted = NewStore(Encrypted());

        (await restarted.Read(EventQuery.For<PersonRecorded>(GenealogyTags.TreeOf(romain)), CancellationToken.None)).Events.Should().Equal(mine);
        (await restarted.Read(EventQuery.For<PersonRecorded>(GenealogyTags.TreeOf(other)), CancellationToken.None)).Events.Should().Equal(theirs);
        (await File.ReadAllTextAsync(directory.File("events.jsonl"))).Should().Be(before);
    }

    private static AppendCondition NoConflictWith(Tag tag) => new(EventQuery.For<AccountRegistered>(tag), null);

    private FileEventStore NewStore(IPersonalDataProtector? protector = null, FakeClock? clock = null) =>
        new(
            Options.Create(new FileEventStoreOptions { FilePath = directory.File("events.jsonl") }),
            protector ?? new PlaintextPersonalDataProtector(),
            clock ?? new FakeClock(),
            new RandomIdentifierGenerator());

    private AesGcmPersonalDataProtector Encrypted() =>
        new(new FileDataKeyStore(Options.Create(new PersonalDataEncryptionOptions
        {
            MasterKey = MasterKey,
            KeyDirectory = directory.File("keys"),
        })));

    private string MasterKey { get; } = Fixtures.NewKey();
}
