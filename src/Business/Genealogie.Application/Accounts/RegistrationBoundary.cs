using Genealogie.Application.EventSourcing;
using Genealogie.Domain.Accounts;

namespace Genealogie.Application.Accounts;

/// <summary>The events the uniqueness of an email address depends on: the registrations made with it.</summary>
public static class RegistrationBoundary
{
    public static EventQuery Of(Tag emailAddress) => EventQuery.For<AccountRegistered>(emailAddress);
}
