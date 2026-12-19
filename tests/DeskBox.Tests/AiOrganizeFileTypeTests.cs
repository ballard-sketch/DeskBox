using DeskBox.Models;
using DeskBox.Services.DesktopOrganization;

namespace DeskBox.Tests;

public sealed class AiOrganizeFileTypeTests
{
    [Theory]
    [InlineData(".zip", DesktopOrganizationCategoryIds.Packages, false, "Archives")]
    [InlineData(".msi", DesktopOrganizationCategoryIds.Packages, false, "Files")]
    [InlineData(".png", DesktopOrganizationCategoryIds.Images, false, "Images")]
    [InlineData(".pdf", DesktopOrganizationCategoryIds.Documents, false, "Documents")]
    [InlineData("", DesktopOrganizationCategoryIds.Other, true, "Folders")]
    [InlineData(".lnk", DesktopOrganizationCategoryIds.Shortcuts, false, null)]
    public void ResolveFileTypeKey_LeavesOnlyShortcutsToTheAi(
        string extension, string categoryId, bool isDirectory, string? expected)
    {
        var item = new DesktopOrganizationFileSnapshot(
            @"C:\Desktop\item" + extension, "item" + extension, extension, 1, DateTime.UnixEpoch,
            categoryId, null, DesktopOrganizationExclusionReason.None, isDirectory);

        Assert.Equal(expected, AiDesktopOrganizeService.ResolveFileTypeKey(item));
    }
}
