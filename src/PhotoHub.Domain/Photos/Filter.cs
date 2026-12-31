using PhotoHub.Domain.Common;

namespace PhotoHub.Domain.Photos;

public sealed class Filter : Entity
{
    public const int MaxNameLength = 32;

    private Filter()
    {
    }

    public string Name { get; private set; } = null!;

    public static Filter Create(string name)
    {
        var trimmed = Guard.AgainstNullOrWhiteSpace(name, "filter.empty_name", "Filter name is required.");
        Guard.AgainstMaxLength(trimmed, MaxNameLength, "filter.name_too_long", $"Filter name must not exceed {MaxNameLength} characters.");

        return new Filter
        {
            Name = trimmed.ToLowerInvariant(),
        };
    }
}
