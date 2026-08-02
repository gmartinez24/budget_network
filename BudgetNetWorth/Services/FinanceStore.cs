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

    public async Task<PayrollIncomeEntry> AddPayrollIncomeEntryAsync(
        IncomeRecord income,
        IReadOnlyList<PayrollDeductionRecord> deductions,
        SavingsInvestmentRecord? retirementSavings)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            income.Id = income.Id == Guid.Empty ? Guid.NewGuid() : income.Id;
            income.Source = string.IsNullOrWhiteSpace(income.Source) ? "Income" : income.Source.Trim();
            income.CreatedAt = DateTime.UtcNow;
            data.IncomeRecords.Add(income);

            foreach (var deduction in deductions.Where(item => item.Amount > 0))
            {
                deduction.IncomeRecordId = income.Id;
                NormalizePayrollDeduction(deduction);
                data.PayrollDeductionRecords.Add(deduction);
            }

            if (retirementSavings is not null && retirementSavings.Amount > 0)
            {
                retirementSavings.Id = retirementSavings.Id == Guid.Empty ? Guid.NewGuid() : retirementSavings.Id;
                retirementSavings.IncomeRecordId = income.Id;
                retirementSavings.AccountName = "401k";
                retirementSavings.Category = "Retirement";
                retirementSavings.Description = string.IsNullOrWhiteSpace(retirementSavings.Description)
                    ? $"{income.Source} 401k contribution"
                    : retirementSavings.Description.Trim();
                retirementSavings.CreatedAt = DateTime.UtcNow;
                data.SavingsInvestmentRecords.Add(retirementSavings);
            }

            data.IncomeRecords = data.IncomeRecords
                .OrderByDescending(item => item.Date)
                .ThenBy(item => item.Source)
                .ToList();
            data.PayrollDeductionRecords = data.PayrollDeductionRecords
                .OrderByDescending(item => item.Date)
                .ThenBy(item => item.Description)
                .ToList();
            data.SavingsInvestmentRecords = data.SavingsInvestmentRecords
                .OrderByDescending(item => item.Date)
                .ThenBy(item => item.AccountName)
                .ToList();

            await SaveCoreAsync(data);
            return new PayrollIncomeEntry
            {
                Income = income,
                Deductions = deductions.Where(item => item.Amount > 0).ToList(),
                RetirementSavings = retirementSavings?.Amount > 0 ? retirementSavings : null
            };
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
                data.PayrollDeductionRecords.RemoveAll(record => record.IncomeRecordId == id);
                data.SavingsInvestmentRecords.RemoveAll(record => record.IncomeRecordId == id);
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

    public async Task<PlaidSyncResult> ApplyPlaidSyncAsync(PlaidFinanceSync sync)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var today = DateOnly.FromDateTime(DateTime.Today);

            foreach (var incoming in sync.Accounts)
            {
                var account = data.Accounts.FirstOrDefault(item =>
                    string.Equals(item.ExternalAccountId, incoming.AccountId, StringComparison.Ordinal));

                if (account is null)
                {
                    account = new NetWorthAccount
                    {
                        ExternalAccountId = incoming.AccountId,
                        ExternalItemId = sync.ItemId,
                        Source = "Plaid"
                    };
                    data.Accounts.Add(account);
                }

                account.Name = incoming.Name.Trim();
                account.Type = AccountTypes.Normalize(incoming.Type);
                account.Classification = AccountClassifications.Normalize(incoming.Classification);
                account.Institution = incoming.Institution.Trim();
                account.ExternalItemId = sync.ItemId;
                account.Source = "Plaid";

                var snapshot = account.Snapshots.FirstOrDefault(item => item.Date == today);
                if (snapshot is null)
                {
                    account.Snapshots.Add(new AccountSnapshot
                    {
                        Date = today,
                        Balance = Math.Abs(incoming.Balance)
                    });
                }
                else
                {
                    snapshot.Balance = Math.Abs(incoming.Balance);
                }

                account.Snapshots = account.Snapshots.OrderBy(item => item.Date).ToList();
            }

            var removedIds = sync.RemovedTransactionIds.ToHashSet(StringComparer.Ordinal);
            var removed = data.Transactions.RemoveAll(transaction =>
                !string.IsNullOrWhiteSpace(transaction.ExternalTransactionId)
                && removedIds.Contains(transaction.ExternalTransactionId));

            if (sync.ReplaceInvestmentData)
            {
                var accountIds = sync.Accounts.Select(account => account.AccountId).ToHashSet(StringComparer.Ordinal);
                var incomingIds = sync.Added
                    .Concat(sync.Modified)
                    .Select(transaction => transaction.ExternalTransactionId)
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .ToHashSet(StringComparer.Ordinal);
                removed += data.Transactions.RemoveAll(transaction =>
                    string.Equals(transaction.Source, "Plaid Investments", StringComparison.Ordinal)
                    && accountIds.Contains(transaction.ExternalAccountId)
                    && (sync.InvestmentRangeStart is null || transaction.Date >= sync.InvestmentRangeStart)
                    && !incomingIds.Contains(transaction.ExternalTransactionId));

                data.InvestmentHoldings ??= [];
                data.InvestmentHoldings.RemoveAll(holding =>
                    string.Equals(holding.ExternalItemId, sync.ItemId, StringComparison.Ordinal));
                data.InvestmentHoldings.AddRange(sync.Holdings);
                data.InvestmentHoldings = data.InvestmentHoldings
                    .OrderBy(holding => holding.Institution)
                    .ThenBy(holding => holding.AccountName)
                    .ThenBy(holding => holding.SecurityName)
                    .ToList();
            }

            var modified = 0;
            var added = 0;
            foreach (var incoming in sync.Modified)
            {
                var existing = data.Transactions.FirstOrDefault(transaction =>
                    string.Equals(transaction.ExternalTransactionId, incoming.ExternalTransactionId, StringComparison.Ordinal));
                if (existing is null)
                {
                    NormalizeImportedTransaction(incoming);
                    ApplyCategoryRules(data.CategoryRules, incoming);
                    data.Transactions.Add(incoming);
                    added++;
                    continue;
                }

                CopyPlaidTransaction(existing, incoming, preserveCategory: true);
                modified++;
            }

            foreach (var incoming in sync.Added)
            {
                var existing = data.Transactions.FirstOrDefault(transaction =>
                    string.Equals(transaction.ExternalTransactionId, incoming.ExternalTransactionId, StringComparison.Ordinal));
                if (existing is not null)
                {
                    CopyPlaidTransaction(existing, incoming, preserveCategory: true);
                    modified++;
                    continue;
                }

                NormalizeImportedTransaction(incoming);
                ApplyCategoryRules(data.CategoryRules, incoming);
                data.Transactions.Add(incoming);
                added++;
            }

            data.Accounts = data.Accounts
                .OrderBy(account => AccountTypes.IsLiability(account.Type))
                .ThenBy(account => account.Name)
                .ToList();
            data.Transactions = data.Transactions
                .OrderByDescending(transaction => transaction.Date)
                .ThenBy(transaction => transaction.Description)
                .ToList();

            await SaveCoreAsync(data);
            return new PlaidSyncResult
            {
                ItemId = sync.ItemId,
                AccountsUpdated = sync.Accounts.Count,
                TransactionsAdded = added,
                TransactionsModified = modified,
                TransactionsRemoved = removed,
                HoldingsUpdated = sync.Holdings.Count
            };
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

    public async Task<SavingsGoal> UpsertSavingsGoalAsync(SavingsGoal goal)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var existing = data.SavingsGoals.FirstOrDefault(item => item.Id == goal.Id);
            var validAccountIds = data.Accounts
                .Where(account => !AccountTypes.IsLiability(account.Type))
                .Select(account => account.Id)
                .ToHashSet();

            goal.Name = goal.Name.Trim();
            goal.Notes = goal.Notes?.Trim() ?? string.Empty;
            goal.LinkedAccountIds = goal.LinkedAccountIds
                .Where(validAccountIds.Contains)
                .Distinct()
                .ToList();

            if (existing is null)
            {
                goal.Id = goal.Id == Guid.Empty ? Guid.NewGuid() : goal.Id;
                goal.CreatedAt = DateTime.UtcNow;
                goal.Milestones = [];
                goal.Contributions = [];
                data.SavingsGoals.Add(goal);
                existing = goal;
            }
            else
            {
                existing.Name = goal.Name;
                existing.TargetAmount = goal.TargetAmount;
                existing.TargetDate = goal.TargetDate;
                existing.Notes = goal.Notes;
                existing.LinkedAccountIds = goal.LinkedAccountIds;
            }

            data.SavingsGoals = data.SavingsGoals
                .OrderBy(item => item.TargetDate is null)
                .ThenBy(item => item.TargetDate)
                .ThenBy(item => item.Name)
                .ToList();
            await SaveCoreAsync(data);
            return existing;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteSavingsGoalAsync(Guid id)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var removed = data.SavingsGoals.RemoveAll(goal => goal.Id == id) > 0;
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

    public async Task<GoalContribution?> AddGoalContributionAsync(Guid goalId, GoalContribution contribution)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var goal = data.SavingsGoals.FirstOrDefault(item => item.Id == goalId);
            if (goal is null)
            {
                return null;
            }

            contribution.Id = contribution.Id == Guid.Empty ? Guid.NewGuid() : contribution.Id;
            contribution.Note = contribution.Note?.Trim() ?? string.Empty;
            contribution.CreatedAt = DateTime.UtcNow;
            goal.Contributions.Add(contribution);
            goal.Contributions = goal.Contributions
                .OrderByDescending(item => item.Date)
                .ThenByDescending(item => item.CreatedAt)
                .ToList();
            await SaveCoreAsync(data);
            return contribution;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteGoalContributionAsync(Guid goalId, Guid contributionId)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var goal = data.SavingsGoals.FirstOrDefault(item => item.Id == goalId);
            var removed = goal?.Contributions.RemoveAll(item => item.Id == contributionId) > 0;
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

    public async Task<GoalMilestone?> UpsertGoalMilestoneAsync(Guid goalId, GoalMilestone milestone)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var goal = data.SavingsGoals.FirstOrDefault(item => item.Id == goalId);
            if (goal is null)
            {
                return null;
            }

            milestone.Name = milestone.Name.Trim();
            var existing = goal.Milestones.FirstOrDefault(item => item.Id == milestone.Id);
            if (existing is null)
            {
                milestone.Id = milestone.Id == Guid.Empty ? Guid.NewGuid() : milestone.Id;
                goal.Milestones.Add(milestone);
                existing = milestone;
            }
            else
            {
                existing.Name = milestone.Name;
                existing.TargetAmount = milestone.TargetAmount;
            }

            goal.Milestones = goal.Milestones
                .OrderBy(item => item.TargetAmount)
                .ToList();
            await SaveCoreAsync(data);
            return existing;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteGoalMilestoneAsync(Guid goalId, Guid milestoneId)
    {
        await _gate.WaitAsync();
        try
        {
            var data = await LoadCoreAsync();
            var goal = data.SavingsGoals.FirstOrDefault(item => item.Id == goalId);
            var removed = goal?.Milestones.RemoveAll(item => item.Id == milestoneId) > 0;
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
        data.SavingsGoals ??= [];
        data.CategoryRules ??= [];

        foreach (var goal in data.SavingsGoals)
        {
            goal.Name = goal.Name?.Trim() ?? string.Empty;
            goal.Notes = goal.Notes?.Trim() ?? string.Empty;
            goal.LinkedAccountIds ??= [];
            goal.Milestones ??= [];
            goal.Contributions ??= [];
        }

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
        transaction.Fingerprint = string.IsNullOrWhiteSpace(transaction.ExternalTransactionId)
            ? CsvTransactionImporter.CreateFingerprint(transaction)
            : $"plaid:{transaction.ExternalTransactionId}";
    }

    private static void CopyPlaidTransaction(
        TransactionRecord target,
        TransactionRecord source,
        bool preserveCategory)
    {
        var category = target.Category;
        target.Date = source.Date;
        target.Description = source.Description;
        target.Merchant = source.Merchant;
        target.Amount = source.Amount;
        target.TransactionKind = source.TransactionKind;
        target.AccountName = source.AccountName;
        target.Institution = source.Institution;
        target.Source = string.IsNullOrWhiteSpace(source.Source) ? "Plaid" : source.Source;
        target.ExternalTransactionId = source.ExternalTransactionId;
        target.ExternalAccountId = source.ExternalAccountId;
        target.Pending = source.Pending;
        target.Fingerprint = $"plaid:{source.ExternalTransactionId}";
        if (!preserveCategory)
        {
            target.Category = source.Category;
        }
        else
        {
            target.Category = category;
        }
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
