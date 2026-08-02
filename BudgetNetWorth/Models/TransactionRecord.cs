namespace BudgetNetWorth.Models;

public sealed class TransactionRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly Date { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Merchant { get; set; } = string.Empty;
    public string Category { get; set; } = "Uncategorized";
    public decimal Amount { get; set; }
    public string TransactionKind { get; set; } = TransactionKinds.Expense;
    public bool IsCashFlowNeutral => TransactionKinds.IsCashFlowNeutral(TransactionKind);
    public string AccountName { get; set; } = "Imported account";
    public string Institution { get; set; } = string.Empty;
    public string Source { get; set; } = "CSV";
    public string ExternalTransactionId { get; set; } = string.Empty;
    public string ExternalAccountId { get; set; } = string.Empty;
    public bool Pending { get; set; }
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
    public string Fingerprint { get; set; } = string.Empty;
}
