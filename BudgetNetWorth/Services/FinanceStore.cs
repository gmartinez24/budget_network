using System.Text.Json;
using BudgetNetWorth.Models;

namespace BudgetNetWorth.Services;

public sealed class FinanceStore
{
    private readonly string _dataPath;
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };
    private readonly SemaphoreSlim _gate = new(1, 1);

    public FinanceStore(IWebHostEnvironment environment)
    {
        var dataDirectory = Path.Combine(environment.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dataDirectory);
        _dataPath = Path.Combine(dataDirectory, "finance-data.json");
    }

    public async Task<FinanceData> LoadAsync()
    {
        await _gate.WaitAsync();
        try
        {
            return await LoadCoreAsync();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ImportResult> AddTransactionsAsync(
        IReadOnlyList<TransactionRecord> transactions,
        bool applyCategoryRules = true)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var existing = data.Transactions
                .Select(transaction => transaction.Fingerprint)
                .Where(fingerprint => !string.IsNullOrWhiteSpace(fingerprint))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var added = new List<TransactionRecord>();
            var skipped = 0;

            foreach (var transaction in transactions)
            {
                NormalizeImportedTransaction(transaction);
                if (applyCategoryRules)
                {
                    ApplyCategoryRules(data.CategoryRules, transaction);
                }

                if (!existing.Add(transaction.Fingerprint))
                {
                    skipped++;
                    continue;
                }

                added.Add(transaction);
                data.Transactions.Add(transaction);
            }

            data.Transactions = data.Transactions
                .OrderByDescending(transaction => transaction.Date)
                .ThenBy(transaction => transaction.Description)
                .ToList();

            await SaveCoreAsync(data);

            return new ImportResult
            {
                Imported = added.Count,
                SkippedDuplicates = skipped,
                TotalTransactions = data.Transactions.Count,
                Added = added
            };
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<TransactionRecord> AddTransactionAsync(
        TransactionRecord transaction,
        bool applyCategoryRules = true)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            NormalizeImportedTransaction(transaction);
            if (applyCategoryRules)
            {
                ApplyCategoryRules(data.CategoryRules, transaction);
            }

            data.Transactions.Add(transaction);
            data.Transactions = data.Transactions
                .OrderByDescending(item => item.Date)
                .ThenBy(item => item.Description)
                .ToList();

            await SaveCoreAsync(data);
            return transaction;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IncomeRecord> AddIncomeRecordAsync(IncomeRecord record)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            record.Id = record.Id == Guid.Empty ? Guid.NewGuid() : record.Id;
            record.Source = string.IsNullOrWhiteSpace(record.Source) ? "Income" : record.Source.Trim();
            record.CreatedAt = DateTime.UtcNow;

            data.IncomeRecords.Add(record);
            data.IncomeRecords = data.IncomeRecords
                .OrderByDescending(item => item.Date)
                .ThenBy(item => item.Source)
                .ToList();

            await SaveCoreAsync(data);
            return record;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteIncomeRecordAsync(Guid id)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var removed = data.IncomeRecords.RemoveAll(record => record.Id == id) > 0;
            if (removed)
            {
                await SaveCoreAsync(data);
            }

            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PayrollDeductionRecord> AddPayrollDeductionRecordAsync(PayrollDeductionRecord record)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            NormalizePayrollDeduction(record);

            data.PayrollDeductionRecords.Add(record);
            data.PayrollDeductionRecords = data.PayrollDeductionRecords
                .OrderByDescending(item => item.Date)
                .ThenBy(item => item.Description)
                .ToList();

            await SaveCoreAsync(data);
            return record;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeletePayrollDeductionRecordAsync(Guid id)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var removed = data.PayrollDeductionRecords.RemoveAll(record => record.Id == id) > 0;
            if (removed)
            {
                await SaveCoreAsync(data);
            }

            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<SavingsInvestmentRecord> AddSavingsInvestmentRecordAsync(SavingsInvestmentRecord record)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            record.Id = record.Id == Guid.Empty ? Guid.NewGuid() : record.Id;
            record.AccountName = string.IsNullOrWhiteSpace(record.AccountName) ? "Savings / investment account" : record.AccountName.Trim();
            record.Category = string.IsNullOrWhiteSpace(record.Category) ? "Savings" : record.Category.Trim();
            record.Description = record.Description.Trim();
            record.CreatedAt = DateTime.UtcNow;

            data.SavingsInvestmentRecords.Add(record);
            data.SavingsInvestmentRecords = data.SavingsInvestmentRecords
                .OrderByDescending(item => item.Date)
                .ThenBy(item => item.AccountName)
                .ToList();

            await SaveCoreAsync(data);
            return record;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteSavingsInvestmentRecordAsync(Guid id)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var removed = data.SavingsInvestmentRecords.RemoveAll(record => record.Id == id) > 0;
            if (removed)
            {
                await SaveCoreAsync(data);
            }

            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<NetWorthSnapshot> UpsertSnapshotAsync(NetWorthSnapshot snapshot)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var existing = data.NetWorthSnapshots.FirstOrDefault(item => item.Id == snapshot.Id);

            if (existing is null)
            {
                snapshot.Id = snapshot.Id == Guid.Empty ? Guid.NewGuid() : snapshot.Id;
                data.NetWorthSnapshots.Add(snapshot);
            }
            else
            {
                existing.Date = snapshot.Date;
                existing.Assets = snapshot.Assets;
                existing.Liabilities = snapshot.Liabilities;
            }

            data.NetWorthSnapshots = data.NetWorthSnapshots
                .OrderBy(item => item.Date)
                .ToList();

            await SaveCoreAsync(data);
            return snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<NetWorthAccount> UpsertAccountAsync(NetWorthAccount account)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var existing = data.Accounts.FirstOrDefault(item => item.Id == account.Id);

            if (existing is null)
            {
                account.Id = account.Id == Guid.Empty ? Guid.NewGuid() : account.Id;
                account.Name = account.Name.Trim();
                account.Type = AccountTypes.Normalize(account.Type);
                account.Classification = AccountClassifications.Normalize(account.Classification);
                account.Institution = account.Institution.Trim();
                account.Snapshots = account.Snapshots
                    .OrderBy(snapshot => snapshot.Date)
                    .ToList();
                data.Accounts.Add(account);
            }
            else
            {
                existing.Name = account.Name.Trim();
                existing.Type = AccountTypes.Normalize(account.Type);
                existing.Classification = AccountClassifications.Normalize(account.Classification);
                existing.Institution = account.Institution.Trim();
            }

            data.Accounts = data.Accounts
                .OrderBy(account => AccountTypes.IsLiability(account.Type))
                .ThenBy(account => account.Name)
                .ToList();

            await SaveCoreAsync(data);
            return existing ?? account;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<NetWorthAccount?> UpdateAccountAsync(
        Guid accountId,
        NetWorthAccount updates,
        AccountSnapshot currentSnapshot)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var account = data.Accounts.FirstOrDefault(item => item.Id == accountId);
            if (account is null)
            {
                return null;
            }

            account.Name = updates.Name.Trim();
            account.Type = AccountTypes.Normalize(updates.Type);
            account.Classification = AccountClassifications.Normalize(updates.Classification);
            account.Institution = updates.Institution.Trim();

            var latest = account.Snapshots
                .OrderBy(snapshot => snapshot.Date)
                .LastOrDefault();
            var snapshotForDate = account.Snapshots
                .FirstOrDefault(snapshot => snapshot.Id != latest?.Id && snapshot.Date == currentSnapshot.Date);

            if (latest is null)
            {
                currentSnapshot.Id = currentSnapshot.Id == Guid.Empty ? Guid.NewGuid() : currentSnapshot.Id;
                account.Snapshots.Add(currentSnapshot);
            }
            else if (snapshotForDate is not null)
            {
                snapshotForDate.Balance = currentSnapshot.Balance;
                account.Snapshots.Remove(latest);
            }
            else
            {
                latest.Date = currentSnapshot.Date;
                latest.Balance = currentSnapshot.Balance;
            }

            account.Snapshots = account.Snapshots
                .OrderBy(snapshot => snapshot.Date)
                .ToList();
            data.Accounts = data.Accounts
                .OrderBy(item => AccountTypes.IsLiability(item.Type))
                .ThenBy(item => item.Name)
                .ToList();

            await SaveCoreAsync(data);
            return account;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<AccountSnapshot?> AddAccountSnapshotAsync(Guid accountId, AccountSnapshot snapshot)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var account = data.Accounts.FirstOrDefault(item => item.Id == accountId);
            if (account is null)
            {
                return null;
            }

            snapshot.Id = snapshot.Id == Guid.Empty ? Guid.NewGuid() : snapshot.Id;
            var existingForDate = account.Snapshots.FirstOrDefault(item => item.Date == snapshot.Date);

            if (existingForDate is null)
            {
                account.Snapshots.Add(snapshot);
            }
            else
            {
                existingForDate.Balance = snapshot.Balance;
                snapshot = existingForDate;
            }

            account.Snapshots = account.Snapshots
                .OrderBy(item => item.Date)
                .ToList();

            await SaveCoreAsync(data);
            return snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteTransactionAsync(Guid id)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var removed = data.Transactions.RemoveAll(transaction => transaction.Id == id) > 0;
            if (removed)
            {
                await SaveCoreAsync(data);
            }

            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<CategoryRule?> UpsertCategoryRuleAsync(CategoryRuleRequest request)
    {
        await _gate.WaitAsync();
        try
        {
            var category = request.Category.Trim();
            if (string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(request.MatchText))
            {
                return null;
            }

            var data = await LoadCoreAsync();
            var rule = UpsertCategoryRule(
                data.CategoryRules,
                request.MatchTarget,
                request.MatchText,
                category);

            if (rule is null)
            {
                return null;
            }

            ApplyCategoryRule(data.Transactions, rule);
            await SaveCoreAsync(data);
            return rule;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteCategoryRuleAsync(Guid id)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var removed = data.CategoryRules.RemoveAll(rule => rule.Id == id) > 0;
            if (removed)
            {
                await SaveCoreAsync(data);
            }

            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<CategoryUpdateResult?> UpdateTransactionCategoryAsync(Guid id, CategoryUpdateRequest request)
    {
        await _gate.WaitAsync();
        try
        {
            var category = request.Category.Trim();
            if (string.IsNullOrWhiteSpace(category))
            {
                return null;
            }

            var data = await LoadCoreAsync();
            var transaction = data.Transactions.FirstOrDefault(transaction => transaction.Id == id);
            if (transaction is null)
            {
                return null;
            }

            CategoryRule? rule = null;
            if (request.SaveAsRule)
            {
                var matchTarget = CategoryRuleTargets.Normalize(request.MatchTarget);
                var matchText = string.IsNullOrWhiteSpace(request.MatchText)
                    ? BuildRuleMatchText(transaction, matchTarget)
                    : request.MatchText;

                rule = UpsertCategoryRule(data.CategoryRules, matchTarget, matchText, category);
            }

            var updated = 0;
            foreach (var item in data.Transactions)
            {
                if (item.Id == transaction.Id || (rule is not null && RuleMatches(item, rule)))
                {
                    item.Category = category;
                    updated++;
                }
            }

            await SaveCoreAsync(data);
            return new CategoryUpdateResult
            {
                Transaction = transaction,
                Rule = rule,
                UpdatedTransactions = updated
            };
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<int> ClearTransactionsAsync()
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var removed = data.Transactions.Count;
            if (removed == 0)
            {
                return 0;
            }

            data.Transactions.Clear();
            await SaveCoreAsync(data);
            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteSnapshotAsync(Guid id)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var removed = data.NetWorthSnapshots.RemoveAll(snapshot => snapshot.Id == id) > 0;
            if (removed)
            {
                await SaveCoreAsync(data);
            }

            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteAccountAsync(Guid id)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var removed = data.Accounts.RemoveAll(account => account.Id == id) > 0;
            if (removed)
            {
                await SaveCoreAsync(data);
            }

            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<FinanceData> LoadCoreAsync()
    {
        if (!File.Exists(_dataPath))
        {
            return new FinanceData();
        }

        await using var stream = File.OpenRead(_dataPath);
        var data = await JsonSerializer.DeserializeAsync<FinanceData>(stream, _jsonOptions) ?? new FinanceData();
        NormalizeData(data);
        MigrateLegacySnapshots(data);
        MigrateLegacyPayrollDeductions(data);
        return data;
    }

    private async Task SaveCoreAsync(FinanceData data)
    {
        await using var stream = File.Create(_dataPath);
        await JsonSerializer.SerializeAsync(stream, data, _jsonOptions);
    }

    private static void MigrateLegacySnapshots(FinanceData data)
    {
        if (data.Accounts.Count > 0 || data.NetWorthSnapshots.Count == 0)
        {
            return;
        }

        var assetAccount = new NetWorthAccount
        {
            Name = "Legacy assets",
            Type = AccountTypes.Asset,
            Institution = "Manual snapshots",
            Snapshots = data.NetWorthSnapshots
                .Select(snapshot => new AccountSnapshot
                {
                    Date = snapshot.Date,
                    Balance = snapshot.Assets
                })
                .ToList()
        };

        var liabilityAccount = new NetWorthAccount
        {
            Name = "Legacy liabilities",
            Type = AccountTypes.Liability,
            Institution = "Manual snapshots",
            Snapshots = data.NetWorthSnapshots
                .Select(snapshot => new AccountSnapshot
                {
                    Date = snapshot.Date,
                    Balance = snapshot.Liabilities
                })
                .ToList()
        };

        data.Accounts.Add(assetAccount);
        data.Accounts.Add(liabilityAccount);
    }

    private static void NormalizeData(FinanceData data)
    {
        data.Transactions ??= [];
        data.Accounts ??= [];
        data.NetWorthSnapshots ??= [];
        data.IncomeRecords ??= [];
        data.PayrollDeductionRecords ??= [];
        data.SavingsInvestmentRecords ??= [];
        data.CategoryRules ??= [];

        foreach (var rule in data.CategoryRules)
        {
            rule.MatchTarget = CategoryRuleTargets.Normalize(rule.MatchTarget);
            rule.MatchText = CsvTransactionImporter.NormalizeRuleText(rule.MatchText);
            rule.Category = string.IsNullOrWhiteSpace(rule.Category) ? ExpenseCategories.Misc : rule.Category.Trim();
        }

        foreach (var account in data.Accounts)
        {
            account.Name = account.Name.Trim();
            account.Type = AccountTypes.Normalize(account.Type);
            account.Classification = AccountClassifications.Normalize(account.Classification);
            account.Institution = account.Institution?.Trim() ?? string.Empty;
            account.Snapshots ??= [];
        }
    }

    private static void MigrateLegacyPayrollDeductions(FinanceData data)
    {
        if (data.LegacyPayrollDeductionsMigrated)
        {
            return;
        }

        foreach (var income in data.IncomeRecords)
        {
            AddLegacyDeduction(data, income, income.FederalTax, "Federal tax", ExpenseCategories.Taxes);
            AddLegacyDeduction(data, income, income.FicaTax, "FICA tax", ExpenseCategories.Taxes);
            AddLegacyDeduction(data, income, income.HealthInsurance, "Health insurance", ExpenseCategories.HealthInsurance);
            AddLegacyDeduction(data, income, income.DentalInsurance, "Dental insurance", ExpenseCategories.DentalInsurance);
            AddLegacyDeduction(data, income, income.VisionInsurance, "Vision insurance", ExpenseCategories.VisionInsurance);
        }

        data.PayrollDeductionRecords = data.PayrollDeductionRecords
            .OrderByDescending(item => item.Date)
            .ThenBy(item => item.Description)
            .ToList();
        data.LegacyPayrollDeductionsMigrated = true;
    }

    private static void AddLegacyDeduction(
        FinanceData data,
        IncomeRecord income,
        decimal amount,
        string description,
        string category)
    {
        if (amount <= 0)
        {
            return;
        }

        data.PayrollDeductionRecords.Add(new PayrollDeductionRecord
        {
            Date = income.Date,
            Description = description,
            Category = category,
            Amount = amount,
            Source = string.IsNullOrWhiteSpace(income.Source) ? "Payroll" : income.Source,
            CreatedAt = income.CreatedAt
        });
    }

    private static void NormalizePayrollDeduction(PayrollDeductionRecord record)
    {
        record.Id = record.Id == Guid.Empty ? Guid.NewGuid() : record.Id;
        record.Description = string.IsNullOrWhiteSpace(record.Description) ? "Payroll deduction" : record.Description.Trim();
        record.Category = ExpenseCategories.Normalize(record.Category);
        record.Source = string.IsNullOrWhiteSpace(record.Source) ? "Payroll" : record.Source.Trim();
        record.CreatedAt = DateTime.UtcNow;
    }

    private static void NormalizeImportedTransaction(TransactionRecord transaction)
    {
        transaction.Id = transaction.Id == Guid.Empty ? Guid.NewGuid() : transaction.Id;
        transaction.Description = string.IsNullOrWhiteSpace(transaction.Description)
            ? "Imported transaction"
            : transaction.Description.Trim();
        transaction.Merchant = string.IsNullOrWhiteSpace(transaction.Merchant)
            ? transaction.Description
            : transaction.Merchant.Trim();
        transaction.Category = string.IsNullOrWhiteSpace(transaction.Category)
            ? ExpenseCategories.Misc
            : transaction.Category.Trim();
        transaction.TransactionKind = string.IsNullOrWhiteSpace(transaction.TransactionKind)
            ? (transaction.Amount < 0 ? TransactionKinds.Expense : TransactionKinds.Income)
            : transaction.TransactionKind.Trim();
        transaction.AccountName = string.IsNullOrWhiteSpace(transaction.AccountName)
            ? "Imported account"
            : transaction.AccountName.Trim();
        transaction.Institution = string.IsNullOrWhiteSpace(transaction.Institution)
            ? string.Empty
            : transaction.Institution.Trim();
        transaction.Source = string.IsNullOrWhiteSpace(transaction.Source) ? "CSV" : transaction.Source.Trim();
        transaction.ImportedAt = transaction.ImportedAt == default ? DateTime.UtcNow : transaction.ImportedAt;
        transaction.Fingerprint = CsvTransactionImporter.CreateFingerprint(transaction);
    }

    private static void ApplyCategoryRules(IReadOnlyList<CategoryRule> rules, TransactionRecord transaction)
    {
        if (rules.Count == 0)
        {
            return;
        }

        var rule = rules
            .Where(rule => !string.IsNullOrWhiteSpace(rule.MatchText)
                && !string.IsNullOrWhiteSpace(rule.Category)
                && RuleMatches(transaction, rule))
            .OrderByDescending(rule => CsvTransactionImporter.NormalizeRuleText(rule.MatchText).Length)
            .FirstOrDefault();

        if (rule is not null)
        {
            transaction.Category = rule.Category;
        }
    }

    private static void ApplyCategoryRule(IEnumerable<TransactionRecord> transactions, CategoryRule rule)
    {
        foreach (var transaction in transactions.Where(transaction => RuleMatches(transaction, rule)))
        {
            transaction.Category = rule.Category;
        }
    }

    private static string BuildRuleMatchText(TransactionRecord transaction, string matchTarget)
    {
        var preferred = matchTarget switch
        {
            CategoryRuleTargets.Description => transaction.Description,
            CategoryRuleTargets.Merchant => string.IsNullOrWhiteSpace(transaction.Merchant)
                ? transaction.Description
                : transaction.Merchant,
            _ => string.IsNullOrWhiteSpace(transaction.Merchant)
                ? transaction.Description
                : transaction.Merchant
        };

        return CsvTransactionImporter.NormalizeRuleText(preferred);
    }

    private static CategoryRule? UpsertCategoryRule(
        List<CategoryRule> rules,
        string matchTarget,
        string matchText,
        string category)
    {
        matchTarget = CategoryRuleTargets.Normalize(matchTarget);
        matchText = CsvTransactionImporter.NormalizeRuleText(matchText);
        category = category.Trim();

        if (string.IsNullOrWhiteSpace(matchText))
        {
            return null;
        }

        var rule = rules.FirstOrDefault(item =>
            string.Equals(CategoryRuleTargets.Normalize(item.MatchTarget), matchTarget, StringComparison.OrdinalIgnoreCase)
            && string.Equals(CsvTransactionImporter.NormalizeRuleText(item.MatchText), matchText, StringComparison.Ordinal));

        if (rule is null)
        {
            rule = new CategoryRule
            {
                MatchTarget = matchTarget,
                MatchText = matchText,
                Category = category,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            rules.Add(rule);
            return rule;
        }

        rule.MatchTarget = matchTarget;
        rule.MatchText = matchText;
        rule.Category = category;
        rule.UpdatedAt = DateTime.UtcNow;
        return rule;
    }

    private static bool RuleMatches(TransactionRecord transaction, CategoryRule rule)
    {
        var matchText = CsvTransactionImporter.NormalizeRuleText(rule.MatchText);
        if (string.IsNullOrWhiteSpace(matchText))
        {
            return false;
        }

        var text = CategoryRuleTargets.Normalize(rule.MatchTarget) switch
        {
            CategoryRuleTargets.Merchant => CsvTransactionImporter.NormalizeRuleText(transaction.Merchant),
            CategoryRuleTargets.Description => CsvTransactionImporter.NormalizeRuleText(transaction.Description),
            _ => CsvTransactionImporter.NormalizeRuleText($"{transaction.Merchant} {transaction.Description}")
        };

        return text.Contains(matchText, StringComparison.Ordinal);
    }
}
