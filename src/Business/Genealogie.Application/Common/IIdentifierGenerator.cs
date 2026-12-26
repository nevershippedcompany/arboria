namespace Genealogie.Application.Common;

public interface IIdentifierGenerator
{
    /// <returns>A new identifier that cannot be guessed from previous ones.</returns>
    Guid NewIdentifier();
}
