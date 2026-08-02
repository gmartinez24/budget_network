namespace BudgetNetWorth.Models;

public sealed class NetWorthAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = AccountTypes.Asset;
    public string Classification { get; set; } = AccountClassifications.Other;
    public string Institution { get; set; } = string.Empty;
    public string ExternalAccountId { get; set; } = string.Empty;
    public string ExternalItemId { get; set; } = string.Empty;
    public string Source { get; set; } = "Manual";
    public List<AccountSnapshot> Snapshots { get; set; } = [];
}

public static class AccountClassifications
{
    public const string Cash = "Cash";
    public const string Investment = "Investment";
    public const string Retirement = "Retirement";
    public const string Property = "Property";
    public const string CreditCard = "Credit Card";
    public const string Loan = "Loan";
    public const string Other = "Other";

    public static IReadOnlyList<string> All { get; } =
    [
        Cash,
        Investment,
        Retirement,
        Property,
        CreditCard,
        Loan,
        Other
    ];

    public static string Normalize(string classification) =>
        All.FirstOrDefault(item => string.Equals(item, classification, StringComparison.OrdinalIgnoreCase)) ?? Other;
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
