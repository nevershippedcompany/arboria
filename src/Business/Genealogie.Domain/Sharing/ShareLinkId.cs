namespace Genealogie.Domain.Sharing;

public sealed record ShareLinkId(Guid Value)
{
    public override string ToString() => Value.ToString();
}
