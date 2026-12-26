namespace Genealogie.Application.EventSourcing;

/// <summary>A subject an event is about. Tags reference subjects by identifier, never by personal data.</summary>
public sealed record Tag(string Key, string Value)
{
    public override string ToString() => $"{Key}:{Value}";
}
