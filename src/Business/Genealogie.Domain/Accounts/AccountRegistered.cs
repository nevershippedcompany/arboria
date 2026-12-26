namespace Genealogie.Domain.Accounts;

/// <summary>A person proved they own an email address and opened an account with it.</summary>
public sealed record AccountRegistered(
    AccountId AccountId,
    EmailAddress Email,
    AccountName Name,
    DateTimeOffset OccurredAt) : IPersonalDataEvent
{
    public AccountId DataSubject => AccountId;
}
