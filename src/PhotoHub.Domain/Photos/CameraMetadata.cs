using PhotoHub.Domain.Common;

namespace PhotoHub.Domain.Photos;

public sealed record CameraMetadata(
    string? Manufacturer,
    string? Model,
    int? Iso,
    double? Exposure,
    double? Aperture,
    double? FocalLength)
{
    public const int MaxManufacturerLength = 100;
    public const int MaxModelLength = 100;
    public const int MinIso = 1;
    public const int MaxIso = 1_000_000;
    public const double MaxAperture = 128.0;
    public const double MinValidFocalLength = 3.0;

    private CameraMetadata()
        : this(null, null, null, null, null, null)
    {
    }

    public static CameraMetadata Empty { get; } = new(null, null, null, null, null, null);

    public static CameraMetadata Create(
        string? manufacturer,
        string? model,
        int? iso,
        double? exposure,
        double? aperture,
        double? focalLength)
    {
        var normalizedManufacturer = NormalizeAndCap(manufacturer, MaxManufacturerLength);
        var normalizedModel = NormalizeAndCap(model, MaxModelLength);

        if (iso.HasValue)
        {
            Guard.AgainstOutOfRange(
                iso.Value,
                MinIso,
                MaxIso,
                "photo.invalid_iso",
                $"ISO must be between {MinIso} and {MaxIso}.");
        }

        if (exposure.HasValue && (double.IsNaN(exposure.Value) || double.IsInfinity(exposure.Value) || exposure.Value <= 0))
        {
            throw new DomainException("photo.invalid_exposure", "Exposure must be a positive finite number.");
        }

        if (aperture.HasValue && (double.IsNaN(aperture.Value) || double.IsInfinity(aperture.Value) || aperture.Value <= 0 || aperture.Value > MaxAperture))
        {
            throw new DomainException("photo.invalid_aperture", $"Aperture must be greater than 0 and at most {MaxAperture}.");
        }

        double? normalizedFocalLength = null;
        if (focalLength.HasValue)
        {
            if (double.IsNaN(focalLength.Value) || double.IsInfinity(focalLength.Value) || focalLength.Value < 0)
            {
                throw new DomainException("photo.invalid_focal_length", "Focal length must be a non-negative finite number.");
            }

            normalizedFocalLength = focalLength.Value < MinValidFocalLength ? null : focalLength.Value;
        }

        return new CameraMetadata(
            normalizedManufacturer,
            normalizedModel,
            iso,
            exposure,
            aperture,
            normalizedFocalLength);
    }

    public CameraMetadata MergeMissing(CameraMetadata? fallback)
    {
        if (fallback is null)
        {
            return this;
        }

        return new CameraMetadata(
            Manufacturer ?? fallback.Manufacturer,
            Model ?? fallback.Model,
            Iso ?? fallback.Iso,
            Exposure ?? fallback.Exposure,
            Aperture ?? fallback.Aperture,
            FocalLength ?? fallback.FocalLength);
    }

    private static string? NormalizeAndCap(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }
}
