using Genealogie.Domain.Accounts;

namespace Genealogie.Domain;

/// <summary>An event created on behalf of a signed-in user.</summary>
/// <remarks>
/// The account comes from the command, which the presenter fills from the authenticated identity: the business
/// layer never reads who is signed in by itself. An event created without anyone signed in, such as a
/// registration, is a plain <see cref="IDomainEvent"/>.
/// </remarks>
public interface IUserInitiatedEvent : IDomainEvent
{
    AccountId InitiatedBy { get; }
}
