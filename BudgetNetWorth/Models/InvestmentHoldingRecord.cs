namespace BudgetNetWorth.Models;

public sealed class InvestmentHoldingRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ExternalItemId { get; set; } = string.Empty;
    public string ExternalAccountId { get; set; } = string.Empty;
    public string ExternalSecurityId { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public string Institution { get; set; } = string.Empty;
    public string SecurityName { get; set; } = string.Empty;
    public string TickerSymbol { get; set; } = string.Empty;
    public string SecurityType { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal Value { get; set; }
    public decimal? CostBasis { get; set; }
    public DateOnly? PriceAsOf { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
