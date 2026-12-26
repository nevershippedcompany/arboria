namespace Genealogie.Domain.Invitations;

public sealed record InvitationId(Guid Value)
{
    public override string ToString() => Value.ToString();
}
