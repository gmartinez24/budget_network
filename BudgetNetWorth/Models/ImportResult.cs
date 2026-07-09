namespace BudgetNetWorth.Models;

public sealed class ImportResult
{
    public int Imported { get; set; }
    public int SkippedDuplicates { get; set; }
    public int TotalTransactions { get; set; }
    public IReadOnlyList<TransactionRecord> Added { get; set; } = [];
}

public sealed class ImportPreviewResult
{
    public int Count { get; set; }
    public IReadOnlyList<TransactionRecord> Transactions { get; set; } = [];
}

public sealed class ImportCommitRequest
{
    public IReadOnlyList<TransactionRecord> Transactions { get; set; } = [];
}
