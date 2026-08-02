namespace BudgetNetWorth.Models;

public sealed class PayrollDeductionRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? IncomeRecordId { get; set; }
    public DateOnly Date { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = ExpenseCategories.Misc;
    public decimal Amount { get; set; }
    public string Source { get; set; } = "Payroll";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
