using Genealogie.Domain.Verifications;

namespace Genealogie.Application.Verifications;

public interface IOneTimeCodeGenerator
{
    OneTimeCode Generate();
}
