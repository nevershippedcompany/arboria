using System.Security.Claims;
using Genealogie.Api.Authentication;
using Genealogie.Api.Common;
using Genealogie.Application.Accounts.CompleteLogin;
using Genealogie.Application.Accounts.CompleteRegistration;
using Genealogie.Application.Accounts.GetAccount;
using Genealogie.Application.Accounts.RequestLogin;
using Genealogie.Application.Accounts.RequestRegistration;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;
using Genealogie.Domain.Verifications;

namespace Genealogie.Api.Accounts;

public static class AccountEndpoints
{
    public const string OneTimeCodeRateLimit = "one-time-code";

    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api");

        var oneTimeCode = api.MapGroup(string.Empty).RequireRateLimiting(OneTimeCodeRateLimit);
        oneTimeCode.MapPost("/registrations", RequestRegistration);
        oneTimeCode.MapPost("/registrations/{verificationId:guid}/confirmation", CompleteRegistration);
        oneTimeCode.MapPost("/logins", RequestLogin);
        oneTimeCode.MapPost("/logins/{verificationId:guid}/confirmation", CompleteLogin);

        // A session key is too long to be guessed, so renewing needs no rate limit.
        api.MapPost("/sessions/renewal", RenewSession);
        api.MapPost("/sessions/closure", CloseSession);

        api.MapGet("/accounts/me", GetCurrentAccount).RequireAuthorization();

        return endpoints;
    }

    private static Task<IResult> RequestRegistration(
        RegistrationRequest request,
        RequestRegistration useCase,
        CancellationToken cancellationToken) =>
        EmailAddress.Create(request.Email)
            .Bind(email => RegistrationOf(email, request))
            .Bind(command => useCase.Execute(command, cancellationToken))
            .Respond(Accepted);

    private static Result<RequestRegistrationCommand> RegistrationOf(EmailAddress email, RegistrationRequest request) =>
        (request is { GivenName: null, Surname: null }
            ? AccountName.Create(request.Name)
            : AccountName.Create(request.GivenName, request.Surname))
        .Map(name => new RequestRegistrationCommand(email, name));

    private static Task<IResult> CompleteRegistration(
        Guid verificationId,
        CodeConfirmationRequest request,
        CompleteRegistration useCase,
        Sessions sessions,
        AccessTokenIssuer tokens,
        CancellationToken cancellationToken) =>
        OneTimeCode.Create(request.Code)
            .Map(code => new CompleteRegistrationCommand(new VerificationId(verificationId), code))
            .Bind(command => useCase.Execute(command, cancellationToken))
            .Map(account => OpenSession(account, sessions, cancellationToken))
            .Respond(opened => Session(opened.Account, opened.Key, tokens));

    private static Task<IResult> RequestLogin(
        LoginRequest request,
        RequestLogin useCase,
        CancellationToken cancellationToken) =>
        EmailAddress.Create(request.Email)
            .Map(email => new RequestLoginCommand(email))
            .Bind(command => useCase.Execute(command, cancellationToken))
            .Respond(Accepted);

    private static Task<IResult> CompleteLogin(
        Guid verificationId,
        CodeConfirmationRequest request,
        CompleteLogin useCase,
        Sessions sessions,
        AccessTokenIssuer tokens,
        CancellationToken cancellationToken) =>
        OneTimeCode.Create(request.Code)
            .Map(code => new CompleteLoginCommand(new VerificationId(verificationId), code))
            .Bind(command => useCase.Execute(command, cancellationToken))
            .Map(account => OpenSession(account, sessions, cancellationToken))
            .Respond(opened => Session(opened.Account, opened.Key, tokens));

    private static Task<IResult> RenewSession(
        SessionKeyRequest request,
        Sessions sessions,
        GetAccount getAccount,
        AccessTokenIssuer tokens,
        CancellationToken cancellationToken) =>
        SessionKey.Create(request.SessionKey)
            .Bind(key => sessions.Renew(key, Maybe<string>.None, cancellationToken))
            .Bind(renewed => getAccount.Execute(new GetAccountQuery(renewed.AccountId), cancellationToken)
                .Map(account => (Account: account, renewed.Key)))
            .Respond(opened => Session(opened.Account, opened.Key, tokens));

    private static Task<IResult> CloseSession(
        SessionKeyRequest request,
        Sessions sessions,
        CancellationToken cancellationToken) =>
        SessionKey.Create(request.SessionKey)
            .Bind(key => sessions.Close(key, cancellationToken))
            .Respond(Results.NoContent);

    private static Task<IResult> GetCurrentAccount(
        ClaimsPrincipal user,
        GetAccount useCase,
        CancellationToken cancellationToken) =>
        useCase.Execute(new GetAccountQuery(user.AccountId()), cancellationToken)
            .Respond(account => Results.Ok(ToResponse(account)));

    private static IResult Accepted(VerificationId id) => Results.Accepted(value: new VerificationResponse(id.Value));

    private static async Task<(Account Account, SessionKey Key)> OpenSession(
        Account account,
        Sessions sessions,
        CancellationToken cancellationToken) =>
        (account, await sessions.Open(account.Id, Maybe<string>.None, cancellationToken));

    private static IResult Session(Account account, SessionKey key, AccessTokenIssuer tokens)
    {
        var token = tokens.Issue(account, Maybe<string>.None);
        return Results.Ok(new SessionResponse(token.Token, token.ExpiresAt, key.Value, ToResponse(account)));
    }

    private static AccountResponse ToResponse(Account account) =>
        new(account.Id.Value, account.Email.Value, account.Name.Value, account.Name.Parts?.GivenName, account.Name.Parts?.Surname);
}
