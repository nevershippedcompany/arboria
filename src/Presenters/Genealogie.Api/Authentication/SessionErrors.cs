using Genealogie.Domain.Results;

namespace Genealogie.Api.Authentication;

public static class SessionErrors
{
    public static readonly Error Ended = new("session.ended", "The session has ended. Log in again.");
}
