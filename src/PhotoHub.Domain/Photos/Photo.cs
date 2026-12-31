using PhotoHub.Domain.Common;
using PhotoHub.Domain.Users;

namespace PhotoHub.Domain.Photos;

public sealed class Photo : AggregateRoot
{
    public const int MaxTags = 6;
    public const int MaxFileNameLength = 260;
    public const int MaxDescriptionLength = 2000;

    private readonly List<Like> _likes = [];
    private readonly List<Comment> _comments = [];
    private readonly List<PhotoTag> _photoTags = [];
    private readonly List<Bookmark> _bookmarks = [];

    private Photo()
    {
    }

    public int OwnerId { get; private set; }

    public User Owner { get; private set; } = null!;

    public int FilterId { get; private set; }

    public Filter Filter { get; private set; } = null!;

    public string FileName { get; private set; } = null!;

    public string? Description { get; private set; }

    public int ViewsCount { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public CameraMetadata Camera { get; private set; } = CameraMetadata.Empty;

    public IReadOnlyCollection<Like> Likes => _likes.AsReadOnly();

    public IReadOnlyCollection<Comment> Comments => _comments.AsReadOnly();

    public IReadOnlyCollection<PhotoTag> PhotoTags => _photoTags.AsReadOnly();

    public IReadOnlyCollection<Bookmark> Bookmarks => _bookmarks.AsReadOnly();

    public static Photo Create(
        int ownerId,
        int filterId,
        string fileName,
        string? description,
        CameraMetadata? camera,
        DateTimeOffset createdAtUtc)
    {
        Guard.AgainstNonPositive(ownerId, "user.invalid_id", "Owner id must be positive.");
        Guard.AgainstNonPositive(filterId, "filter.invalid_id", "Filter id must be positive.");

        var normalizedFileName = Guard.AgainstNullOrWhiteSpace(
            fileName,
            "photo.empty_file_name",
            "Photo file name is required.");

        Guard.AgainstMaxLength(
            normalizedFileName,
            MaxFileNameLength,
            "photo.file_name_too_long",
            $"Photo file name must not exceed {MaxFileNameLength} characters.");

        var normalizedDescription = Guard.NormalizeOptional(
            description,
            MaxDescriptionLength,
            "photo.description_too_long",
            $"Photo description must not exceed {MaxDescriptionLength} characters.");

        return new Photo
        {
            OwnerId = ownerId,
            FilterId = filterId,
            FileName = normalizedFileName,
            Description = normalizedDescription,
            ViewsCount = 0,
            CreatedAtUtc = createdAtUtc,
            Camera = camera ?? CameraMetadata.Empty,
        };
    }

    public void UpdateDetails(int filterId, string? description, CameraMetadata? camera)
    {
        Guard.AgainstNonPositive(filterId, "filter.invalid_id", "Filter id must be positive.");

        var normalizedDescription = Guard.NormalizeOptional(
            description,
            MaxDescriptionLength,
            "photo.description_too_long",
            $"Photo description must not exceed {MaxDescriptionLength} characters.");

        FilterId = filterId;
        Description = normalizedDescription;
        Camera = camera ?? CameraMetadata.Empty;
    }

    public void ReplaceTags(IEnumerable<int> tagIds)
    {
        ArgumentNullException.ThrowIfNull(tagIds);

        var distinctTagIds = new HashSet<int>();
        foreach (var tagId in tagIds)
        {
            Guard.AgainstNonPositive(tagId, "tag.invalid_id", "Tag id must be positive.");
            distinctTagIds.Add(tagId);
        }

        if (distinctTagIds.Count > MaxTags)
        {
            throw new DomainException("photo.too_many_tags", $"A photo can have at most {MaxTags} tags.");
        }

        _photoTags.RemoveAll(pt => !distinctTagIds.Contains(pt.TagId));

        foreach (var tagId in distinctTagIds)
        {
            if (!_photoTags.Exists(pt => pt.TagId == tagId))
            {
                _photoTags.Add(new PhotoTag(this, tagId));
            }
        }
    }

    public void IncrementViews()
    {
        ViewsCount++;
    }

    public bool AddLike(int userId, DateTimeOffset createdAtUtc)
    {
        return TryAddLike(userId, createdAtUtc, out _);
    }

    public bool TryAddLike(int userId, DateTimeOffset createdAtUtc, out Like like)
    {
        Guard.AgainstNonPositive(userId, "user.invalid_id", "User id must be positive.");

        var existing = _likes.Find(l => l.UserId == userId);
        if (existing is not null)
        {
            like = existing;
            return false;
        }

        like = new Like(this, userId, createdAtUtc);
        _likes.Add(like);
        return true;
    }

    public bool RemoveLike(int userId)
    {
        Guard.AgainstNonPositive(userId, "user.invalid_id", "User id must be positive.");

        var existing = _likes.Find(l => l.UserId == userId);
        if (existing is null)
        {
            return false;
        }

        _likes.Remove(existing);
        return true;
    }

    public Comment AddComment(int authorId, string text, DateTimeOffset createdAtUtc)
    {
        var comment = new Comment(this, authorId, text, createdAtUtc);
        _comments.Add(comment);
        return comment;
    }

    public bool CanEditOrDelete(int actorUserId, bool isAdmin)
    {
        return OwnerId == actorUserId || isAdmin;
    }

    public bool CanDeleteComment(Comment comment, int actorUserId, bool isAdmin)
    {
        ArgumentNullException.ThrowIfNull(comment);

        return comment.AuthorId == actorUserId || OwnerId == actorUserId || isAdmin;
    }
}
