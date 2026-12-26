using FluentAssertions;
using Genealogie.Application.Accounts;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Invitations.AcceptInvitation;
using Genealogie.Application.Invitations.EmailInvitation;
using Genealogie.Application.Invitations.InviteRelative;
using Genealogie.Application.Invitations.ListReceivedInvitations;
using Genealogie.Application.Invitations.ListSentInvitations;
using Genealogie.Application.Invitations.ReadFamilyTree;
using Genealogie.Application.Invitations.WithdrawInvitation;
using Genealogie.Application.Tests.Shared;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Tests.Invitations;

public sealed class InvitationTests
{
    private static readonly AccountId Holder = GenealogyApplication.Owner;
    private static readonly AccountId Relative = new(Guid.Parse("b0000000-0000-0000-0000-000000000002"));
    private static readonly AccountId Stranger = new(Guid.Parse("c0000000-0000-0000-0000-000000000003"));

    private readonly GenealogyApplication application = new();
    private readonly ReversingEmailAddressFingerprinter fingerprinter = new();
    private readonly RecordingInvitationSender sender = new();

    public InvitationTests() => Register(Holder, "holder@example.com");

    [Fact]
    public async Task Someone_without_an_account_finds_their_invitation_once_registered()
    {
        var person = await application.Person("Ada Fictive");
        (await Invite(person, "ada@example.com")).ShouldSucceed();
        (await Sent()).Single().Invitation.AcceptedBy.Should().BeNull();

        Register(Relative, "ada@example.com");

        var received = (await Received(Relative)).Single();
        received.PersonName.Should().Be("Ada Fictive");
        received.InviterName.Should().Be(TestApplication.AdaName);
        (await Accept(Relative, received.Invitation.Id)).ShouldSucceed();
        (await Read(Relative, received.Invitation.Id)).ShouldSucceed().People.Single().Id.Should().Be(person);
        (await Sent()).Single().Invitation.AcceptedBy.Should().Be(Relative);
    }

    [Fact]
    public async Task Nothing_opens_before_the_invitation_is_accepted()
    {
        Register(Relative, "ada@example.com");
        var invitation = (await Invite(await application.Person("Ada Fictive"), "ada@example.com")).ShouldSucceed();

        (await Read(Relative, invitation.Id)).ShouldFail().Should().Be(InvitationErrors.NotFound);
    }

    [Fact]
    public async Task Another_address_neither_sees_nor_uses_the_invitation()
    {
        Register(Relative, "ada@example.com");
        Register(Stranger, "stranger@example.com");
        var invitation = (await Invite(await application.Person("Ada Fictive"), "ada@example.com")).ShouldSucceed();
        (await Accept(Relative, invitation.Id)).ShouldSucceed();

        (await Received(Stranger)).Should().BeEmpty();
        (await Accept(Stranger, invitation.Id)).ShouldFail().Should().Be(InvitationErrors.NotFound);
        (await Read(Stranger, invitation.Id)).ShouldFail().Should().Be(InvitationErrors.NotFound);
        (await Withdraw(Stranger, invitation.Id)).ShouldFail().Should().Be(InvitationErrors.NotFound);
    }

    [Fact]
    public async Task Accepting_again_records_nothing_more()
    {
        Register(Relative, "ada@example.com");
        var invitation = (await Invite(await application.Person("Ada Fictive"), "ada@example.com")).ShouldSucceed();
        (await Accept(Relative, invitation.Id)).ShouldSucceed();
        (await Accept(Relative, invitation.Id)).ShouldSucceed();

        application.Written.Count(written => written.Event is InvitationAccepted).Should().Be(1);
    }

    [Fact]
    public async Task A_withdrawn_invitation_closes_the_tree_and_can_be_made_again()
    {
        Register(Relative, "ada@example.com");
        var person = await application.Person("Ada Fictive");
        var invitation = (await Invite(person, "ada@example.com")).ShouldSucceed();
        (await Accept(Relative, invitation.Id)).ShouldSucceed();

        (await Withdraw(Holder, invitation.Id)).ShouldSucceed();

        (await Read(Relative, invitation.Id)).ShouldFail().Should().Be(InvitationErrors.NotFound);
        (await Received(Relative)).Should().BeEmpty();
        (await Accept(Relative, invitation.Id)).ShouldFail().Should().Be(InvitationErrors.NotFound);
        (await Invite(person, "ada@example.com")).ShouldSucceed();
    }

