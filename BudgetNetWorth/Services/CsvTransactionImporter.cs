using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BudgetNetWorth.Models;

namespace BudgetNetWorth.Services;

public sealed class CsvTransactionImporter
{
    private static readonly string[] DateHeaders =
    [
        "transaction date", "trans date", "date", "posted date", "post date", "posting date"
    ];

    private static readonly string[] DescriptionHeaders =
    [
        "description", "merchant", "payee", "name", "memo", "details"
    ];

    private static readonly string[] CategoryHeaders =
    [
        "category", "transaction category", "type"
    ];

    private static readonly string[] AmountHeaders =
    [
        "amount", "transaction amount", "debit amount", "credit amount"
    ];

    private static readonly string[] DebitHeaders =
    [
        "debit", "withdrawal", "withdrawals", "charge", "debits"
    ];

    private static readonly string[] CreditHeaders =
    [
        "credit", "deposit", "deposits", "payment", "credits"
    ];

    private static readonly string[] TypeHeaders =
    [
        "type", "transaction type", "transaction"
    ];

    public IReadOnlyList<TransactionRecord> Import(string csv, CsvImportOptions options)
    {
        var rows = CsvReader.Read(csv);
        if (rows.Count < 2)
        {
            return [];
        }

        var headers = rows[0].Select(NormalizeHeader).ToArray();
        var dateIndex = Find(headers, DateHeaders);
        var descriptionIndex = Find(headers, DescriptionHeaders);
        var categoryIndex = Find(headers, CategoryHeaders);
        var amountIndex = Find(headers, AmountHeaders);
        var debitIndex = Find(headers, DebitHeaders);
        var creditIndex = Find(headers, CreditHeaders);
        var typeIndex = Find(headers, TypeHeaders);

        if (dateIndex < 0 || descriptionIndex < 0 || (amountIndex < 0 && debitIndex < 0 && creditIndex < 0))
        {
            return [];
        }

        var imported = new List<TransactionRecord>();

        foreach (var row in rows.Skip(1))
        {
            if (row.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            if (!TryGet(row, dateIndex, out var rawDate) || !TryParseDate(rawDate, out var date))
            {
                continue;
            }

            var description = TryGet(row, descriptionIndex, out var rawDescription)
                ? CleanDescription(rawDescription)
                : "Imported transaction";

            if (!TryBuildAmount(row, amountIndex, debitIndex, creditIndex, typeIndex, options, out var amount))
            {
                continue;
            }

            var category = TryGet(row, categoryIndex, out var rawCategory) && !string.IsNullOrWhiteSpace(rawCategory)
                ? CleanDescription(rawCategory)
                : Categorize(description);
            var rowText = BuildRowText(row);
            var merchant = BuildMerchant(description);
            category = ApplyCategoryRules(category, merchant, description, options.CategoryRules);

            var transaction = new TransactionRecord
            {
                Date = date,
                Description = description,
                Merchant = merchant,
                Category = category,
                Amount = amount,
                TransactionKind = ClassifyTransaction(amount, description, category, rowText),
                AccountName = string.IsNullOrWhiteSpace(options.AccountName) ? "Imported account" : options.AccountName.Trim(),
                Institution = options.Institution.Trim(),
                Source = "CSV",
                ImportedAt = DateTime.UtcNow
            };

            transaction.Fingerprint = CreateFingerprint(transaction);
            imported.Add(transaction);
        }

        return imported;
    }

    private static bool TryBuildAmount(
        IReadOnlyList<string> row,
        int amountIndex,
        int debitIndex,
        int creditIndex,
        int typeIndex,
        CsvImportOptions options,
        out decimal amount)
    {
        amount = 0;

        var debit = 0m;
        var credit = 0m;
        var hasDebit = TryGet(row, debitIndex, out var rawDebit) && TryParseMoney(rawDebit, out debit) && debit != 0;
        var hasCredit = TryGet(row, creditIndex, out var rawCredit) && TryParseMoney(rawCredit, out credit) && credit != 0;

        if (hasDebit || hasCredit)
        {
            amount = Math.Abs(credit) - Math.Abs(debit);
            return true;
        }

        if (!TryGet(row, amountIndex, out var rawAmount) || !TryParseMoney(rawAmount, out amount))
        {
            return false;
        }

        var transactionType = TryGet(row, typeIndex, out var rawType) ? rawType.ToLowerInvariant() : string.Empty;

        if (LooksLikeExpense(transactionType))
        {
            amount = -Math.Abs(amount);
        }
        else if (LooksLikeCredit(transactionType))
        {
            amount = Math.Abs(amount);
        }
        else if (options.TreatPositiveAmountsAsExpenses && amount > 0)
        {
            amount = -amount;
        }

        return amount != 0;
    }

    private static int Find(IReadOnlyList<string> headers, IReadOnlyList<string> candidates)
    {
        for (var index = 0; index < headers.Count; index++)
        {
            if (candidates.Contains(headers[index]))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool TryGet(IReadOnlyList<string> row, int index, out string value)
    {
        value = string.Empty;
        if (index < 0 || index >= row.Count)
        {
            return false;
        }

        value = row[index].Trim();
        return !string.IsNullOrWhiteSpace(value);
    }

    private static bool TryParseDate(string value, out DateOnly date)
    {
        var formats = new[]
        {
            "M/d/yyyy", "MM/dd/yyyy", "M/d/yy", "MM/dd/yy", "yyyy-MM-dd", "yyyy/MM/dd", "MMM d yyyy", "MMM d, yyyy"
        };

        foreach (var format in formats)
        {
            if (DateOnly.TryParseExact(value.Trim(), format, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            {
                return true;
            }
        }

        return DateOnly.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out date)
            || DateOnly.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    private static bool TryParseMoney(string value, out decimal amount)
    {
        value = value.Trim().Replace("$", string.Empty, StringComparison.Ordinal);
        var isParenthesized = value.StartsWith('(') && value.EndsWith(')');
        value = value.Trim('(', ')');

        var styles = NumberStyles.AllowDecimalPoint
            | NumberStyles.AllowThousands
            | NumberStyles.AllowLeadingSign
            | NumberStyles.AllowCurrencySymbol;

        if (!decimal.TryParse(value, styles, CultureInfo.CurrentCulture, out amount)
            && !decimal.TryParse(value, styles, CultureInfo.InvariantCulture, out amount))
        {
            return false;
        }

        if (isParenthesized)
        {
            amount = -amount;
        }

        return true;
    }

    private static string NormalizeHeader(string header) =>
        header.Trim().ToLowerInvariant().Replace("_", " ", StringComparison.Ordinal);

    private static string CleanDescription(string value)
    {
        var normalized = string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(normalized.ToLowerInvariant());
    }

    private static string BuildMerchant(string description)
    {
        var parts = description.Split(['*', '#'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? description : parts[0].Trim();
    }

    private static bool LooksLikeExpense(string transactionType) =>
        ContainsAny(transactionType, "sale", "purchase", "debit", "charge", "fee", "withdrawal");

    private static bool LooksLikeCredit(string transactionType) =>
        ContainsAny(transactionType, "payment", "credit", "refund", "return", "deposit");

    private static bool ContainsAny(string value, params string[] needles) =>
        needles.Any(needle => value.Contains(needle, StringComparison.OrdinalIgnoreCase));

    private static string BuildRowText(IReadOnlyList<string> row) =>
        string.Join(' ', row.Where(value => !string.IsNullOrWhiteSpace(value)));

    private static string ClassifyTransaction(decimal amount, string description, string category, string rowText)
    {
        var text = $"{description} {category} {rowText}";

        if (amount > 0 && LooksLikeCardPayment(text))
        {
            return TransactionKinds.CardPayment;
        }

        if (LooksLikeTransfer(text))
        {
            return TransactionKinds.Transfer;
        }

        if (amount > 0 && ContainsAny(text, "refund", "return", "reversal", "adjustment credit", "statement credit"))
        {
            return TransactionKinds.Refund;
        }

        return amount < 0 ? TransactionKinds.Expense : TransactionKinds.Income;
    }

    private static bool LooksLikeCardPayment(string text) =>
        ContainsAny(
            text,
            "payment made",
            "thank you",
            "mobile payment",
            "online payment",
            "internet payment",
            "automatic payment",
            "autopay",
            "auto pay",
            "cardmember payment",
            "payment received",
            "payment -",
            "payment from",
            "payment by",
            "ach payment");

    private static bool LooksLikeTransfer(string text) =>
        ContainsAny(text, "transfer from", "transfer to", "online transfer", "xfer");

    private static string ApplyCategoryRules(
        string currentCategory,
        string merchant,
        string description,
        IReadOnlyList<CategoryRule> rules)
    {
        if (rules.Count == 0)
        {
            return currentCategory;
        }

        var match = rules
            .Where(rule => !string.IsNullOrWhiteSpace(rule.MatchText)
                && !string.IsNullOrWhiteSpace(rule.Category)
                && RuleMatches(rule, merchant, description))
            .OrderByDescending(rule => NormalizeRuleText(rule.MatchText).Length)
            .FirstOrDefault();

        return match?.Category ?? currentCategory;
    }

    private static bool RuleMatches(CategoryRule rule, string merchant, string description)
    {
        var matchText = NormalizeRuleText(rule.MatchText);
        if (string.IsNullOrWhiteSpace(matchText))
        {
            return false;
        }

        var text = CategoryRuleTargets.Normalize(rule.MatchTarget) switch
        {
            CategoryRuleTargets.Merchant => NormalizeRuleText(merchant),
            CategoryRuleTargets.Description => NormalizeRuleText(description),
            _ => NormalizeRuleText($"{merchant} {description}")
        };

        return text.Contains(matchText, StringComparison.Ordinal);
    }

    public static string NormalizeRuleText(string value)
    {
        var normalized = new string(value
            .ToLowerInvariant()
            .Select(character => char.IsLetterOrDigit(character) ? character : ' ')
            .ToArray());

        return string.Join(' ', normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string Categorize(string description)
    {
        var text = description.ToLowerInvariant();

        if (ContainsAny(text, "grocery", "market", "kroger", "safeway", "trader joe", "whole foods", "aldi", "costco", "heb ", "h-e-b", "sprouts"))
        {
            return ExpenseCategories.Groceries;
        }

        if (ContainsAny(text, "restaurant", "cafe", "coffee", "starbucks", "doordash", "uber eats", "chipotle", "mcdonald", "taco", "pizza", "thai", "burger", "bar ", "brewery"))
        {
            return ExpenseCategories.EatingOut;
        }

        if (ContainsAny(text, "shell", "exxon", "chevron", "bp ", "gas", "fuel", "circle k", "valero", "texaco", "quiktrip", "7-eleven"))
        {
            return ExpenseCategories.Gas;
        }

        if (ContainsAny(text, "netflix", "spotify", "hulu", "apple.com", "amazon prime", "disney"))
        {
            return ExpenseCategories.Subscriptions;
        }

        if (ContainsAny(text, "gym", "fitness", "planet fitness", "lifetime", "orange theory", "crossfit", "yoga"))
        {
            return ExpenseCategories.Fitness;
        }

        if (ContainsAny(text, "airline", "hotel", "airbnb", "vrbo", "southwest", "delta", "united airlines", "american airlines", "lyft", "uber trip"))
        {
            return ExpenseCategories.Travel;
        }

        if (ContainsAny(text, "cinema", "movie", "theatre", "theater", "concert", "ticketmaster", "steam", "xbox", "playstation"))
        {
            return ExpenseCategories.Entertainment;
        }

        if (ContainsAny(text, "clothing", "apparel", "old navy", "gap", "nike", "adidas", "lululemon", "zara", "hm.com"))
        {
            return ExpenseCategories.Clothes;
        }

        if (ContainsAny(text, "auto", "mechanic", "tire", "oil change", "car wash", "parking", "toll", "registration", "dmv"))
        {
            return ExpenseCategories.CarExpenses;
        }

        if (ContainsAny(text, "renters insurance"))
        {
            return ExpenseCategories.RentersInsurance;
        }

        if (ContainsAny(text, "car insurance", "auto insurance", "geico", "progressive", "state farm", "allstate"))
        {
            return ExpenseCategories.CarInsurance;
        }

        if (ContainsAny(text, "health insurance", "medical insurance"))
        {
            return ExpenseCategories.HealthInsurance;
        }

        if (ContainsAny(text, "dental insurance"))
        {
            return ExpenseCategories.DentalInsurance;
        }

        if (ContainsAny(text, "vision insurance"))
        {
            return ExpenseCategories.VisionInsurance;
        }

        if (ContainsAny(text, "electric", "electricity", "power bill", "utility electric"))
        {
            return ExpenseCategories.Electricity;
        }

        if (ContainsAny(text, "internet", "comcast", "xfinity", "spectrum", "fiber"))
        {
            return ExpenseCategories.Internet;
        }

        if (ContainsAny(text, "phone", "verizon", "at&t", "att ", "t-mobile", "tmobile"))
        {
            return ExpenseCategories.Phone;
        }

        if (ContainsAny(text, "rent", "water bill", "utility water"))
        {
            return ExpenseCategories.RentWaterFees;
        }

        if (ContainsAny(text, "pharmacy", "doctor", "clinic", "hospital", "cvs", "walgreens"))
        {
            return ExpenseCategories.Misc;
        }

        if (ContainsAny(text, "payment", "autopay", "thank you", "refund", "credit"))
        {
            return "Payments & Credits";
        }

        if (ContainsAny(text, "gift", "flowers", "hallmark"))
        {
            return ExpenseCategories.Gifts;
        }

        return ExpenseCategories.Misc;
    }

    public static string CreateFingerprint(TransactionRecord transaction)
    {
        var input = string.Join('|',
            transaction.Date,
            transaction.Amount.ToString("0.00", CultureInfo.InvariantCulture),
            transaction.Description.ToUpperInvariant(),
            transaction.AccountName.ToUpperInvariant(),
            transaction.Institution.ToUpperInvariant());

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash);
    }
}

internal static class CsvReader
{
    public static IReadOnlyList<IReadOnlyList<string>> Read(string csv)
    {
        var rows = new List<IReadOnlyList<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var index = 0; index < csv.Length; index++)
        {
            var current = csv[index];

            if (current == '"')
            {
                if (inQuotes && index + 1 < csv.Length && csv[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }

                continue;
            }

            if (current == ',' && !inQuotes)
            {
                row.Add(field.ToString());
                field.Clear();
                continue;
            }

            if ((current == '\n' || current == '\r') && !inQuotes)
            {
                if (current == '\r' && index + 1 < csv.Length && csv[index + 1] == '\n')
                {
                    index++;
                }

                row.Add(field.ToString());
                field.Clear();

                if (row.Any(value => !string.IsNullOrWhiteSpace(value)))
                {
                    rows.Add(row);
                }

                row = [];
                continue;
            }

            field.Append(current);
        }

        row.Add(field.ToString());
        if (row.Any(value => !string.IsNullOrWhiteSpace(value)))
        {
            rows.Add(row);
        }

        return rows;
    }
}
