namespace Genealogie.Domain.Accounts;

public sealed record AccountId(Guid Value)
{
    public override string ToString() => Value.ToString();
}
