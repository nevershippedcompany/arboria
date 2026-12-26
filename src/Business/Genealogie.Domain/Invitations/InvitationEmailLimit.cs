using Genealogie.Domain.Results;

namespace Genealogie.Domain.Invitations;

/// <summary>
/// How many invitations an account can have emailed. Registration is open, so without a limit anyone could make the
/// application write to strangers.
/// </summary>
public static class InvitationEmailLimit
{
    public const int EmailsPerPeriod = 10;

    public static readonly TimeSpan Period = TimeSpan.FromDays(1);

    /// <summary>Counts the emails the account asked for, for any invitation, withdrawn ones included.</summary>
    public static Result Ensure(IEnumerable<IDomainEvent> emailHistory, DateTimeOffset now) =>
        emailHistory.OfType<InvitationEmailRequested>().Count(request => request.OccurredAt > now - Period) < EmailsPerPeriod
            ? Result.Ok()
            : InvitationErrors.TooManyEmails;
}
