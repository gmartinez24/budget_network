namespace BudgetNetWorth.Models;

public static class TransactionKinds
{
    public const string Expense = "Expense";
    public const string Income = "Income";
    public const string Refund = "Refund";
    public const string CardPayment = "Card payment";
    public const string Transfer = "Transfer";

    public static bool IsCashFlowNeutral(string? kind) =>
        string.Equals(kind, CardPayment, StringComparison.OrdinalIgnoreCase)
        || string.Equals(kind, Transfer, StringComparison.OrdinalIgnoreCase);
}
