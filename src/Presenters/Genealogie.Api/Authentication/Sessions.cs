using Genealogie.Application.Common;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;

namespace Genealogie.Api.Authentication;

public sealed record RenewedSession(AccountId AccountId, SessionKey Key);

/// <summary>
/// Opens, renews and closes the sessions that keep account holders logged in to the API. How a person proves who they
/// are belongs to the presenter: the business only ever receives the account acting.
/// </summary>
public sealed class Sessions(FileSessionStore store, IClock clock)
{
    /// <summary>Opens a session for a resource a client was authorized for, such as the MCP server, or for the API itself.</summary>
    public async Task<SessionKey> Open(AccountId accountId, Maybe<string> resource, CancellationToken cancellationToken)
    {
        var key = SessionKey.New(new SessionId(Guid.NewGuid()));
        await store.Add(Session.Open(accountId, key, clock.Now, resource), cancellationToken);
        return key;
    }

    /// <summary>Swaps the key of the session for the next one, which alone renews it from now on.</summary>
    public Task<Result<RenewedSession>> Renew(SessionKey presented, Maybe<string> resource, CancellationToken cancellationToken)
    {
        var next = SessionKey.New(presented.SessionId);

        return store.Find(presented.SessionId, cancellationToken)
            .ToResult(SessionErrors.Ended)
            .Bind(session => session.Renew(presented, resource, next, clock.Now)
                .Bind(async renewed => await store.Replace(session, renewed, cancellationToken)
                    ? Result.Ok(new RenewedSession(renewed.AccountId, next))
                    : SessionErrors.Ended));
    }

    public Task<Result> Close(SessionKey presented, CancellationToken cancellationToken) =>
        store.Find(presented.SessionId, cancellationToken)
            .ToResult(SessionErrors.Ended)
            .Bind(session => session.Close(presented, clock.Now).Map(() => session))
            .Then(session => store.Remove(session.Id, cancellationToken))
            .ToResult();
}
