namespace Genealogie.Domain.Accounts;

public sealed record Account(AccountId Id, EmailAddress Email, AccountName Name);
