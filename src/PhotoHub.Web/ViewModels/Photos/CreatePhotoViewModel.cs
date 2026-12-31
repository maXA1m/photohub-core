using System.ComponentModel.DataAnnotations;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Web.ViewModels.Photos;

public sealed class CreatePhotoViewModel
{
    private const double MinAperture = 0.1;
    private const double MinExposure = 0.00001;
    private const double MaxExposure = 3600.0;
    private const double MinFocalLength = 0.0;
    private const double MaxFocalLength = 10000.0;

    [Required]
    [Display(Name = "Filter")]
    public string Filter { get; set; } = "pure";

    [StringLength(Photo.MaxDescriptionLength)]
    [Display(Name = "Description")]
    public string? Description { get; set; }

    [Display(Name = "Tags")]
    public string? Tags { get; set; }

    [StringLength(CameraMetadata.MaxManufacturerLength)]
    [Display(Name = "Camera brand")]
    public string? Manufacturer { get; set; }

    [StringLength(CameraMetadata.MaxModelLength)]
    [Display(Name = "Camera model")]
    public string? Model { get; set; }

    [Range(CameraMetadata.MinIso, CameraMetadata.MaxIso)]
    [Display(Name = "ISO")]
    public int? Iso { get; set; }

    [Range(MinExposure, MaxExposure)]
    [Display(Name = "Exposure (s)")]
    public double? Exposure { get; set; }

    [Range(MinAperture, CameraMetadata.MaxAperture)]
    [Display(Name = "Aperture (f/)")]
    public double? Aperture { get; set; }

    [Range(MinFocalLength, MaxFocalLength)]
    [Display(Name = "Focal length (mm)")]
    public double? FocalLength { get; set; }
}
