using PhotoHub.Domain.Users;

namespace PhotoHub.Application.Users;

public sealed record UserSummaryDto(
    int Id,
    string UserName,
    string? RealName,
    string? Avatar,
    string AvatarUrl,
    DateTimeOffset CreatedAtUtc,
    bool IsVerified,
    bool IsFollowed,
    bool IsBlocked,
    bool IsBlockedBy,
    bool IsPrivate);

public sealed record ThemePreferenceDto(ThemeMode Mode, AccentColor Accent);

public sealed record UserProfileDto(
    int Id,
    string UserName,
    string? RealName,
    string? Avatar,
    string AvatarUrl,
    string? About,
    Gender Gender,
    string? Website,
    DateTimeOffset CreatedAtUtc,
    bool IsVerified,
    bool IsFollowed,
    bool IsBlocked,
    bool IsBlockedBy,
    bool IsPrivate,
    ThemePreferenceDto Theme,
    IReadOnlyList<UserSummaryDto> Followings,
    IReadOnlyList<UserSummaryDto> Followers,
    IReadOnlyList<UserSummaryDto> Mutuals);

public sealed record UpdateProfileRequest(
    string? RealName,
    string? About,
    string? Website,
    Gender Gender,
    bool IsPrivate = false);

public sealed record UpdateThemeRequest(ThemeMode Mode, AccentColor Accent);
