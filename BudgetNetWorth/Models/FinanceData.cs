namespace BudgetNetWorth.Models;

public sealed class FinanceData
{
    public List<TransactionRecord> Transactions { get; set; } = [];
    public List<NetWorthAccount> Accounts { get; set; } = [];
    public List<NetWorthSnapshot> NetWorthSnapshots { get; set; } = [];
    public List<IncomeRecord> IncomeRecords { get; set; } = [];
    public List<PayrollDeductionRecord> PayrollDeductionRecords { get; set; } = [];
    public List<SavingsInvestmentRecord> SavingsInvestmentRecords { get; set; } = [];
    public List<InvestmentHoldingRecord> InvestmentHoldings { get; set; } = [];
    public List<SavingsGoal> SavingsGoals { get; set; } = [];
    public List<CategoryRule> CategoryRules { get; set; } = [];
    public bool LegacyPayrollDeductionsMigrated { get; set; }
}
