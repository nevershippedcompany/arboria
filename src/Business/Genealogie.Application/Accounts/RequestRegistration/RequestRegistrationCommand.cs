using Genealogie.Domain.Accounts;

namespace Genealogie.Application.Accounts.RequestRegistration;

public sealed record RequestRegistrationCommand(EmailAddress Email, AccountName Name);
