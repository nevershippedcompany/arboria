using System.Net;
using FluentAssertions;
using Genealogie.Infrastructure.Genealogy;
using Genealogie.Infrastructure.Tests.Shared;

namespace Genealogie.Infrastructure.Tests.Genealogy;

public sealed class GeoApiCommuneDirectoryTests
{
    private const string Answer = """
        [{"nom":"Aubusson","code":"61011","codesPostaux":["61100"],"centre":{"type":"Point","coordinates":[-0.5534,48.7794]},"departement":{"code":"61","nom":"Orne"},"population":200},
         {"nom":"Flers","code":"61169","codesPostaux":["61100"],"centre":{"type":"Point","coordinates":[-0.5603,48.7389]},"departement":{"code":"61","nom":"Orne"},"population":14000},
         {"nom":"Sans-Centre","code":"61998","population":0}]
        """;

    [Fact]
    public async Task A_postal_code_gives_all_its_communes_the_most_populated_first()
    {
        var handler = new RecordingHttpHandler(answer: Answer);

        var found = await Search(handler, "61100");

        found.Select(commune => commune.Name).Should().Equal("Flers", "Aubusson", "Sans-Centre");
        found[0].Should().BeEquivalentTo(new { Within = "Orne, France", OfficialCode = "61169", Latitude = 48.7389, Longitude = -0.5603 });
        found[2].Latitude.Should().BeNull();
        handler.Request!.RequestUri!.Query.Should().Contain("codePostal=61100").And.NotContain("limit");
    }

    [Fact]
    public async Task A_name_keeps_the_order_of_the_directory_and_cannot_add_parameters()
    {
        var handler = new RecordingHttpHandler(answer: Answer);

        (await Search(handler, "flers&limit=1")).Select(commune => commune.Name).Should().StartWith("Aubusson");

        handler.Request!.RequestUri!.Query.Should().Contain("nom=flers%26limit%3D1&");
    }

    [Fact]
    public async Task An_unfinished_postal_code_is_not_sent()
    {
        var handler = new RecordingHttpHandler();

        (await Search(handler, "611")).Should().BeEmpty();

        handler.Request.Should().BeNull();
    }

    [Fact]
    public async Task An_unavailable_directory_is_a_technical_failure()
    {
        var searching = () => Search(new RecordingHttpHandler(HttpStatusCode.ServiceUnavailable), "flers");

        await searching.Should().ThrowAsync<HttpRequestException>();
    }

    private static async Task<IReadOnlyList<Application.Genealogy.Commune>> Search(RecordingHttpHandler handler, string text) =>
        await new GeoApiCommuneDirectory(new HttpClient(handler)).Search(text, CancellationToken.None);
}
