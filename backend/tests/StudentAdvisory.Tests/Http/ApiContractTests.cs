using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Http;

/// <summary>
/// API sözleşmesi (OpenAPI) ile frontend'in kullandığı kopyası aynı olmalı. Backend'de bir istek/yanıt modeli
/// değişip frontend'deki kopya güncellenmezse bu test kırmızı olur; frontend tipleri bu kopyadan üretilir.
/// Güncellemek için: UPDATE_API_CONTRACT=1 dotnet test --filter ApiContractTests, ardından frontend'de npm run api:types
/// </summary>
[Collection(ApiTestGroup.Name)]
public class ApiContractTests(ApiFactory factory)
{
    private const string UpdateVariable = "UPDATE_API_CONTRACT";

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        // Türkçe karakterler ö gibi kaçış dizisi yerine okunur biçimde yazılsın
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    [Fact]
    public async Task OpenApiDocument_MatchesFrontendCopy()
    {
        await using var withDocs = factory.WithWebHostBuilder(builder => builder.UseSetting("Api:EnableDocs", "true"));
        using var client = withDocs.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/openapi/v1.json", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var actual = Normalize(await response.Content.ReadAsStringAsync());

        var path = FrontendContractPath();
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            await File.WriteAllTextAsync(path, actual);
            return;
        }

        Assert.True(File.Exists(path), $"Sözleşme dosyası bulunamadı: {path}");
        var expected = Normalize(await File.ReadAllTextAsync(path));
        Assert.True(
            expected == actual,
            $"API sözleşmesi değişti ama frontend'deki kopyası ({path}) güncellenmedi. " +
            $"Güncellemek için: {UpdateVariable}=1 dotnet test --filter ApiContractTests, ardından frontend'de npm run api:types");
    }

    private static string Normalize(string json) =>
        JsonNode.Parse(json)!.ToJsonString(WriteOptions).ReplaceLineEndings("\n") + "\n";

    private static string FrontendContractPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "frontend", "src")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory.FullName, "frontend", "src", "api", "openapi.json");
    }
}
