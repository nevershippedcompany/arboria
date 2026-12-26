using Genealogie.Domain.Results;

namespace Genealogie.Domain.Accounts;

/// <summary>
/// The given name and the surname an account holder goes by. The surname is the one in use, which may not be the one
/// at birth. Accounts opened before it was asked have none.
/// </summary>
public sealed record NameParts
{
    private NameParts(string givenName, string surname) => (GivenName, Surname) = (givenName, surname);

    public string GivenName { get; }
    public string Surname { get; }

    public static Result<NameParts> Create(string? givenName, string? surname)
    {
        var name = new NameParts(givenName?.Trim() ?? "", surname?.Trim() ?? "");
        return name.GivenName.Length == 0 || name.Surname.Length == 0
            ? AccountErrors.InvalidName
            : AccountName.Create(name.ToString()).Map(_ => name);
    }

    public override string ToString() => $"{GivenName} {Surname}";
}
