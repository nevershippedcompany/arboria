using Genealogie.Application.Accounts;
using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Invitations.InviteRelative;

/// <summary>An account holder invites a person of their tree to read it, by the email address they own.</summary>
public sealed class InviteRelative(
    IEventStore eventStore,
    GenealogyJournal journal,
    IEmailAddressFingerprinter fingerprinter,
    IIdentifierGenerator identifiers,
    IClock clock)
{
    public async Task<Result<Invitation>> Execute(InviteRelativeCommand command, CancellationToken cancellationToken)
    {
        var (state, _) = await journal.Read(command.Actor, cancellationToken);
        var boundary = InvitationProjection.SentBy(command.Actor);
        var history = await eventStore.Read(boundary, cancellationToken);
        var invited = new RelativeInvited(
            new InvitationId(identifiers.NewIdentifier()), command.PersonId, command.Email, command.Actor, clock.Now);

        return await FindRelative(state, command.PersonId)
            .Bind(_ => eventStore.FindAccount(command.Actor, cancellationToken))
            .Bind(inviter => inviter.Email == command.Email
                ? InvitationErrors.OwnAddress
                : Invitation.EnsureIsNew(InvitationProjection.Project(history.Events), command.PersonId, command.Email).Map(() => invited))
            .Bind(_ => eventStore.Append(
                [new TaggedEvent(invited, InvitationProjection.TagsOf(invited.InvitationId, command.Actor, fingerprinter.Fingerprint(command.Email)))],
                new AppendCondition(boundary, history.LastPosition),
                cancellationToken))
            .Map(() => InvitationProjection.From(invited));
    }

    private static Result<Person> FindRelative(GenealogyState state, Guid personId) =>
        !state.People.TryGetValue(personId, out var person) ? InvitationErrors.PersonNotFound
            : state.CanHoldAccount(person) ? person
            : InvitationErrors.NotALivingPerson;
}
