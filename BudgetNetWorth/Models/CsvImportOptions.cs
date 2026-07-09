namespace BudgetNetWorth.Models;

public sealed class CsvImportOptions
{
    public string Institution { get; set; } = string.Empty;
    public string AccountName { get; set; } = "Imported account";
    public bool TreatPositiveAmountsAsExpenses { get; set; } = true;
    public IReadOnlyList<CategoryRule> CategoryRules { get; set; } = [];
}
