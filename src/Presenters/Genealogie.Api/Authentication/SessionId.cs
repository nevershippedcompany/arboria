namespace Genealogie.Api.Authentication;

public sealed record SessionId(Guid Value)
{
    public override string ToString() => Value.ToString();
}
