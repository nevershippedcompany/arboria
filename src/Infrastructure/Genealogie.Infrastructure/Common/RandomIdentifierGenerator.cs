using Genealogie.Application.Common;

namespace Genealogie.Infrastructure.Common;

public sealed class RandomIdentifierGenerator : IIdentifierGenerator
{
    // Version 4 GUIDs come from a cryptographically secure generator, so they cannot be guessed.
    public Guid NewIdentifier() => Guid.NewGuid();
}
