using Genealogie.Domain.Results;

namespace Genealogie.Domain.Accounts;

/// <summary>The rule that an email address opens at most one account.</summary>
public static class AccountRegistration
{
    /// <param name="emailHistory">The past events concerning the email address being registered.</param>
    public static Result EnsureEmailIsAvailable(IEnumerable<IDomainEvent> emailHistory) =>
        emailHistory.OfType<AccountRegistered>().Any()
            ? AccountErrors.EmailAlreadyRegistered
            : Result.Ok();

    public static Result<AccountRegistered> Register(
        IEnumerable<IDomainEvent> emailHistory,
        AccountId accountId,
        EmailAddress email,
        AccountName name,
        DateTimeOffset occurredAt) =>
        EnsureEmailIsAvailable(emailHistory)
            .Map(() => new AccountRegistered(accountId, email, name, occurredAt));
}
