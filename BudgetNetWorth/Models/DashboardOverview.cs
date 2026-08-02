namespace BudgetNetWorth.Models;

public sealed class DashboardOverview
{
    public decimal MonthSpending { get; set; }
    public decimal PreviousMonthSpending { get; set; }
    public decimal MonthIncome { get; set; }
    public decimal YearSpending { get; set; }
    public decimal YearSpendingExcludingTaxes { get; set; }
    public decimal YearTaxesPaid { get; set; }
    public decimal YearGrossIncome { get; set; }
    public decimal YearSavingsInvestments { get; set; }
    public decimal GrossSavingsRate { get; set; }
    public decimal CashAvailable { get; set; }
    public decimal CurrentNetWorth { get; set; }
    public decimal NetWorthGrowth { get; set; }
    public IReadOnlyList<AccountOverview> Accounts { get; set; } = [];
    public IReadOnlyList<IncomeRecord> RecentIncomeRecords { get; set; } = [];
    public IReadOnlyList<PayrollDeductionRecord> RecentPayrollDeductionRecords { get; set; } = [];
    public IReadOnlyList<SavingsInvestmentRecord> RecentSavingsInvestmentRecords { get; set; } = [];
    public IReadOnlyList<MonthlyPoint> MonthlyCashFlow { get; set; } = [];
    public IReadOnlyList<CategorySpend> SpendingByCategory { get; set; } = [];
    public IReadOnlyList<NetWorthPoint> NetWorthHistory { get; set; } = [];
    public IReadOnlyList<AccountTrajectory> AccountTrajectories { get; set; } = [];
    public IReadOnlyList<TransactionRecord> RecentTransactions { get; set; } = [];
}

public sealed class AccountOverview
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Classification { get; set; } = string.Empty;
    public string Institution { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public decimal CurrentBalance { get; set; }
    public decimal SignedBalance { get; set; }
    public int SnapshotCount { get; set; }
    public DateOnly? LastUpdated { get; set; }
}

public sealed class MonthlyPoint
{
    public string Month { get; set; } = string.Empty;
    public decimal Income { get; set; }
    public decimal Spending { get; set; }
    public decimal Net { get; set; }
}

public sealed class CategorySpend
{
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public sealed class NetWorthPoint
{
    public DateOnly Date { get; set; }
    public decimal Assets { get; set; }
    public decimal Liabilities { get; set; }
    public decimal NetWorth { get; set; }
}

public sealed class AccountTrajectory
{
    public Guid AccountId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public IReadOnlyList<AccountTrajectoryPoint> Points { get; set; } = [];
}

public sealed class AccountTrajectoryPoint
{
    public DateOnly Date { get; set; }
    public decimal Balance { get; set; }
    public decimal SignedBalance { get; set; }
}
