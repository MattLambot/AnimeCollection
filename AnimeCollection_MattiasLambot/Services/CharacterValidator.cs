using System;
using System.Collections.Generic;
using System.Linq;
using AnimeCollection.Models;

namespace AnimeCollection.Services;

// Validation des personnages depuis CSV
public static class CharacterValidator
{
    //groupes du ComboBox dans AddCharacterViewModel
    private static readonly HashSet<string> AllowedGroups = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shonen", "Seinen", "Shojo", "Isekai", "Mecha", "Autre"
    };

    private const int MinRating = 1;
    private const int MaxRating = 5;
    private const int MaxNameLength = 100;
    private const int MaxAnimeNameLength = 100;
    private const int MaxDescriptionLength = 1000;
    private const int MaxImageUrlLength = 500;

    public sealed class ValidationResult
    {
        public bool IsValid { get; init; }

        public string? Reason { get; init; }
    }

    public static ValidationResult Validate(AnimeCharacter c)
    {
        if (string.IsNullOrWhiteSpace(c.Name))
            return Invalid("nom manquant");

        if (c.Name.Length > MaxNameLength)
            return Invalid($"nom trop long ({c.Name.Length} caracteres)");

        if (string.IsNullOrWhiteSpace(c.AnimeName))
            return Invalid("nom de l'anime manquant");

        if (c.AnimeName.Length > MaxAnimeNameLength)
            return Invalid($"nom d'anime trop long ({c.AnimeName.Length} caracteres)");

        if (c.Rating < MinRating || c.Rating > MaxRating)
            return Invalid($"note {c.Rating} hors plage [{MinRating};{MaxRating}]");

        if (string.IsNullOrWhiteSpace(c.Group))
            return Invalid("groupe manquant");

        if (!AllowedGroups.Contains(c.Group))
            return Invalid($"groupe '{c.Group}' inconnu");

        //doit etre http/https ou chemin local
        if (!string.IsNullOrWhiteSpace(c.ImageUrl))
        {
            if (c.ImageUrl.Length > MaxImageUrlLength)
                return Invalid($"URL d'image trop longue ({c.ImageUrl.Length} caracteres)");

            if (!LooksLikeImagePath(c.ImageUrl))
                return Invalid($"URL d'image invalide : '{Truncate(c.ImageUrl, 40)}'");
        }

        if (!string.IsNullOrWhiteSpace(c.Description) && c.Description.Length > MaxDescriptionLength)
            return Invalid($"description trop longue ({c.Description.Length} caracteres)");

        c.Name = c.Name.Trim();
        c.AnimeName = c.AnimeName.Trim();
        c.Description = c.Description?.Trim() ?? string.Empty;
        c.ImageUrl = c.ImageUrl?.Trim() ?? string.Empty;

        //transform group to match shonen = Shonen
        c.Group = AllowedGroups.First(g => g.Equals(c.Group, StringComparison.OrdinalIgnoreCase));

        return new ValidationResult { IsValid = true };
    }

    public static IReadOnlyCollection<string> GetAllowedGroups() => AllowedGroups;

    private static bool LooksLikeImagePath(string url)
    {
        var u = url.Trim();
        if (u.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return true;
        if (u.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return true;

        if (!u.Contains('\\') && !u.Contains('/')) return false;

        var forbidden = new[] { '<', '>', '"', '|', '?', '*' };
        return !u.Any(ch => forbidden.Contains(ch));
    }

    private static string Truncate(string s, int max) =>
        s.Length <= max ? s : s.Substring(0, max) + "...";

    private static ValidationResult Invalid(string reason) =>
        new() { IsValid = false, Reason = reason };
}
