using System.Security.Cryptography;
using FluentAssertions;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;

namespace Genealogie.Application.Tests.Genealogy;

public sealed class SeparateTreesTests
{
    private static readonly AccountId Other = new(Guid.Parse("a0000000-0000-0000-0000-000000000002"));
    private static readonly GenealogyBatch Batch = new("lot-courant", People: [new BatchPerson("a", "Personne Fictive A", "person", "historical")]);

    private readonly GenealogyApplication application = new();

    [Fact]
    public async Task A_new_account_starts_with_an_empty_tree()
    {
        await application.Person("Personne Fictive A");

        (await application.Tree(Other)).Should().BeEquivalentTo(new Tree([], [], [], [], [], [], [], [], [], [], []));
        (await application.ReadVocabulary.Execute(Other, CancellationToken.None)).Certainties.Should().BeEmpty();
    }

    [Fact]
    public async Task The_same_batch_gives_each_account_records_of_its_own()
    {
        var mine = await Apply(GenealogyApplication.Owner);
        var theirs = await Apply(Other);

        theirs.Created.Should().Be(1);
        theirs.Items.Single().Id.Should().NotBe(mine.Items.Single().Id);
        (await Apply(Other)).Unchanged.Should().Be(1);
        (await application.Tree()).People.Should().ContainSingle();
    }

    [Fact]
    public async Task A_batch_applied_before_accounts_had_their_own_tree_still_names_what_it_created()
    {
        var formerId = new Guid(SHA256.HashData("genealogie-batch\nlot-courant\nperson\na"u8).AsSpan(0, 16));
        application.EventStore.Seed(new TaggedEvent(new PersonRecorded(new Person(formerId, "Personne Fictive A", "person", "historical"),
            GenealogyApplication.Owner, application.Clock.Now), [GenealogyTags.TreeOf(GenealogyApplication.Owner)]));

        (await Apply(GenealogyApplication.Owner)).Unchanged.Should().Be(1);
        (await Apply(Other)).Created.Should().Be(1);
    }

    private async Task<BatchReport> Apply(AccountId actor) =>
        (await application.ApplyBatch.Execute(new ApplyGenealogyBatchCommand(actor, Batch, DryRun: false), CancellationToken.None)).ShouldSucceed();
}
