using PhotoHub.Domain.Common;
using PhotoHub.Domain.Moderation;
using PhotoHub.Domain.Photos;

namespace PhotoHub.Domain.Tests;

public sealed class ModerationAndReferenceTests
{
    private static readonly DateTimeOffset CreatedUtc = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ResolvedUtc = new(2026, 6, 15, 14, 30, 0, TimeSpan.Zero);

    [Fact]
    public void TagCreate_TrimsAndLowercasesValidName()
    {
        var tag = Tag.Create("  Street-Photo2026  ");

        tag.Name.Should().Be("street-photo2026");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void TagCreate_WithEmptyName_ThrowsDomainException(string name)
    {
        var act = () => Tag.Create(name);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("tag.empty_name");
    }

    [Theory]
    [InlineData("street photo")]
    [InlineData("street_photo")]
    [InlineData("#sunset")]
    [InlineData("nature!")]
    public void TagCreate_WithDisallowedCharacters_ThrowsDomainException(string invalidName)
    {
        var act = () => Tag.Create(invalidName);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("tag.invalid_name");
    }

    [Fact]
    public void TagCreate_WithNameExceedingMaxLength_ThrowsDomainException()
    {
        var tooLong = new string('t', Tag.MaxNameLength + 1);

        var act = () => Tag.Create(tooLong);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("tag.name_too_long");
    }

    [Fact]
    public void FilterCreate_TrimsAndLowercasesValidName()
    {
        var filter = Filter.Create("  Lark  ");

        filter.Name.Should().Be("lark");
    }

    [Fact]
    public void FilterCreate_WithEmptyOrOverlongName_ThrowsDomainException()
    {
        var emptyAct = () => Filter.Create("   ");
        emptyAct.Should().Throw<DomainException>().Which.Code.Should().Be("filter.empty_name");

        var longAct = () => Filter.Create(new string('f', Filter.MaxNameLength + 1));
        longAct.Should().Throw<DomainException>().Which.Code.Should().Be("filter.name_too_long");
    }

    [Fact]
    public void PhotoReport_ResolveAndDismissTransitions_EnforceOpenState()
    {
        var resolvedReport = PhotoReport.Create(1, 10, "  Copyright infringement  ", CreatedUtc);
        resolvedReport.Status.Should().Be(ReportStatus.Open);
        resolvedReport.Reason.Should().Be("Copyright infringement");

        resolvedReport.Resolve(99, ResolvedUtc);
        resolvedReport.Status.Should().Be(ReportStatus.Resolved);
        resolvedReport.ResolvedByAdminId.Should().Be(99);
        resolvedReport.ResolvedAtUtc.Should().Be(ResolvedUtc);

        var dismissAfterResolve = () => resolvedReport.Dismiss(99, ResolvedUtc.AddMinutes(5));
        dismissAfterResolve.Should().Throw<DomainException>()
            .Which.Code.Should().Be("moderation.report_already_closed");

        var dismissedReport = PhotoReport.Create(2, 10, "Off-topic", CreatedUtc);
        dismissedReport.Dismiss(99, ResolvedUtc);
        dismissedReport.Status.Should().Be(ReportStatus.Dismissed);

        var resolveAfterDismiss = () => dismissedReport.Resolve(99, ResolvedUtc.AddMinutes(5));
        resolveAfterDismiss.Should().Throw<DomainException>()
            .Which.Code.Should().Be("moderation.report_already_closed");
    }

    [Fact]
    public void PhotoReport_WithInvalidArguments_ThrowsDomainException()
    {
        var invalidReporter = () => PhotoReport.Create(0, 10, "Spam", CreatedUtc);
        invalidReporter.Should().Throw<DomainException>().Which.Code.Should().Be("user.invalid_id");

        var invalidPhoto = () => PhotoReport.Create(1, 0, "Spam", CreatedUtc);
        invalidPhoto.Should().Throw<DomainException>().Which.Code.Should().Be("photo.invalid_id");

        var emptyReason = () => PhotoReport.Create(1, 10, "  ", CreatedUtc);
        emptyReason.Should().Throw<DomainException>().Which.Code.Should().Be("moderation.empty_reason");

        var longReason = () => PhotoReport.Create(1, 10, new string('x', PhotoReport.MaxReasonLength + 1), CreatedUtc);
        longReason.Should().Throw<DomainException>().Which.Code.Should().Be("moderation.reason_too_long");

        var report = PhotoReport.Create(1, 10, "Spam", CreatedUtc);
        var invalidAdmin = () => report.Resolve(0, ResolvedUtc);
        invalidAdmin.Should().Throw<DomainException>().Which.Code.Should().Be("user.invalid_admin_id");
    }

    [Fact]
    public void UserReport_Create_WhenReportingSelf_ThrowsDomainException()
    {
        var act = () => UserReport.Create(15, 15, "Self report", CreatedUtc);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be("moderation.cannot_report_self");
    }

    [Fact]
    public void UserReport_ResolveAndDismissTransitions_EnforceOpenState()
    {
        var resolvedReport = UserReport.Create(1, 2, "  Impersonation  ", CreatedUtc);
        resolvedReport.Status.Should().Be(ReportStatus.Open);
        resolvedReport.Reason.Should().Be("Impersonation");

        resolvedReport.Resolve(50, ResolvedUtc);
        resolvedReport.Status.Should().Be(ReportStatus.Resolved);
        resolvedReport.ResolvedByAdminId.Should().Be(50);
        resolvedReport.ResolvedAtUtc.Should().Be(ResolvedUtc);

        var closeTwice = () => resolvedReport.Resolve(50, ResolvedUtc.AddMinutes(1));
        closeTwice.Should().Throw<DomainException>()
            .Which.Code.Should().Be("moderation.report_already_closed");

        var dismissedReport = UserReport.Create(1, 3, "Spam account", CreatedUtc);
        dismissedReport.Dismiss(50, ResolvedUtc);
        dismissedReport.Status.Should().Be(ReportStatus.Dismissed);
        dismissedReport.ResolvedByAdminId.Should().Be(50);
        dismissedReport.ResolvedAtUtc.Should().Be(ResolvedUtc);

        var resolveAfterDismiss = () => dismissedReport.Resolve(50, ResolvedUtc.AddMinutes(1));
        resolveAfterDismiss.Should().Throw<DomainException>()
            .Which.Code.Should().Be("moderation.report_already_closed");
    }
}
