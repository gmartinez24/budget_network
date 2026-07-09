namespace BudgetNetWorth.Models;

public sealed class CategoryRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string MatchTarget { get; set; } = CategoryRuleTargets.Any;
    public string MatchText { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class CategoryUpdateRequest
{
    public string Category { get; set; } = string.Empty;
    public bool SaveAsRule { get; set; }
    public string MatchTarget { get; set; } = CategoryRuleTargets.Merchant;
    public string MatchText { get; set; } = string.Empty;
}

public sealed class CategoryUpdateResult
{
    public TransactionRecord? Transaction { get; set; }
    public CategoryRule? Rule { get; set; }
    public int UpdatedTransactions { get; set; }
}

public sealed class CategoryRuleRequest
{
    public string MatchTarget { get; set; } = CategoryRuleTargets.Any;
    public string MatchText { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
}

public static class CategoryRuleTargets
{
    public const string Any = "Any";
    public const string Merchant = "Merchant";
    public const string Description = "Description";

    public static string Normalize(string value)
    {
        if (string.Equals(value, Merchant, StringComparison.OrdinalIgnoreCase))
        {
            return Merchant;
        }

        if (string.Equals(value, Description, StringComparison.OrdinalIgnoreCase))
        {
            return Description;
        }

        return Any;
    }
}
