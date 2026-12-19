using DeskBox.Models;
using DeskBox.Services.DesktopOrganization;

namespace DeskBox.Tests;

public sealed class AiOrganizeDraftTests
{
    [Fact]
    public void RemovingACategoryKeepsItsItemsOnTheDesktop()
    {
        var draft = new AiOrganizeDraft(new DesktopOrganizationPlan());
        AiOrganizeCategory games = draft.AddCategory("Games");
        AiOrganizeDraftItem item = AddItem(draft, "game.lnk", games);
        draft.RememberCategories();

        draft.RemoveCategory(games);

        Assert.Null(item.Category);
        Assert.True(draft.CategoriesChanged);
    }

    [Fact]
    public void CategoryEditsMergeRepeatedNamesAndDropBlankOnes()
    {
        var draft = new AiOrganizeDraft(new DesktopOrganizationPlan());
        AiOrganizeCategory work = draft.AddCategory("Work");
        AiOrganizeCategory repeated = draft.AddCategory("Play");
        AiOrganizeCategory blank = draft.AddCategory("Misc");
        AiOrganizeDraftItem first = AddItem(draft, "a.txt", repeated);
        AiOrganizeDraftItem second = AddItem(draft, "b.txt", blank);
        repeated.Name = "work";
        blank.Name = "   ";

        draft.ApplyCategoryEdits();

        Assert.Same(work, Assert.Single(draft.Categories));
        Assert.Same(work, first.Category);
        Assert.Null(second.Category);
    }

    private static AiOrganizeDraftItem AddItem(AiOrganizeDraft draft, string name, AiOrganizeCategory category)
    {
        var item = new AiOrganizeDraftItem(
            new DesktopOrganizationFileSnapshot(
                Path.Combine(@"C:\Desktop", name),
                name,
                Path.GetExtension(name),
                1,
                DateTime.UnixEpoch,
                DesktopOrganizationCategoryIds.Other,
                null,
                DesktopOrganizationExclusionReason.None),
            category,
            isRuleRouted: false);
        draft.Items.Add(item);
        return item;
    }
}
