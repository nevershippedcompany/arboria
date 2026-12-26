using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Accounts;

namespace Genealogie.Application.Genealogy;

public static class GenealogyTags
{
    /// <summary>The tree an event belongs to. Each account has its own, named after its holder.</summary>
    public static Tag TreeOf(AccountId owner) => new("tree", owner.ToString());
}
