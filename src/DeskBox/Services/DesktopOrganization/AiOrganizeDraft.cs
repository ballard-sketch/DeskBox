using DeskBox.Models;

namespace DeskBox.Services.DesktopOrganization;

/// <summary>A destination the user reviews: a new widget or an existing one.</summary>
public sealed class AiOrganizeCategory(string name, string? existingWidgetId = null)
{
    public string Name { get; set; } = name;

    /// <summary>Set for widgets that already exist; those cannot be renamed here.</summary>
    public string? ExistingWidgetId { get; } = existingWidgetId;

    /// <summary>A fixed box for files of one kind; these form their own tab group.</summary>
    public bool IsFileType { get; set; }

    /// <summary>The widget this category was moved into.</summary>
    public string? TargetWidgetId { get; set; }
}

public sealed class AiOrganizeDraftItem(
    DesktopOrganizationFileSnapshot snapshot,
    AiOrganizeCategory? category,
    bool isRuleRouted)
{
    public DesktopOrganizationFileSnapshot Snapshot { get; } = snapshot;

    /// <summary>Null means the item stays on the desktop.</summary>
    public AiOrganizeCategory? Category { get; set; } = category;

    public bool IsRuleRouted { get; } = isRuleRouted;

    public bool IsTypeSorted { get; set; }

    /// <summary>So large that it stays put unless the user picks a box for it.</summary>
    public bool IsLarge { get; set; }

    /// <summary>Set for items already in a widget: where they are now.</summary>
    public AiOrganizeCategory? SourceCategory { get; init; }

    public bool IsOrganized => SourceCategory is not null;

    /// <summary>An organized item moves only when another box was picked.</summary>
    public bool NeedsMove => IsOrganized && Category is not null && !ReferenceEquals(Category, SourceCategory);

    public bool IsForAi => !IsRuleRouted && !IsTypeSorted && !IsLarge && !IsOrganized;
}

/// <summary>
/// An organization the user is still reviewing. Nothing on disk changes until
/// the draft is passed to <see cref="AiDesktopOrganizeService.ExecuteAsync"/>.
/// </summary>
public sealed class AiOrganizeDraft(DesktopOrganizationPlan basePlan)
{
    private string _categorySignature = string.Empty;

    public DesktopOrganizationPlan BasePlan { get; } = basePlan;

    public List<AiOrganizeCategory> Categories { get; } = [];

    public List<AiOrganizeDraftItem> Items { get; } = [];

    /// <summary>Widgets created by earlier organizations; new tabs join them.</summary>
    public List<string> OrganizedWidgetIds { get; } = [];

    public bool UsedAi { get; set; }

    public string? AiError { get; set; }

    public bool CategoriesChanged => BuildSignature() != _categorySignature;

    public void RememberCategories() => _categorySignature = BuildSignature();

    public AiOrganizeCategory? FindCategory(string name) =>
        Categories.FirstOrDefault(category => !category.IsFileType &&
            string.Equals(category.Name, name, StringComparison.OrdinalIgnoreCase));

    public AiOrganizeCategory AddCategory(string name, string? existingWidgetId = null)
    {
        var category = new AiOrganizeCategory(name, existingWidgetId);
        Categories.Add(category);
        return category;
    }

    public AiOrganizeCategory FindOrAddCategory(string name) =>
        FindCategory(name) ?? AddCategory(name);

    public void RemoveCategory(AiOrganizeCategory category)
    {
        Categories.Remove(category);
        foreach (AiOrganizeDraftItem item in Items.Where(item => ReferenceEquals(item.Category, category)))
        {
            item.Category = null;
        }
    }

    /// <summary>
    /// Cleans the typed names, drops empty new categories and folds new
    /// categories whose name repeats an earlier one into that one.
    /// </summary>
    public void ApplyCategoryEdits()
    {
        var kept = new Dictionary<string, AiOrganizeCategory>(StringComparer.OrdinalIgnoreCase);
        static string Key(AiOrganizeCategory category) => (category.IsFileType ? "T:" : "A:") + category.Name;
        foreach (AiOrganizeCategory category in Categories.ToList())
        {
            if (category.ExistingWidgetId is not null)
            {
                kept.TryAdd(Key(category), category);
                continue;
            }

            category.Name = AiDesktopOrganizeService.CleanCategoryName(category.Name);
            if (category.Name.Length == 0)
            {
                RemoveCategory(category);
            }
            else if (!kept.TryAdd(Key(category), category))
            {
                foreach (AiOrganizeDraftItem item in Items.Where(item => ReferenceEquals(item.Category, category)))
                {
                    item.Category = kept[Key(category)];
                }

                Categories.Remove(category);
            }
        }
    }

    private string BuildSignature() =>
        string.Join("\n", Categories.Where(category => !category.IsFileType).Select(category => category.Name));
}
