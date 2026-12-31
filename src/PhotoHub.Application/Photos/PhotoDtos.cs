using PhotoHub.Application.Users;

namespace PhotoHub.Application.Photos;

public sealed record CameraMetadataDto(
    string? Manufacturer,
    string? Model,
    int? Iso,
    double? Exposure,
    double? Aperture,
    double? FocalLength);

public sealed record FilterDto(int Id, string Name);

public sealed record TagDto(int Id, string Name);

public sealed record CommentDto(
    int Id,
    string Text,
    DateTimeOffset CreatedAtUtc,
    UserSummaryDto Owner);

public sealed record LikeDto(
    int Id,
    DateTimeOffset CreatedAtUtc,
    UserSummaryDto Owner);

public sealed record PhotoDto(
    int Id,
    string Path,
    string ImageUrl,
    string Filter,
    string? Description,
    int CountViews,
    DateTimeOffset CreatedAtUtc,
    UserSummaryDto Owner,
    bool Liked,
    bool Bookmarked,
    CameraMetadataDto Camera,
    IReadOnlyList<LikeDto> Likes,
    IReadOnlyList<CommentDto> Comments,
    IReadOnlyList<TagDto> Tags);

public sealed record CreatePhotoRequest(
    string Filter,
    string? Description,
    string? Tags,
    string? Manufacturer,
    string? Model,
    int? Iso,
    double? Exposure,
    double? Aperture,
    double? FocalLength);

public sealed record UpdatePhotoRequest(
    string Filter,
    string? Description,
    string? Tags,
    string? Manufacturer,
    string? Model,
    int? Iso,
    double? Exposure,
    double? Aperture,
    double? FocalLength);

public sealed record PhotoSearchQuery(
    string? Search,
    int? Iso,
    double? Exposure,
    double? Aperture,
    double? FocalLength,
    int Page = 0,
    int PageSize = 8);
