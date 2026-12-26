using System.Net.Http.Json;
using Genealogie.Application.Genealogy;

namespace Genealogie.Infrastructure.Genealogy;

/// <summary>
/// The directory of communes the French administration publishes (geo.api.gouv.fr). It only receives the text searched:
/// neither the account nor the address of whoever searches.
/// </summary>
public sealed class GeoApiCommuneDirectory(HttpClient http) : ICommuneDirectory
{
    private const string Endpoint = "https://geo.api.gouv.fr/communes?fields=nom,code,codesPostaux,centre,departement,population";
    private const int PostalCodeLength = 5;
    private const int MaximumNamesakes = 20;

    public async Task<IReadOnlyList<Commune>> Search(string nameOrPostalCode, CancellationToken cancellationToken)
    {
        var isNumber = nameOrPostalCode.All(char.IsAsciiDigit);
        if (isNumber && nameOrPostalCode.Length != PostalCodeLength)
        {
            return [];
        }

        // A postal code may cover dozens of communes, all worth showing; a name gets its closest matches.
        var criterion = isNumber
            ? $"codePostal={nameOrPostalCode}"
            : $"nom={Uri.EscapeDataString(nameOrPostalCode)}&boost=population&limit={MaximumNamesakes}";
        var found = await http.GetFromJsonAsync<Entry[]>($"{Endpoint}&{criterion}", cancellationToken) ?? [];
        return [.. (isNumber ? found.OrderByDescending(entry => entry.Population) : found.AsEnumerable()).Select(ToCommune)];
    }

    private static Commune ToCommune(Entry entry)
    {
        // A GeoJSON point gives the longitude first.
        var point = entry.Centre?.Coordinates is [var longitude, var latitude] ? (latitude, longitude) : ((double, double)?)null;
        var within = entry.Departement is { } department ? $"{department.Nom}, France" : "France";
        return new Commune(entry.Nom, within, entry.Code, entry.CodesPostaux ?? [], point?.Item1, point?.Item2);
    }

    private sealed record Entry(string Nom, string Code, string[]? CodesPostaux, Point? Centre, Department? Departement, int Population);

    private sealed record Point(double[] Coordinates);

    private sealed record Department(string Nom);
}
