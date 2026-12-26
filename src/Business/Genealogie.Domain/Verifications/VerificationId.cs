namespace Genealogie.Domain.Verifications;

/// <summary>Identifies a pending verification. It is handed to the person, so it must not be guessable.</summary>
public sealed record VerificationId(Guid Value)
{
    public override string ToString() => Value.ToString();
}