    [Fact]
    public async Task In_a_tree_a_person_has_one_address_and_an_address_is_one_person()
    {
        var ada = await application.Person("Ada Fictive");
        var other = await application.Person("Autre Fictive");
        (await Invite(ada, "ada@example.com")).ShouldSucceed();

        (await Invite(ada, "other@example.com")).ShouldFail().Should().Be(InvitationErrors.PersonAlreadyInvited);
        (await Invite(other, "ada@example.com")).ShouldFail().Should().Be(InvitationErrors.AddressAlreadyInvited);
    }

    [Fact]
    public async Task Only_a_living_person_of_the_tree_can_be_invited_and_not_by_their_own_address()
    {
        var dead = await application.Person("Morte Fictive");
        (await application.LifeEvent(dead, "death")).ShouldSucceed();

        (await Invite(dead, "ada@example.com")).ShouldFail().Should().Be(InvitationErrors.NotALivingPerson);
        (await Invite(Guid.NewGuid(), "ada@example.com")).ShouldFail().Should().Be(InvitationErrors.PersonNotFound);
        (await Invite(await application.Person("Ada Fictive"), "holder@example.com")).ShouldFail().Should().Be(InvitationErrors.OwnAddress);
    }

    [Fact]
    public async Task A_relative_added_later_appears_and_people_outside_the_family_never_do()
    {
        var ada = await application.Person("Ada Fictive");
        await application.Person("Inconnue Fictive");
        var tree = await OpenTreeOf(ada);
        (await tree()).People.Select(person => person.Name).Should().Equal("Ada Fictive");

        (await application.Parentage(await application.Person("Mère Fictive"), ada)).ShouldSucceed();

        (await tree()).People.Select(person => person.Name).Should().BeEquivalentTo("Ada Fictive", "Mère Fictive");
    }

    [Fact]
    public async Task The_facts_shown_name_nobody_outside_the_family()
    {
        var ada = await application.Person("Ada Fictive");
        var outsider = await application.Person("Inconnue Fictive");
        var place = (await application.Place(new Place(Guid.Empty, "Ville Fictive", "commune", Note: "Secret"))).ShouldSucceed();
        var elsewhere = (await application.Place(new Place(Guid.Empty, "Ailleurs Fictif", "commune"))).ShouldSucceed();
        var birth = (await application.LifeEvent(ada, note: "Secret")).ShouldSucceed().Id;
        var residence = (await application.Record("residence",
            GenealogyApplication.Fact(ada, outsider) with { Location = new Location(place) })).ShouldSucceed().Id;
        (await application.Record("residence", GenealogyApplication.Fact(outsider, ada) with { Location = new Location(elsewhere) })).ShouldSucceed();
        (await application.Record("other", GenealogyApplication.Fact(ada, outsider) with { Text = "Secret" })).ShouldSucceed();
        (await application.Participant(new Participant(Guid.Empty, birth, outsider, "", "witness"))).ShouldSucceed();
        (await application.Participant(new Participant(Guid.Empty, birth, null, "Nom Secret", "witness"))).ShouldSucceed();
        var source = (await application.RecordSource.Execute(new RecordSourceCommand(Holder,
            new Source(Guid.Empty, "Source Secret", "civil_record", "private")), CancellationToken.None)).ShouldSucceed();
        (await application.AttachEvidence.Execute(new AttachEvidenceCommand(Holder,
            new Evidence(birth, source, "supports")), CancellationToken.None)).ShouldSucceed();

        var tree = await (await OpenTreeOf(ada))();

        tree.LifeEvents.Select(fact => fact.Id).Should().BeEquivalentTo([birth, residence]);
        tree.LifeEvents.Should().OnlyContain(fact => fact.Note == "" && fact.RelatedIds.Count == 0);
        tree.Places.Should().ContainSingle().Which.Should().Match<Place>(shown => shown.Id == place && shown.Note == "");
        tree.Participants.Should().BeEmpty();
        tree.Sources.Should().BeEmpty();
        tree.Evidence.Should().BeEmpty();
        tree.Certainties.Should().NotBeEmpty();
    }

    [Fact]
    public async Task An_invitation_is_emailed_to_its_address_in_the_name_of_the_inviter()
    {
        var invitation = (await Invite(await application.Person("Ada Fictive"), "ada@example.com")).ShouldSucceed();

        (await SendEmail(Holder, invitation.Id)).ShouldSucceed();

        sender.Sent.Should().Equal((Address("ada@example.com"), TestApplication.AdaName, Page));
    }

