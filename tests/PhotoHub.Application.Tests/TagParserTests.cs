using PhotoHub.Application.Common.Parsing;

namespace PhotoHub.Application.Tests;

public sealed class TagParserTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   , . - _ : / #  ")]
    public void Parse_WithNullEmptyOrDelimitersOnly_ReturnsEmpty(string? raw)
    {
        TagParser.Parse(raw).Should().BeEmpty();
    }

    [Fact]
    public void Parse_SplitsAllSupportedDelimitersAndNormalizesCase()
    {
        var result = TagParser.Parse("#Nature, Street.Urban-Night_2026:Film/Analog  Portrait");

        result.Should().Equal("nature", "street", "urban", "night", "2026", "film");
    }

    [Fact]
    public void Parse_DeduplicatesCaseInsensitivelyWhilePreservingFirstOrder()
    {
        var result = TagParser.Parse("Sunset, #sunset, SUNSET, ocean, Ocean, mountain");

        result.Should().Equal("sunset", "ocean", "mountain");
    }

    [Fact]
    public void Parse_EnforcesDefaultMaxSixTagsAfterDeduplication()
    {
        var result = TagParser.Parse("one, one, two, three, four, five, six, seven, eight");

        result.Should().HaveCount(6);
        result.Should().Equal("one", "two", "three", "four", "five", "six");
    }

    [Fact]
    public void Parse_WithNonPositiveMaxCount_ReturnsEmpty()
    {
        TagParser.Parse("alpha, beta", maxCount: 0).Should().BeEmpty();
        TagParser.Parse("alpha, beta", maxCount: -3).Should().BeEmpty();
    }
}
