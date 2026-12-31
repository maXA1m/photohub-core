using PhotoHub.Domain.Common;

namespace PhotoHub.Domain.Photos;

public sealed class Tag : AggregateRoot
{
    public const int MaxNameLength = 50;

    private readonly List<PhotoTag> _photoTags = [];

    private Tag()
    {
    }

    public string Name { get; private set; } = null!;

    public IReadOnlyCollection<PhotoTag> PhotoTags => _photoTags.AsReadOnly();

    public static Tag Create(string name)
    {
        var trimmed = Guard.AgainstNullOrWhiteSpace(name, "tag.empty_name", "Tag name is required.");
        Guard.AgainstMaxLength(trimmed, MaxNameLength, "tag.name_too_long", $"Tag name must not exceed {MaxNameLength} characters.");

        var normalized = trimmed.ToLowerInvariant();
        foreach (var ch in normalized)
        {
            if (!char.IsLetterOrDigit(ch) && ch != '-')
            {
                throw new DomainException("tag.invalid_name", "Tag name may only contain letters, digits, and hyphens.");
            }
        }

        return new Tag
        {
            Name = normalized,
        };
    }
}