    [Fact]
    public async Task At_most_ten_emails_leave_in_a_day_even_when_invitations_are_withdrawn()
    {
        var person = await application.Person("Ada Fictive");
        var invitation = (await Invite(person, "ada@example.com")).ShouldSucceed();
        for (var email = 0; email < 10; email++)
        {
            (await SendEmail(Holder, invitation.Id)).ShouldSucceed();
        }
        (await Withdraw(Holder, invitation.Id)).ShouldSucceed();
        var again = (await Invite(person, "ada@example.com")).ShouldSucceed();

        (await SendEmail(Holder, again.Id)).ShouldFail().Should().Be(InvitationErrors.TooManyEmails);
        sender.Sent.Should().HaveCount(10);

        application.Clock.Now += TimeSpan.FromDays(1);
        (await SendEmail(Holder, again.Id)).ShouldSucceed();
    }

    [Fact]
    public async Task Only_the_inviter_has_an_invitation_emailed_and_only_while_it_waits()
    {
        Register(Relative, "ada@example.com");
        var invitation = (await Invite(await application.Person("Ada Fictive"), "ada@example.com")).ShouldSucceed();

        (await SendEmail(Relative, invitation.Id)).ShouldFail().Should().Be(InvitationErrors.NotFound);
        (await Accept(Relative, invitation.Id)).ShouldSucceed();
        (await SendEmail(Holder, invitation.Id)).ShouldFail().Should().Be(InvitationErrors.AlreadyAccepted);
        sender.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Without_an_email_service_the_inviter_is_told_and_nothing_is_counted()
    {
        sender.IsAvailable = false;
        var invitation = (await Invite(await application.Person("Ada Fictive"), "ada@example.com")).ShouldSucceed();

        (await SendEmail(Holder, invitation.Id)).ShouldFail().Should().Be(InvitationErrors.EmailUnavailable);

        application.Written.Should().NotContain(written => written.Event is InvitationEmailRequested);
    }

    private static readonly Uri Page = new("https://genealogie.example.com/invitation");

    private Task<Result> SendEmail(AccountId actor, InvitationId id) =>
        new EmailInvitation(application.EventStore, sender, fingerprinter, application.Clock)
            .Execute(new EmailInvitationCommand(actor, id, Page), CancellationToken.None);

    private async Task<Func<Task<Tree>>> OpenTreeOf(Guid person)
    {
        Register(Relative, "ada@example.com");
        var invitation = (await Invite(person, "ada@example.com")).ShouldSucceed();
        (await Accept(Relative, invitation.Id)).ShouldSucceed();
        return async () => (await Read(Relative, invitation.Id)).ShouldSucceed();
    }

    private static EmailAddress Address(string email) => EmailAddress.Create(email).ShouldSucceed();

    private void Register(AccountId id, string email) => application.EventStore.Seed(new TaggedEvent(
        new AccountRegistered(id, Address(email), TestApplication.AdaName, application.Clock.Now),
        [AccountTags.Account(id), AccountTags.EmailAddress(fingerprinter.Fingerprint(Address(email)))]));

    private Task<Result<Invitation>> Invite(Guid person, string email) =>
        new InviteRelative(application.EventStore, application.Journal, fingerprinter, application.Identifiers, application.Clock)
            .Execute(new InviteRelativeCommand(Holder, person, Address(email)), CancellationToken.None);

    private Task<Result> Accept(AccountId actor, InvitationId id) =>
        new AcceptInvitation(application.EventStore, fingerprinter, application.Clock)
            .Execute(new AcceptInvitationCommand(actor, id), CancellationToken.None);

    private Task<Result> Withdraw(AccountId actor, InvitationId id) =>
        new WithdrawInvitation(application.EventStore, fingerprinter, application.Clock)
            .Execute(new WithdrawInvitationCommand(actor, id), CancellationToken.None);

    private Task<IReadOnlyList<SentInvitation>> Sent() =>
        new ListSentInvitations(application.EventStore, application.Journal).Execute(Holder, CancellationToken.None);

    private async Task<IReadOnlyList<ReceivedInvitation>> Received(AccountId recipient) =>
        (await new ListReceivedInvitations(application.EventStore, application.Journal, fingerprinter)
            .Execute(recipient, CancellationToken.None)).ShouldSucceed();

    private Task<Result<Tree>> Read(AccountId actor, InvitationId id) =>
        new ReadFamilyTree(application.EventStore, application.Journal)
            .Execute(new ReadFamilyTreeQuery(actor, id), CancellationToken.None);
}
