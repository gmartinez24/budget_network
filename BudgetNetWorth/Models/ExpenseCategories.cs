namespace BudgetNetWorth.Models;

public static class ExpenseCategories
{
    public const string Groceries = "Groceries";
    public const string Gas = "Gas";
    public const string EatingOut = "Total Eating Out";
    public const string TreatingPeople = "Treating People";
    public const string Gifts = "Gifts";
    public const string Entertainment = "Entertainment";
    public const string Travel = "Travel";
    public const string Clothes = "Clothes";
    public const string Fitness = "Fitness";
    public const string CarExpenses = "Car Expenses";
    public const string Taxes = "Taxes";
    public const string Misc = "Misc";
    public const string RentWaterFees = "Rent + Water & Fees";
    public const string Electricity = "Electricity";
    public const string Internet = "Internet";
    public const string Phone = "Phone";
    public const string RentersInsurance = "Renters Insurance";
    public const string CarInsurance = "Car Insurance";
    public const string Subscriptions = "Subscriptions";
    public const string HealthInsurance = "Health Insurance";
    public const string DentalInsurance = "Dental Insurance";
    public const string VisionInsurance = "Vision Insurance";

    public static readonly IReadOnlyList<string> All =
    [
        Groceries,
        Gas,
        EatingOut,
        TreatingPeople,
        Gifts,
        Entertainment,
        Travel,
        Clothes,
        Fitness,
        CarExpenses,
        Taxes,
        Misc,
        RentWaterFees,
        Electricity,
        Internet,
        Phone,
        RentersInsurance,
        CarInsurance,
        Subscriptions,
        HealthInsurance,
        DentalInsurance,
        VisionInsurance
    ];

    public static string Normalize(string category) =>
        All.FirstOrDefault(item => string.Equals(item, category, StringComparison.OrdinalIgnoreCase))
        ?? (string.IsNullOrWhiteSpace(category) ? Misc : category.Trim());
}
