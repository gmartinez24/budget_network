using BudgetNetWorth.Models;

namespace BudgetNetWorth.Services;

public static class FinanceAnalytics
{
    public static DashboardOverview BuildOverview(FinanceData data)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var currentMonth = new DateOnly(today.Year, today.Month, 1);
        var previousMonth = currentMonth.AddMonths(-1);
        var currentYear = new DateOnly(today.Year, 1, 1);

        var transactions = data.Transactions;
        var currentMonthTransactions = transactions.Where(transaction => IsSameMonth(transaction.Date, currentMonth)).ToList();
        var previousMonthTransactions = transactions.Where(transaction => IsSameMonth(transaction.Date, previousMonth)).ToList();
        var currentYearTransactions = transactions.Where(transaction => transaction.Date >= currentYear && transaction.Date <= today).ToList();
        var payrollDeductions = data.PayrollDeductionRecords;
        var currentMonthPayrollDeductions = payrollDeductions.Where(record => IsSameMonth(record.Date, currentMonth) && record.Date <= today).ToList();
        var previousMonthPayrollDeductions = payrollDeductions.Where(record => IsSameMonth(record.Date, previousMonth)).ToList();
        var currentYearPayrollDeductions = payrollDeductions.Where(record => record.Date >= currentYear && record.Date <= today).ToList();
        var currentMonthIncomeRecords = data.IncomeRecords
            .Where(record => IsSameMonth(record.Date, currentMonth) && record.Date <= today)
            .ToList();
        var currentYearIncomeRecords = data.IncomeRecords.Where(record => record.Date >= currentYear && record.Date <= today).ToList();
        var currentYearSavingsInvestmentRecords = data.SavingsInvestmentRecords
            .Where(record => record.Date >= currentYear && record.Date <= today)
            .ToList();
        var yearGrossIncome = currentYearIncomeRecords.Sum(record => record.GrossIncome);
        var yearSavingsInvestments = currentYearSavingsInvestmentRecords.Sum(record => record.Amount);
        var accountOverview = BuildAccountOverview(data.Accounts);
        var netWorthHistory = BuildNetWorthHistory(data.Accounts);
        var latestNetWorth = netWorthHistory.LastOrDefault();
        var previousNetWorth = netWorthHistory.Count > 1 ? netWorthHistory[^2] : null;

