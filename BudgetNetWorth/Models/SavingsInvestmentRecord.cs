namespace BudgetNetWorth.Models;

public sealed class SavingsInvestmentRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? IncomeRecordId { get; set; }
    public DateOnly Date { get; set; }
    public string AccountName { get; set; } = string.Empty;
    public string Category { get; set; } = "Savings";
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
