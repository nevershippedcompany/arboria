using FluentAssertions;

namespace Genealogie.Domain.Tests;

public sealed class DomainEventTests
{
    [Fact]
    public void Every_event_holds_its_own_creation_date_rather_than_deriving_it_from_another_date() =>
        EventsDeriving<IDomainEvent>(nameof(IDomainEvent.OccurredAt)).Should().BeEmpty();

    [Fact]
    public void Every_user_initiated_event_holds_who_initiated_it_rather_than_deriving_it_from_another_field() =>
        EventsDeriving<IUserInitiatedEvent>(nameof(IUserInitiatedEvent.InitiatedBy)).Should().BeEmpty();

    // A property without setter is computed from other fields and never stored, so its value could not be trusted.
    private static IEnumerable<string> EventsDeriving<TEvent>(string property) =>
        typeof(IDomainEvent).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(TEvent)))
            .Where(type => !type.GetProperty(property)!.CanWrite)
            .Select(type => type.Name);
}
