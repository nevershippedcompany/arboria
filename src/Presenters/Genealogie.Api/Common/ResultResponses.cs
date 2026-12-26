using Genealogie.Api.Authentication;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Identification;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Results;
using Genealogie.Domain.Sharing;
using Genealogie.Domain.Verifications;

namespace Genealogie.Api.Common;

/// <summary>Turns the result of a use case into a response. The client relies on the <c>code</c> extension of a problem.</summary>
public static class ResultResponses
{
    private static readonly Dictionary<Error, int> StatusByError = new()
    {
        [TransferErrors.Size] = StatusCodes.Status413PayloadTooLarge,
        [TransferErrors.Storage] = StatusCodes.Status413PayloadTooLarge,
        [TransferErrors.Missing] = StatusCodes.Status404NotFound,
        [TransferErrors.Used] = StatusCodes.Status409Conflict,
        [GenealogyErrors.MissingDocument] = StatusCodes.Status404NotFound,
        [ShareLinkErrors.NotFound] = StatusCodes.Status404NotFound,
        [IdentificationErrors.PersonNotFound] = StatusCodes.Status404NotFound,
        [IdentificationErrors.TreeAlreadyStarted] = StatusCodes.Status409Conflict,
        [InvitationErrors.NotFound] = StatusCodes.Status404NotFound,
        [InvitationErrors.PersonNotFound] = StatusCodes.Status404NotFound,
        [InvitationErrors.PersonAlreadyInvited] = StatusCodes.Status409Conflict,
        [InvitationErrors.AlreadyAccepted] = StatusCodes.Status409Conflict,
        [InvitationErrors.EmailUnavailable] = StatusCodes.Status409Conflict,
        [InvitationErrors.TooManyEmails] = StatusCodes.Status409Conflict,
        [InvitationErrors.AddressAlreadyInvited] = StatusCodes.Status409Conflict,
        [SessionErrors.Ended] = StatusCodes.Status401Unauthorized,
        [AccountErrors.NotFound] = StatusCodes.Status404NotFound,
        [VerificationErrors.NotFound] = StatusCodes.Status404NotFound,
        [AccountErrors.EmailAlreadyRegistered] = StatusCodes.Status409Conflict,
        [EventStoreErrors.ConcurrentChange] = StatusCodes.Status409Conflict,
    };

    public static async Task<IResult> Respond<T>(this Task<Result<T>> result, Func<T, IResult> onSuccess) =>
        (await result).Match(onSuccess, ToProblem);

    public static async Task<IResult> Respond(this Task<Result> result, Func<IResult> onSuccess) =>
        (await result).Match(onSuccess, ToProblem);

    public static IResult ToProblem(this Error error) => Problem(error, new() { ["code"] = error.Code });


    private static IResult Problem(Error error, Dictionary<string, object?> extensions) =>
        Results.Problem(
            title: error.Message,
            statusCode: StatusByError.GetValueOrDefault(error, StatusCodes.Status400BadRequest),
            extensions: extensions);
}
