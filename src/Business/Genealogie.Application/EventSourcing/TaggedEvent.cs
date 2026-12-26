using Genealogie.Domain;

namespace Genealogie.Application.EventSourcing;

public sealed record TaggedEvent(IDomainEvent Event, IReadOnlyCollection<Tag> Tags);
