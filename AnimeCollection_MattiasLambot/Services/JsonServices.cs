using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AnimeCollection.Models;

namespace AnimeCollection.Services;

// import export Json serveur distant
public class JsonServices
{
    private const string BaseUrl = "http://185.157.245.38:8080/json";
    private const int RequestTimeoutSeconds = 8;

    private static readonly HttpClient Http = BuildHttpClient();

    // client HTTP avec certificat auto-signe accepte
    private static HttpClient BuildHttpClient()
    {
        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true
        };
        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(RequestTimeoutSeconds)
        };
        return client;
    }

    public sealed class LoadResult
    {
        public List<AnimeCharacter> Characters { get; init; } = new();
        public bool ServerReachable { get; init; }
        public bool FileExists { get; init; }
        public bool DataCorrupted { get; init; }
        public string? ErrorMessage { get; init; }
    }

    public async Task<LoadResult> LoadAsync(string username, CancellationToken cancellationToken = default)
    {
        var url = BuildUrl(username);

        HttpResponseMessage response;
        try
        {
            response = await Http.GetAsync(url, cancellationToken);
        }
        catch (TaskCanceledException)
        {
            return new LoadResult { ErrorMessage = "Delai depasse en contactant le serveur" };
        }
        catch (HttpRequestException ex)
        {
            return new LoadResult { ErrorMessage = $"Serveur injoignable : {ex.Message}" };
        }

        using (response)
        {
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return new LoadResult { ServerReachable = true, FileExists = false };

            if (!response.IsSuccessStatusCode)
            {
                return new LoadResult
                {
                    ServerReachable = true,
                    ErrorMessage = $"Reponse HTTP {(int)response.StatusCode} du serveur"
                };
            }

            string raw;
            try
            {
                raw = await response.Content.ReadAsStringAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                return new LoadResult
                {
                    ServerReachable = true,
                    FileExists = true,
                    ErrorMessage = $"Lecture impossible : {ex.Message}"
                };
            }

            raw = StripUtf8Bom(raw).Trim(); // JsonSerializer

            if (string.IsNullOrWhiteSpace(raw))
                return new LoadResult { ServerReachable = true, FileExists = true };

            try
            {
                var list = JsonSerializer.Deserialize<List<AnimeCharacter>>(raw)
                           ?? new List<AnimeCharacter>();
                return new LoadResult
                {
                    ServerReachable = true,
                    FileExists = true,
                    Characters = list
                };
            }
            catch (JsonException ex)
            {
                return new LoadResult
                {
                    ServerReachable = true,
                    FileExists = true,
                    DataCorrupted = true,
                    ErrorMessage = $"JSON corrompu : {ex.Message}"
                };
            }
        }
    }

    public sealed class SaveResult
    {
        public bool Success { get; init; }
        public string? ErrorMessage { get; init; }
    }

    public async Task<SaveResult> SaveAsync(
        string username,
        List<AnimeCharacter> characters,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var fileName = BuildFileName(username);
            var json = JsonSerializer.Serialize(characters);
            var bytes = Encoding.UTF8.GetBytes(json);

            using var memory = new MemoryStream(bytes);
            var part = new StreamContent(memory)
            {
                Headers = { ContentType = new MediaTypeHeaderValue("application/json") }
            };

            using var multipart = new MultipartFormDataContent
            {
                { part, "file", fileName }
            };

            using var response = await Http.PostAsync(BaseUrl, multipart, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return new SaveResult
                {
                    ErrorMessage = $"Reponse HTTP {(int)response.StatusCode} du serveur"
                };
            }

            return new SaveResult { Success = true };
        }
        catch (TaskCanceledException)
        {
            return new SaveResult { ErrorMessage = "Delai depasse en sauvegardant" };
        }
        catch (HttpRequestException ex)
        {
            return new SaveResult { ErrorMessage = $"Serveur injoignable : {ex.Message}" };
        }
        catch (Exception ex)
        {
            return new SaveResult { ErrorMessage = ex.Message };
        }
    }

    private static string BuildFileName(string username) => $"Collection_{username}.json";
    private static string BuildUrl(string username) => $"{BaseUrl}?FileName={BuildFileName(username)}";

    // suppression du BOM UTF-8 pour eviter erreur JsonSerializer
    private static string StripUtf8Bom(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        if (text[0] == '\uFEFF') return text.Substring(1);
        return text;
    }
}
