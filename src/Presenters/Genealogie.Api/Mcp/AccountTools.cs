using System.ComponentModel;
using Genealogie.Api.Authentication;
using Genealogie.Application.Accounts.GetAccount;
using Genealogie.Application.Identification.GetIdentification;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Results;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Genealogie.Api.Mcp;

/// <summary>
/// What an assistant such as Claude or ChatGPT can do with the account of the person who authorized it.
/// Each tool calls the use cases on behalf of the holder of the access token; a business failure is told to the
/// assistant. This is where the tools of the application's own bounded contexts go, next to <c>whoami</c>.
/// </summary>
[McpServerToolType]
public static class AccountTools
{
    [McpServerTool(Name = "whoami", Title = "Read the connected account", ReadOnly = true, OpenWorld = false)]
    [Description("Tells which account the assistant is connected to, with the name and the email address of its holder, " +
        "and as person which record of the tree the holder says they are: its ID for read_person, or null when they have not said.")]
    public static async Task<McpAccount> WhoAmI(
        RequestContext<CallToolRequestParams> context,
        GetAccount getAccount,
        GetIdentification getIdentification,
        CancellationToken cancellationToken)
    {
        var account = (await getAccount.Execute(new GetAccountQuery(Holder(context)), cancellationToken)).OrFail();
        var person = await getIdentification.Execute(new GetIdentificationQuery(Holder(context)), cancellationToken);
        return new McpAccount(account.Id.Value, account.Email.Value, account.Name.Value,
            person is null ? null : new McpPerson(person.Id, person.Name));
    }

    private static AccountId Holder(RequestContext<CallToolRequestParams> context) => context.User!.AccountId();

    // An McpException is the failure whose message reaches the assistant, which can then correct its call.
    private static T OrFail<T>(this Result<T> result) => result.Match(value => value, error => throw new McpException(error.Message));
}
