namespace BudgetNetWorth.Models;

public sealed class IncomeRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly Date { get; set; }
    public string Source { get; set; } = string.Empty;
    public decimal GrossIncome { get; set; }
    public decimal FederalTax { get; set; }
    public decimal FicaTax { get; set; }
    public decimal HealthInsurance { get; set; }
    public decimal VisionInsurance { get; set; }
    public decimal DentalInsurance { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public decimal TotalDeductions =>
        FederalTax + FicaTax + HealthInsurance + VisionInsurance + DentalInsurance;

    public decimal NetIncome => GrossIncome;
}

public sealed class PayrollIncomeEntry
{
    public IncomeRecord Income { get; set; } = new();
    public IReadOnlyList<PayrollDeductionRecord> Deductions { get; set; } = [];
    public SavingsInvestmentRecord? RetirementSavings { get; set; }
}
