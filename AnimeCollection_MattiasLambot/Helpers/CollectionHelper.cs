using System.Collections.Generic;
using System.Linq;
using AnimeCollection.Models;

namespace AnimeCollection.Helpers;

public static class CollectionHelper
{
    // filtre sur nom, anime, groupe et ID
    public static IEnumerable<AnimeCharacter> FilterCharacters(
        IEnumerable<AnimeCharacter> characters, string searchTerm)
    {
        if (string.IsNullOrWhiteSpace(searchTerm)) return characters;
        var term = searchTerm.ToLowerInvariant();
        return characters.Where(c =>
            c.Name.ToLowerInvariant().Contains(term) ||
            c.AnimeName.ToLowerInvariant().Contains(term) ||
            c.Group.ToLowerInvariant().Contains(term) ||
            c.ID.ToLowerInvariant().Contains(term));
    }

    public static IEnumerable<AnimeCharacter> SortCharacters(
        IEnumerable<AnimeCharacter> characters, string sortBy)
    {
        return sortBy.ToLowerInvariant() switch
        {
            "name" => characters.OrderBy(c => c.Name),
            "anime" => characters.OrderBy(c => c.AnimeName),
            "rating" => characters.OrderByDescending(c => c.Rating),
            "group" => characters.OrderBy(c => c.Group),
            "favorite" => characters.OrderByDescending(c => c.IsFavorite).ThenBy(c => c.Name),
            _ => characters
        };
    }
}
