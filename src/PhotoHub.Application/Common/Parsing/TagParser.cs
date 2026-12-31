using PhotoHub.Domain.Photos;

namespace PhotoHub.Application.Common.Parsing;

public static class TagParser
{
    private static readonly char[] Separators = [',', '.', '-', '_', ' ', ':', '/', '#'];

    public static IReadOnlyList<string> Parse(string? rawTags, int maxCount = Photo.MaxTags)
    {
        if (string.IsNullOrWhiteSpace(rawTags) || maxCount <= 0)
        {
            return [];
        }

        var parts = rawTags.Split(
            Separators,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>(Math.Min(parts.Length, maxCount));

        foreach (var part in parts)
        {
            var normalized = part.Trim().ToLowerInvariant();
            if (normalized.Length == 0)
            {
                continue;
            }

            if (seen.Add(normalized))
            {
                result.Add(normalized);
                if (result.Count >= maxCount)
                {
                    break;
                }
            }
        }

        return result;
    }
}
