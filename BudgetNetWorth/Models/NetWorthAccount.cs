namespace BudgetNetWorth.Models;

public sealed class NetWorthAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = AccountTypes.Asset;
    public string Institution { get; set; } = string.Empty;
    public List<AccountSnapshot> Snapshots { get; set; } = [];
}

public sealed class AccountSnapshot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public decimal Balance { get; set; }
}

public static class AccountTypes
{
    public const string Asset = "Asset";
    public const string Liability = "Liability";

    public static bool IsLiability(string type) =>
        string.Equals(type, Liability, StringComparison.OrdinalIgnoreCase);

    public static string Normalize(string type) =>
        IsLiability(type) ? Liability : Asset;
}
