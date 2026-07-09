namespace BudgetNetWorth.Models;

public sealed class NetWorthSnapshot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public decimal Assets { get; set; }
    public decimal Liabilities { get; set; }
    public decimal NetWorth => Assets - Liabilities;
}
