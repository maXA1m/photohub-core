using PhotoHub.Domain.Common;
using PhotoHub.Domain.Users;

namespace PhotoHub.Domain.Photos;

public sealed class Comment : Entity
{
    public const int MaxTextLength = 1000;

    private Comment()
    {
    }

    internal Comment(Photo photo, int authorId, string text, DateTimeOffset createdAtUtc)
    {
        Guard.AgainstNonPositive(authorId, "user.invalid_id", "Author id must be positive.");

        var normalizedText = ValidateText(text);

        Photo = photo;
        PhotoId = photo.Id;
        AuthorId = authorId;
        Text = normalizedText;
        CreatedAtUtc = createdAtUtc;
    }

    public int PhotoId { get; private set; }

    public Photo Photo { get; private set; } = null!;

    public int AuthorId { get; private set; }

    public User Author { get; private set; } = null!;

    public string Text { get; private set; } = null!;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static Comment Create(int photoId, int authorId, string text, DateTimeOffset createdAtUtc)
    {
        Guard.AgainstNonPositive(photoId, "photo.invalid_id", "Photo id must be positive.");
        Guard.AgainstNonPositive(authorId, "user.invalid_id", "Author id must be positive.");

        var normalizedText = ValidateText(text);

        return new Comment
        {
            PhotoId = photoId,
            AuthorId = authorId,
            Text = normalizedText,
            CreatedAtUtc = createdAtUtc,
        };
    }

    private static string ValidateText(string text)
    {
        var trimmed = Guard.AgainstNullOrWhiteSpace(text, "comment.empty_text", "Comment text is required.");
        Guard.AgainstMaxLength(trimmed, MaxTextLength, "comment.text_too_long", $"Comment text must not exceed {MaxTextLength} characters.");
        return trimmed;
    }
}
