using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using AnimeCollection.Models;

namespace AnimeCollection.Services;

// Import/export CSV avec gestion de l'excel
public class CsvServices
{
    private const char Separator = ';';

    private readonly TopLevel _topLevel;
    private static readonly PropertyInfo[] CharacterProperties =
        typeof(AnimeCharacter).GetProperties();

    public CsvServices(TopLevel topLevel)
    {
        _topLevel = topLevel;
    }

    public sealed class ImportResult
    {
        public List<AnimeCharacter> Characters { get; init; } = new();
        public bool Cancelled { get; init; }
        public int InvalidRows { get; init; }
        public string? ErrorMessage { get; init; }

        public List<string> RejectionReasons { get; init; } = new();
    }

    public async Task<ImportResult> LoadAsync()
    {
        IReadOnlyList<IStorageFile> files;
        try
        {
            files = await _topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Selectionnez un fichier CSV",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("CSV") { Patterns = new[] { "*.csv" } }
                }
            });
        }
        catch (Exception ex)
        {
            return new ImportResult { ErrorMessage = $"Selection impossible : {ex.Message}" };
        }

        if (files.Count == 0) return new ImportResult { Cancelled = true };

        List<string> rawLines;
        try
        {
            await using var stream = await files[0].OpenReadAsync();
            // detectEncodingFromByteOrderMarks gerer les fichiers avec ou sans BOM
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            rawLines = new List<string>();
            string? line;
            while ((line = await reader.ReadLineAsync()) != null)
                rawLines.Add(line);
        }
        catch (Exception ex)
        {
            return new ImportResult { ErrorMessage = $"Lecture impossible : {ex.Message}" };
        }

        var lines = rawLines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        if (lines.Count < 2)
            return new ImportResult();

        var headers = lines[0].Split(Separator).Select(h => h.Trim()).ToArray();
        var headerMap = BuildHeaderMap(headers);

        var characters = new List<AnimeCharacter>();
        var invalidRows = 0;
        var rejectionReasons = new List<string>();
        const int maxReasonsToReport = 5;

        for (var i = 1; i < lines.Count; i++)
        {
            var values = lines[i].Split(Separator);
            var character = TryParseRow(values, headerMap);
            if (character is null)
            {
                invalidRows++;
                if (rejectionReasons.Count < maxReasonsToReport)
                    rejectionReasons.Add($"ligne {i + 1} : parsing impossible");
                continue;
            }

            var validation = CharacterValidator.Validate(character);
            if (!validation.IsValid)
            {
                invalidRows++;
                if (rejectionReasons.Count < maxReasonsToReport)
                    rejectionReasons.Add($"ligne {i + 1} : {validation.Reason}");
                continue;
            }

            characters.Add(character);
        }

        return new ImportResult
        {
            Characters = characters,
            InvalidRows = invalidRows,
            RejectionReasons = rejectionReasons
        };
    }

    // mapping colonne -> propriete independant de l'ordre des colonnes
    private static Dictionary<int, PropertyInfo> BuildHeaderMap(string[] headers)
    {
        var map = new Dictionary<int, PropertyInfo>();
        for (var col = 0; col < headers.Length; col++)
        {
            var name = headers[col];
            var match = CharacterProperties.FirstOrDefault(p =>
                p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (match is not null) map[col] = match;
        }
        return map;
    }

    private static AnimeCharacter? TryParseRow(string[] values, Dictionary<int, PropertyInfo> headerMap)
    {
        var character = new AnimeCharacter();
        var setAtLeastOne = false;

        foreach (var (col, property) in headerMap)
        {
            if (col >= values.Length) continue;
            var raw = values[col]?.Trim();
            if (string.IsNullOrEmpty(raw)) continue;

            try
            {
                if (property.Name == nameof(AnimeCharacter.ID))
                {
                    property.SetValue(character, NormalizeId(raw));
                }
                else if (property.PropertyType == typeof(int))
                {
                    if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
                        property.SetValue(character, n);
                }
                else if (property.PropertyType == typeof(bool))
                {
                    if (bool.TryParse(raw, out var b))
                        property.SetValue(character, b);
                    else if (raw == "1") property.SetValue(character, true);
                    else if (raw == "0") property.SetValue(character, false);
                }
                else if (property.PropertyType == typeof(string))
                {
                    property.SetValue(character, raw);
                }
                setAtLeastOne = true;
            }
            catch { }
        }

        return setAtLeastOne ? character : null;
    }

    public static string NormalizeId(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return string.Empty;

        var candidate = id.Trim().Replace(',', '.');

        if (decimal.TryParse(candidate, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
            return decimal.Truncate(d).ToString("F0", CultureInfo.InvariantCulture);

        return id.Trim();
    }

    public sealed class ExportResult
    {
        public bool Success { get; init; }
        public bool Cancelled { get; init; }
        public string? ErrorMessage { get; init; }
    }

    public async Task<ExportResult> SaveAsync(IEnumerable<AnimeCharacter> data, IReadOnlyList<string> selectedColumns)
    {
        if (selectedColumns.Count == 0)
            return new ExportResult { ErrorMessage = "Aucune colonne selectionnee" };

        var properties = CharacterProperties
            .Where(p => selectedColumns.Contains(p.Name))
            .ToList();

        var csv = new StringBuilder();
        csv.AppendLine(string.Join(Separator, properties.Select(p => p.Name)));

        foreach (var item in data)
        {
            var cells = properties.Select(p => FormatCell(p.GetValue(item)));
            csv.AppendLine(string.Join(Separator, cells));
        }

        IStorageFile? file;
        try
        {
            file = await _topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Enregistrer le fichier CSV",
                SuggestedFileName = "anime_collection.csv",
                DefaultExtension = "csv",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("CSV") { Patterns = new[] { "*.csv" } }
                }
            });
        }
        catch (Exception ex)
        {
            return new ExportResult { ErrorMessage = $"Enregistrement impossible : {ex.Message}" };
        }

        if (file is null) return new ExportResult { Cancelled = true };

        try
        {
            await using var stream = await file.OpenWriteAsync();
            using var writer = new StreamWriter(stream, new UTF8Encoding(true)); 
            await writer.WriteAsync(csv.ToString());
        }
        catch (Exception ex)
        {
            return new ExportResult { ErrorMessage = $"Ecriture impossible : {ex.Message}" };
        }

        return new ExportResult { Success = true };
    }

    // echappement CSV si la valeur contient le separateur ou des guillemets
    private static string FormatCell(object? value)
    {
        if (value is null) return string.Empty;
        var text = value.ToString() ?? string.Empty;
        if (text.Contains(Separator) || text.Contains('\n') || text.Contains('"'))
        {
            text = text.Replace("\"", "\"\"");
            return $"\"{text}\"";
        }
        return text;
    }
}
