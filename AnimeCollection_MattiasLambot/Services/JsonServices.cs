using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading.Tasks;
using AnimeCollection.Models;

namespace AnimeCollection.Services;

/// <summary>
/// JSON sur serveur distant. Chaque utilisateur a son propre fichier : Collection_{username}.json
/// </summary>
public class JsonServices
{
    private static readonly HttpClient HttpClient = new(new HttpClientHandler
    {
        ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true
    });

    private const string BaseUrl = "http://185.157.245.38:8080/json";

    /// <summary>Charge la collection d'un utilisateur specifique.</summary>
    public async Task<List<AnimeCharacter>> GetAnimeCharactersAsync(string username)
    {
        var fileName = $"Collection_{username}.json";
        var url = $"{BaseUrl}?FileName={fileName}";

        using var response = await HttpClient.GetAsync(url);
        if (!response.IsSuccessStatusCode) return new List<AnimeCharacter>();

        await using var contentStream = await response.Content.ReadAsStreamAsync();
        return await JsonSerializer.DeserializeAsync<List<AnimeCharacter>>(contentStream)
               ?? new List<AnimeCharacter>();
    }

    /// <summary>Sauvegarde la collection d'un utilisateur specifique.</summary>
    public async Task SetAnimeCharactersAsync(string username, List<AnimeCharacter> characters)
    {
        var fileName = $"Collection_{username}.json";

        using var memoryStream = new MemoryStream();
        await JsonSerializer.SerializeAsync(memoryStream, characters);
        memoryStream.Position = 0;

        var fileContent = new StreamContent(memoryStream)
        {
            Headers = { ContentType = new MediaTypeHeaderValue("application/json") }
        };

        var content = new MultipartFormDataContent
        {
            { fileContent, "file", fileName }
        };

        using var response = await HttpClient.PostAsync(BaseUrl, content);
    }
}
