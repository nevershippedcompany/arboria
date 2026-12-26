using Genealogie.Application.Accounts;
using Genealogie.Application.EventSourcing;
using Genealogie.Domain;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Identification;

namespace Genealogie.Application.Identification;

/// <summary>Rebuilds who an account holder says they are from the events of their account.</summary>
public static class IdentificationProjection
{
    public static EventQuery HistoryOf(AccountId id) =>
        new([typeof(AccountIdentified), typeof(AccountIdentificationWithdrawn)], [AccountTags.Account(id)]);

    /// <summary>The person the holder last said they are, or <c>null</c>.</summary>
    public static Guid? Project(IReadOnlyList<IDomainEvent> history) => history is [.., AccountIdentified last] ? last.PersonId : null;
}