        return new DashboardOverview
        {
            MonthSpending = Spending(currentMonthTransactions, currentMonthPayrollDeductions),
            PreviousMonthSpending = Spending(previousMonthTransactions, previousMonthPayrollDeductions),
            MonthIncome = currentMonthIncomeRecords.Sum(record => record.GrossIncome),
            YearSpending = Spending(currentYearTransactions, currentYearPayrollDeductions),
            YearSpendingExcludingTaxes = SpendingExcludingTaxes(currentYearTransactions, currentYearPayrollDeductions),
            YearTaxesPaid = TaxesPaid(currentYearTransactions, currentYearPayrollDeductions),
            YearGrossIncome = yearGrossIncome,
            YearSavingsInvestments = yearSavingsInvestments,
            GrossSavingsRate = yearGrossIncome == 0 ? 0 : yearSavingsInvestments / yearGrossIncome,
            CashAvailable = accountOverview
                .Where(account => string.Equals(account.Classification, AccountClassifications.Cash, StringComparison.OrdinalIgnoreCase))
                .Sum(account => account.CurrentBalance),
            CurrentNetWorth = latestNetWorth?.NetWorth ?? 0,
            NetWorthGrowth = latestNetWorth is null || previousNetWorth is null
                ? 0
                : latestNetWorth.NetWorth - previousNetWorth.NetWorth,
            Accounts = accountOverview,
            RecentIncomeRecords = data.IncomeRecords
                .OrderByDescending(record => record.Date)
                .Take(6)
                .ToList(),
            RecentPayrollDeductionRecords = data.PayrollDeductionRecords
                .OrderByDescending(record => record.Date)
                .Take(6)
                .ToList(),
            RecentSavingsInvestmentRecords = data.SavingsInvestmentRecords
                .OrderByDescending(record => record.Date)
                .Take(6)
                .ToList(),
            MonthlyCashFlow = BuildMonthlyCashFlow(transactions, data.IncomeRecords, payrollDeductions),
            SpendingByCategory = BuildCategorySpending(transactions, payrollDeductions, currentYear, today),
            NetWorthHistory = netWorthHistory,
            AccountTrajectories = BuildAccountTrajectories(data.Accounts),
            RecentTransactions = transactions
                .OrderByDescending(transaction => transaction.Date)
                .Take(12)
                .ToList()
        };
    }

    private static IReadOnlyList<AccountOverview> BuildAccountOverview(IReadOnlyList<NetWorthAccount> accounts)
    {
        return accounts
            .Select(account =>
            {
                var latest = account.Snapshots
                    .OrderBy(snapshot => snapshot.Date)
                    .LastOrDefault();
                var balance = latest?.Balance ?? 0;

                return new AccountOverview
                {
                    Id = account.Id,
                    Name = account.Name,
                    Type = AccountTypes.Normalize(account.Type),
                    Classification = AccountClassifications.Normalize(account.Classification),
                    Institution = account.Institution,
                    Source = account.Source,
                    CurrentBalance = balance,
                    SignedBalance = SignedBalance(account, balance),
                    SnapshotCount = account.Snapshots.Count,
                    LastUpdated = latest?.Date
                };
            })
            .OrderBy(account => AccountTypes.IsLiability(account.Type))
            .ThenBy(account => account.Name)
            .ToList();
    }

    private static IReadOnlyList<NetWorthPoint> BuildNetWorthHistory(IReadOnlyList<NetWorthAccount> accounts)
    {
        var dates = accounts
            .SelectMany(account => account.Snapshots.Select(snapshot => snapshot.Date))
            .Distinct()
            .OrderBy(date => date)
            .ToList();

        var points = new List<NetWorthPoint>();

        foreach (var date in dates)
        {
            var assets = 0m;
            var liabilities = 0m;

            foreach (var account in accounts)
            {
                var balance = account.Snapshots
                    .Where(snapshot => snapshot.Date <= date)
                    .OrderBy(snapshot => snapshot.Date)
                    .LastOrDefault()
                    ?.Balance;

                if (balance is null)
                {
                    continue;
                }

                if (AccountTypes.IsLiability(account.Type))
                {
                    liabilities += balance.Value;
                }
                else
                {
                    assets += balance.Value;
                }
            }

            points.Add(new NetWorthPoint
            {
                Date = date,
                Assets = assets,
                Liabilities = liabilities,
                NetWorth = assets - liabilities
            });
        }

        return points;
    }

    private static IReadOnlyList<AccountTrajectory> BuildAccountTrajectories(IReadOnlyList<NetWorthAccount> accounts)
    {
        return accounts
            .Where(account => account.Snapshots.Count > 0)
            .Select(account => new AccountTrajectory
            {
                AccountId = account.Id,
                Name = account.Name,
                Type = AccountTypes.Normalize(account.Type),
                Points = account.Snapshots
                    .OrderBy(snapshot => snapshot.Date)
                    .Select(snapshot => new AccountTrajectoryPoint
                    {
                        Date = snapshot.Date,
                        Balance = snapshot.Balance,
                        SignedBalance = SignedBalance(account, snapshot.Balance)
                    })
                    .ToList()
            })
            .ToList();
    }

    private static IReadOnlyList<MonthlyPoint> BuildMonthlyCashFlow(
        IReadOnlyList<TransactionRecord> transactions,
        IReadOnlyList<IncomeRecord> incomeRecords,
        IReadOnlyList<PayrollDeductionRecord> payrollDeductions)
    {
        var start = DateOnly.FromDateTime(DateTime.Today).AddMonths(-5);
        start = new DateOnly(start.Year, start.Month, 1);

        return Enumerable.Range(0, 6)
            .Select(offset => start.AddMonths(offset))
            .Select(month =>
            {
                var monthTransactions = transactions.Where(transaction => IsSameMonth(transaction.Date, month)).ToList();
                var income = incomeRecords
                    .Where(record => IsSameMonth(record.Date, month))
                    .Sum(record => record.GrossIncome);
                var monthPayrollDeductions = payrollDeductions
                    .Where(record => IsSameMonth(record.Date, month))
                    .ToList();
                var spending = Spending(monthTransactions, monthPayrollDeductions);

                return new MonthlyPoint
                {
                    Month = month.ToString("MMM yyyy"),
                    Income = income,
                    Spending = spending,
                    Net = income - spending
                };
            })
            .ToList();
    }

    private static IReadOnlyList<CategorySpend> BuildCategorySpending(
        IReadOnlyList<TransactionRecord> transactions,
        IReadOnlyList<PayrollDeductionRecord> payrollDeductions,
        DateOnly start,
        DateOnly end)
    {
        var transactionSpending = transactions
            .Where(transaction => transaction.Date >= start
                && transaction.Date <= end
                && !IsCashFlowNeutral(transaction)
                && !IsTaxes(transaction.Category)
                && transaction.Amount < 0)
            .Select(transaction => new
            {
                transaction.Category,
                Amount = Math.Abs(transaction.Amount)
            });
        var payrollSpending = payrollDeductions
            .Where(record => record.Date >= start
                && record.Date <= end
                && !IsTaxes(record.Category)
                && record.Amount > 0)
            .Select(record => new
            {
                record.Category,
                record.Amount
            });

        return transactionSpending
            .Concat(payrollSpending)
            .GroupBy(item => item.Category)
            .Select(group => new CategorySpend
            {
                Category = group.Key,
                Amount = group.Sum(item => item.Amount)
            })
            .OrderByDescending(group => group.Amount)
            .Take(8)
            .ToList();
    }

    private static decimal SignedBalance(NetWorthAccount account, decimal balance) =>
        AccountTypes.IsLiability(account.Type) ? -balance : balance;

    private static bool IsSameMonth(DateOnly date, DateOnly month) =>
        date.Year == month.Year && date.Month == month.Month;

    private static bool IsTaxes(string category) =>
        string.Equals(category, ExpenseCategories.Taxes, StringComparison.OrdinalIgnoreCase);

    private static decimal Spending(
        IReadOnlyList<TransactionRecord> transactions,
        IReadOnlyList<PayrollDeductionRecord> payrollDeductions) =>
        transactions
            .Where(transaction => !IsCashFlowNeutral(transaction) && transaction.Amount < 0)
            .Sum(transaction => Math.Abs(transaction.Amount))
        + payrollDeductions
            .Where(record => record.Amount > 0)
            .Sum(record => record.Amount);

    private static decimal SpendingExcludingTaxes(
        IReadOnlyList<TransactionRecord> transactions,
        IReadOnlyList<PayrollDeductionRecord> payrollDeductions) =>
        transactions
            .Where(transaction => !IsCashFlowNeutral(transaction)
                && !IsTaxes(transaction.Category)
                && transaction.Amount < 0)
            .Sum(transaction => Math.Abs(transaction.Amount))
        + payrollDeductions
            .Where(record => !IsTaxes(record.Category) && record.Amount > 0)
            .Sum(record => record.Amount);

    private static decimal TaxesPaid(
        IReadOnlyList<TransactionRecord> transactions,
        IReadOnlyList<PayrollDeductionRecord> payrollDeductions) =>
        transactions
            .Where(transaction => !IsCashFlowNeutral(transaction)
                && IsTaxes(transaction.Category)
                && transaction.Amount < 0)
            .Sum(transaction => Math.Abs(transaction.Amount))
        + payrollDeductions
            .Where(record => IsTaxes(record.Category) && record.Amount > 0)
            .Sum(record => record.Amount);

    private static decimal Income(IReadOnlyList<TransactionRecord> transactions) =>
        transactions
            .Where(transaction => !IsCashFlowNeutral(transaction) && transaction.Amount > 0)
            .Sum(transaction => transaction.Amount);

    private static bool IsCashFlowNeutral(TransactionRecord transaction)
    {
        if (transaction.IsCashFlowNeutral)
        {
            return true;
        }

        var text = $"{transaction.Description} {transaction.Category}";
        return transaction.Amount > 0
            && ContainsAny(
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
                "ach payment");
    }

    private static bool ContainsAny(string value, params string[] needles) =>
        needles.Any(needle => value.Contains(needle, StringComparison.OrdinalIgnoreCase));
}
