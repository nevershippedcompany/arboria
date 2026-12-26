using Genealogie.Domain.Genealogy;

namespace Genealogie.Application.Genealogy;

/// <summary>A French commune of today, with the point at its centre when it is known.</summary>
public sealed record Commune(string Name, string Within, string OfficialCode, IReadOnlyList<string> PostalCodes,
    double? Latitude, double? Longitude)
{
    public Place ToPlace(Guid id)
    {
        var isLocated = Latitude is not null && Longitude is not null;
        return new Place(id, Name, "commune", Within, OfficialCode, Latitude, Longitude, isLocated ? "commune" : null);
    }
}

/// <summary>The official list of the communes of France.</summary>
public interface ICommuneDirectory
{
    /// <summary>The communes with this postal code, or whose name is close to the text, the most populated first.</summary>
    Task<IReadOnlyList<Commune>> Search(string nameOrPostalCode, CancellationToken cancellationToken);
}

public sealed record SearchCommunesQuery(string Text);

/// <summary>Someone looks for a commune, by its name or its postal code, to say where a fact happened.</summary>
public sealed class SearchCommunes(ICommuneDirectory directory)
{
    private const int MinimumLength = 2;
    private const int MaximumLength = 100;

    public async Task<IReadOnlyList<Commune>> Execute(SearchCommunesQuery query, CancellationToken cancellationToken)
    {
        var text = query.Text.Trim();
        return text.Length is >= MinimumLength and <= MaximumLength ? await directory.Search(text, cancellationToken) : [];
    }
}
