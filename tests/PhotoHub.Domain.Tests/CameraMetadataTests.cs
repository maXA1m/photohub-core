using PhotoHub.Domain.Common;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Domain.Tests;

public sealed class CameraMetadataTests
{
    [Fact]
    public void Create_WithValidBounds_NormalizesStringsAndPreservesValues()
    {
        var metadata = CameraMetadata.Create(
            "  Canon  ",
            "  EOS R5  ",
            CameraMetadata.MinIso,
            0.001,
            CameraMetadata.MaxAperture,
            CameraMetadata.MinValidFocalLength);

        metadata.Manufacturer.Should().Be("Canon");
        metadata.Model.Should().Be("EOS R5");
        metadata.Iso.Should().Be(CameraMetadata.MinIso);
        metadata.Exposure.Should().Be(0.001);
        metadata.Aperture.Should().Be(CameraMetadata.MaxAperture);
        metadata.FocalLength.Should().Be(CameraMetadata.MinValidFocalLength);
    }

    [Fact]
    public void Create_WithOverlongManufacturerAndModel_CapsToMaxLength()
    {
        var longMake = new string('M', CameraMetadata.MaxManufacturerLength + 25);
        var longModel = new string('X', CameraMetadata.MaxModelLength + 25);

        var metadata = CameraMetadata.Create(longMake, longModel, CameraMetadata.MaxIso, 1.0, 2.8, 50.0);

        metadata.Manufacturer.Should().HaveLength(CameraMetadata.MaxManufacturerLength);
        metadata.Model.Should().HaveLength(CameraMetadata.MaxModelLength);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    [InlineData(1_000_001)]
    public void Create_WithInvalidIso_ThrowsDomainException(int invalidIso)
    {
        var act = () => CameraMetadata.Create(null, null, invalidIso, null, null, null);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("photo.invalid_iso");
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Create_WithInvalidExposure_ThrowsDomainException(double invalidExposure)
    {
        var act = () => CameraMetadata.Create(null, null, null, invalidExposure, null, null);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("photo.invalid_exposure");
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.4)]
    [InlineData(128.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Create_WithInvalidAperture_ThrowsDomainException(double invalidAperture)
    {
        var act = () => CameraMetadata.Create(null, null, null, null, invalidAperture, null);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("photo.invalid_aperture");
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(-50.0)]
    [InlineData(double.NaN)]
    [InlineData(double.NegativeInfinity)]
    public void Create_WithInvalidFocalLength_ThrowsDomainException(double invalidFocalLength)
    {
        var act = () => CameraMetadata.Create(null, null, null, null, null, invalidFocalLength);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("photo.invalid_focal_length");
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.5)]
    [InlineData(2.99)]
    public void Create_WithFocalLengthBelowMinimumThreshold_NormalizesToNull(double tinyFocalLength)
    {
        var metadata = CameraMetadata.Create("Apple", "iPhone", 100, 0.01, 1.8, tinyFocalLength);

        metadata.FocalLength.Should().BeNull();
    }

    [Fact]
    public void MergeMissing_FillsOnlyNullFieldsFromFallback()
    {
        var explicitMetadata = CameraMetadata.Create("Sony", null, 400, null, 2.8, null);
        var exifFallback = CameraMetadata.Create("Nikon", "Z8", 100, 0.002, 1.4, 85.0);

        var merged = explicitMetadata.MergeMissing(exifFallback);

        merged.Manufacturer.Should().Be("Sony");
        merged.Model.Should().Be("Z8");
        merged.Iso.Should().Be(400);
        merged.Exposure.Should().Be(0.002);
        merged.Aperture.Should().Be(2.8);
        merged.FocalLength.Should().Be(85.0);
    }

    [Fact]
    public void MergeMissing_WithNullFallback_ReturnsSameValues()
    {
        var metadata = CameraMetadata.Create("Leica", "Q3", 200, 0.005, 1.7, 28.0);

        var merged = metadata.MergeMissing(null);

        merged.Should().Be(metadata);
    }
}
