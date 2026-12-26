using Genealogie.Domain.Accounts;

namespace Genealogie.Application.Accounts.RequestLogin;

public sealed record RequestLoginCommand(EmailAddress Email);
