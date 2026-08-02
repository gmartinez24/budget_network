namespace BudgetNetWorth.Models;

public sealed class PlaidOptions
{
    public string ClientId { get; set; } = string.Empty;
    public string Secret { get; set; } = string.Empty;
    public string Environment { get; set; } = "sandbox";
    public string ClientName { get; set; } = "Budget Net Worth";
    public string[] CountryCodes { get; set; } = ["US"];
    public int DaysRequested { get; set; } = 730;
    public string RedirectUri { get; set; } = string.Empty;
}

public sealed class PlaidExchangeRequest
{
    public string PublicToken { get; set; } = string.Empty;
    public string InstitutionId { get; set; } = string.Empty;
    public string InstitutionName { get; set; } = string.Empty;
    public string ConnectionType { get; set; } = PlaidConnectionTypes.Banking;
}

public sealed class PlaidLinkTokenRequest
{
    public string ConnectionType { get; set; } = PlaidConnectionTypes.Banking;
}

public static class PlaidConnectionTypes
{
    public const string Banking = "banking";
    public const string Investments = "investments";

    public static string Normalize(string? value) =>
        string.Equals(value, Investments, StringComparison.OrdinalIgnoreCase) ? Investments : Banking;
}

public sealed class PlaidConnectionStatus
{
    public bool Configured { get; set; }
    public string Environment { get; set; } = string.Empty;
    public int TrialItemLimit { get; set; } = 10;
    public IReadOnlyList<PlaidItemSummary> Items { get; set; } = [];
}

public sealed class PlaidItemSummary
{
    public string ItemId { get; set; } = string.Empty;
    public string InstitutionName { get; set; } = string.Empty;
    public string ConnectionType { get; set; } = PlaidConnectionTypes.Banking;
    public DateTime ConnectedAt { get; set; }
    public DateTime? LastSyncedAt { get; set; }
    public string LastError { get; set; } = string.Empty;
}

public sealed class PlaidSyncResult
{
    public string ItemId { get; set; } = string.Empty;
    public int AccountsUpdated { get; set; }
    public int TransactionsAdded { get; set; }
    public int TransactionsModified { get; set; }
    public int TransactionsRemoved { get; set; }
    public int HoldingsUpdated { get; set; }
    public string UpdateStatus { get; set; } = string.Empty;
}

public sealed class PlaidAccountImport
{
    public string AccountId { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Institution { get; set; } = string.Empty;
    public string Type { get; set; } = AccountTypes.Asset;
    public string Classification { get; set; } = AccountClassifications.Other;
    public decimal Balance { get; set; }
}

public sealed class PlaidFinanceSync
{
    public string ItemId { get; set; } = string.Empty;
    public IReadOnlyList<PlaidAccountImport> Accounts { get; set; } = [];
    public IReadOnlyList<TransactionRecord> Added { get; set; } = [];
    public IReadOnlyList<TransactionRecord> Modified { get; set; } = [];
    public IReadOnlyList<string> RemovedTransactionIds { get; set; } = [];
    public IReadOnlyList<InvestmentHoldingRecord> Holdings { get; set; } = [];
    public bool ReplaceInvestmentData { get; set; }
    public DateOnly? InvestmentRangeStart { get; set; }
}
