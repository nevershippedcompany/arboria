using System.Globalization;
using System.Security.Cryptography;
using Genealogie.Application.Verifications;
using Genealogie.Domain.Verifications;

namespace Genealogie.Infrastructure.Verifications;

public sealed class RandomOneTimeCodeGenerator : IOneTimeCodeGenerator
{
    private static readonly int Upper = (int)Math.Pow(10, OneTimeCode.Length);

    public OneTimeCode Generate()
    {
        var digits = RandomNumberGenerator.GetInt32(Upper).ToString($"D{OneTimeCode.Length}", CultureInfo.InvariantCulture);

        return OneTimeCode.Create(digits).Match(
            code => code,
            error => throw new InvalidOperationException($"Generated an invalid one-time code: {error.Message}"));
    }
}
