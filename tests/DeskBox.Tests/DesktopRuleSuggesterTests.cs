using DeskBox.Models;
using DeskBox.Services.DesktopOrganization;

namespace DeskBox.Tests;

public sealed class DesktopRuleSuggesterTests
{
    private static readonly RuleTargetCandidate[] Widgets =
    [
        new("w-docs", "文档", []),
        new("w-pics", "图片", [])
    ];

    [Fact]
    public void MatchByName_OnlyRoutesTypesThatHaveAFittingWidget()
    {
        Dictionary<string, string> result = DesktopRuleSuggester.MatchByName(
            DesktopOrganizationCategoryIds.DefaultOrder, Widgets);

        Assert.Equal("w-docs", result[DesktopOrganizationCategoryIds.Documents]);
        Assert.Equal("w-pics", result[DesktopOrganizationCategoryIds.Images]);
        Assert.False(result.ContainsKey(DesktopOrganizationCategoryIds.Media));
    }

    [Fact]
    public void Parse_IgnoresUnknownTypesAndBoxNumbers()
    {
        var categories = new List<(string, string)> { (DesktopOrganizationCategoryIds.Images, "Images") };
        string json = "{\"rules\":[{\"type\":\"" + DesktopOrganizationCategoryIds.Images +
            "\",\"box\":1},{\"type\":\"nope\",\"box\":0},{\"type\":\"" +
            DesktopOrganizationCategoryIds.Images + "\",\"box\":9}]}";

        Dictionary<string, string>? result = DesktopRuleSuggester.Parse(json, categories, Widgets);

        Assert.Equal("w-pics", Assert.Single(result!).Value);
    }
}
