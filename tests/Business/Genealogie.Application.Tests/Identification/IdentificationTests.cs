using FluentAssertions;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Identification.GetIdentification;
using Genealogie.Application.Identification.IdentifyAccount;
using Genealogie.Application.Identification.WithdrawIdentification;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Identification;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Tests.Identification;

public sealed class IdentificationTests
{
    private static readonly AccountId Holder = GenealogyApplication.Owner;
    private static readonly AccountId Other = new(Guid.Parse("b0000000-0000-0000-0000-000000000002"));

    private readonly GenealogyApplication application = new();

    [Fact]
    public async Task Nobody_is_identified_until_they_say_so() => (await PersonOf(Holder)).Should().BeNull();

    [Fact]
    public async Task A_holder_says_who_they_are_for_their_account_only()
    {
        var person = await application.Person("Ada Fictive");

        (await Identify(person)).ShouldSucceed();

        (await PersonOf(Holder)).Should().Be(person);
        (await PersonOf(Other)).Should().BeNull();
    }

    [Fact]
    public async Task Saying_it_again_records_nothing_more()
    {
        var person = await application.Person("Ada Fictive");
        (await Identify(person)).ShouldSucceed();
        (await Identify(person)).ShouldSucceed();

        application.Written.Count(written => written.Event is AccountIdentified).Should().Be(1);
    }

    [Fact]
    public async Task Another_person_replaces_the_first()
    {
        (await Identify(await application.Person("Ada Fictive"))).ShouldSucceed();
        var second = await application.Person("Homonyme Fictive");

        (await Identify(second)).ShouldSucceed();

        (await PersonOf(Holder)).Should().Be(second);
    }

    [Fact]
    public async Task A_holder_can_take_it_back_and_say_it_again()
    {
        var person = await application.Person("Ada Fictive");
        (await Identify(person)).ShouldSucceed();

        (await Withdraw()).ShouldSucceed();
        (await Withdraw()).ShouldSucceed();
        (await PersonOf(Holder)).Should().BeNull();

        (await Identify(person)).ShouldSucceed();
        (await PersonOf(Holder)).Should().Be(person);
    }

    [Fact]
    public async Task Nobody_can_be_someone_of_another_tree()
    {
        var person = await application.Person("Ada Fictive");

        (await new IdentifyAccount(application.EventStore, application.Journal, application.Clock)
            .Execute(new IdentifyAccountCommand(Other, person), CancellationToken.None)).ShouldFail().Should().Be(IdentificationErrors.PersonNotFound);
    }

    [Fact]
    public async Task An_unknown_person_is_refused() =>
        (await Identify(Guid.NewGuid())).ShouldFail().Should().Be(IdentificationErrors.PersonNotFound);

    [Theory]
    [InlineData("death", null)]
    [InlineData("cremation", null)]
    [InlineData("burial", "grave")]
    public async Task Someone_recorded_as_dead_is_refused_unless_it_was_ruled_out(string kind, string? type)
    {
        var person = await application.Person("Ada Fictive");
        var death = (await application.Record(kind, GenealogyApplication.Fact(person) with { Type = type })).ShouldSucceed();

        (await Identify(person)).ShouldFail().Should().Be(IdentificationErrors.NotALivingPerson);

        (await application.RuleOutLifeEvent.Execute(
            new RuleOutLifeEventCommand(GenealogyApplication.Owner, death.Id, "Homonyme."), CancellationToken.None)).ShouldSucceed();
        (await Identify(person)).ShouldSucceed();
    }

    [Fact]
    public async Task A_group_is_nobody()
    {
        var group = (await application.RecordPerson.Execute(new RecordPersonCommand(GenealogyApplication.Owner,
            new Person(Guid.Empty, "Foyer Fictif", "group", "historical"), IsCorrection: false), CancellationToken.None)).ShouldSucceed();

        (await Identify(group)).ShouldFail().Should().Be(IdentificationErrors.NotALivingPerson);
    }

    private Task<Result> Identify(Guid person) =>
        new IdentifyAccount(application.EventStore, application.Journal, application.Clock)
            .Execute(new IdentifyAccountCommand(Holder, person), CancellationToken.None);

    private Task<Result> Withdraw() =>
        new WithdrawIdentification(application.EventStore, application.Clock)
            .Execute(new WithdrawIdentificationCommand(Holder), CancellationToken.None);

    private async Task<Guid?> PersonOf(AccountId account) =>
        (await new GetIdentification(application.EventStore, application.Journal)
            .Execute(new GetIdentificationQuery(account), CancellationToken.None))?.Id;
}
