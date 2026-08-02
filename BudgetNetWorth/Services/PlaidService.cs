using BudgetNetWorth.Models;

namespace BudgetNetWorth.Services;

public sealed class PlaidService
{
    private readonly PlaidClient _client;
    private readonly PlaidItemStore _itemStore;
    private readonly FinanceStore _financeStore;

    public PlaidService(PlaidClient client, PlaidItemStore itemStore, FinanceStore financeStore)
    {
        _client = client;
        _itemStore = itemStore;
        _financeStore = financeStore;
    }

    public async Task<PlaidConnectionStatus> GetStatusAsync()
    {
        var items = await _itemStore.GetAllAsync();
        return new PlaidConnectionStatus
        {
            Configured = _client.IsConfigured,
            Environment = _client.EnvironmentName,
            Items = items
                .OrderBy(item => item.InstitutionName)
                .Select(item => new PlaidItemSummary
                {
                    ItemId = item.ItemId,
                    InstitutionName = item.InstitutionName,
                    ConnectionType = PlaidConnectionTypes.Normalize(item.ConnectionType),
                    ConnectedAt = item.ConnectedAt,
                    LastSyncedAt = item.LastSyncedAt,
                    LastError = item.LastError
                })
                .ToList()
        };
    }

    public Task<string> CreateLinkTokenAsync(
        string connectionType,
        CancellationToken cancellationToken = default) =>
        _client.CreateLinkTokenAsync(PlaidConnectionTypes.Normalize(connectionType), cancellationToken);

    public async Task<PlaidSyncResult> ExchangeAndSyncAsync(
        PlaidExchangeRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.PublicToken))
        {
            throw new ArgumentException("Plaid public token is required.");
        }

        var exchange = await _client.ExchangePublicTokenAsync(request.PublicToken, cancellationToken);
        await _itemStore.UpsertAsync(new PlaidItemRecord
        {
            ItemId = exchange.ItemId,
            AccessToken = exchange.AccessToken,
            InstitutionId = request.InstitutionId?.Trim() ?? string.Empty,
            InstitutionName = string.IsNullOrWhiteSpace(request.InstitutionName)
                ? "Connected institution"
                : request.InstitutionName.Trim(),
            ConnectionType = PlaidConnectionTypes.Normalize(request.ConnectionType),
            ConnectedAt = DateTime.UtcNow
        });

        return await SyncAsync(exchange.ItemId, cancellationToken);
    }

    public async Task<PlaidSyncResult> SyncAsync(string itemId, CancellationToken cancellationToken = default)
    {
        var item = await _itemStore.GetAsync(itemId)
            ?? throw new KeyNotFoundException("Plaid connection was not found.");

        try
        {
            if (PlaidConnectionTypes.Normalize(item.ConnectionType) == PlaidConnectionTypes.Investments)
            {
                return await SyncInvestmentsAsync(item, cancellationToken);
            }

            var apiAccounts = await _client.GetAccountsAsync(item.AccessToken, cancellationToken);
            var accounts = apiAccounts.Select(account => MapAccount(item, account)).ToList();
            var accountLookup = accounts.ToDictionary(account => account.AccountId, StringComparer.Ordinal);
            var updates = await ReadAllTransactionUpdatesAsync(item, accountLookup, cancellationToken);
            var result = await _financeStore.ApplyPlaidSyncAsync(new PlaidFinanceSync
            {
                ItemId = item.ItemId,
                Accounts = accounts,
                Added = updates.Added,
                Modified = updates.Modified,
                RemovedTransactionIds = updates.RemovedTransactionIds
            });
            result.UpdateStatus = updates.UpdateStatus;
            await _itemStore.UpdateSyncAsync(item.ItemId, updates.Cursor, DateTime.UtcNow);
            return result;
        }
        catch (Exception error)
        {
            await _itemStore.UpdateErrorAsync(item.ItemId, FriendlyMessage(error));
            throw;
        }
    }

    private async Task<PlaidSyncResult> SyncInvestmentsAsync(
        PlaidItemRecord item,
        CancellationToken cancellationToken)
    {
        var holdingsResponse = await _client.GetInvestmentHoldingsAsync(item.AccessToken, cancellationToken);
        var accounts = holdingsResponse.Accounts.Select(account => MapAccount(item, account)).ToList();
        var accountLookup = accounts.ToDictionary(account => account.AccountId, StringComparer.Ordinal);
        var securities = holdingsResponse.Securities.ToDictionary(security => security.SecurityId, StringComparer.Ordinal);
        var endDate = DateOnly.FromDateTime(DateTime.Today);
        var startDate = endDate.AddDays(-_client.DaysRequested);
        var transactions = new List<PlaidApiInvestmentTransaction>();
        var offset = 0;

        while (true)
        {
            var page = await _client.GetInvestmentTransactionsPageAsync(
                item.AccessToken,
                startDate,
                endDate,
                offset,
                cancellationToken);
            transactions.AddRange(page.Transactions);
            foreach (var security in page.Securities)
            {
                securities[security.SecurityId] = security;
            }

            offset += page.Transactions.Count;
            if (offset >= page.TotalTransactions || page.Transactions.Count == 0)
            {
                break;
            }
        }

        var removedIds = transactions
            .Select(transaction => transaction.CancelTransactionId)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .ToList();
        var result = await _financeStore.ApplyPlaidSyncAsync(new PlaidFinanceSync
        {
            ItemId = item.ItemId,
            Accounts = accounts,
            Added = transactions.Select(transaction =>
                MapInvestmentTransaction(transaction, accountLookup, securities)).ToList(),
            RemovedTransactionIds = removedIds,
            Holdings = holdingsResponse.Holdings.Select(holding =>
                MapHolding(item, holding, accountLookup, securities)).ToList(),
            ReplaceInvestmentData = true,
            InvestmentRangeStart = startDate
        });
        result.UpdateStatus = "INVESTMENTS_UPDATED";
        await _itemStore.UpdateSyncAsync(item.ItemId, item.Cursor, DateTime.UtcNow);
        return result;
    }

    public async Task RemoveAsync(string itemId, CancellationToken cancellationToken = default)
    {
        var item = await _itemStore.GetAsync(itemId)
            ?? throw new KeyNotFoundException("Plaid connection was not found.");
        await _client.RemoveItemAsync(item.AccessToken, cancellationToken);
        await _itemStore.RemoveAsync(itemId);
    }

    private async Task<PlaidTransactionUpdates> ReadAllTransactionUpdatesAsync(
        PlaidItemRecord item,
        IReadOnlyDictionary<string, PlaidAccountImport> accounts,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var cursor = item.Cursor;
            var added = new List<TransactionRecord>();
            var modified = new List<TransactionRecord>();
            var removed = new List<string>();
            var updateStatus = string.Empty;

            try
            {
                while (true)
                {
                    var page = await _client.GetTransactionsPageAsync(item.AccessToken, cursor, cancellationToken);
                    added.AddRange(page.Added.Select(transaction => MapTransaction(transaction, accounts)));
                    modified.AddRange(page.Modified.Select(transaction => MapTransaction(transaction, accounts)));
                    removed.AddRange(page.RemovedTransactionIds);
                    cursor = page.NextCursor;
                    updateStatus = page.UpdateStatus;
                    if (!page.HasMore)
                    {
                        return new PlaidTransactionUpdates(added, modified, removed, cursor, updateStatus);
                    }
                }
            }
            catch (PlaidApiException error) when (
                error.Code == "TRANSACTIONS_SYNC_MUTATION_DURING_PAGINATION" && attempt == 0)
            {
                // Plaid requires restarting the full page loop from the original saved cursor.
            }
        }

        throw new InvalidOperationException("Plaid transactions changed repeatedly during sync. Try syncing again.");
    }

    private static PlaidAccountImport MapAccount(PlaidItemRecord item, PlaidApiAccount account)
    {
        var isLiability = account.Type is "credit" or "loan" || account.Balance < 0;
        var classification = account.Type switch
        {
            "depository" => AccountClassifications.Cash,
            "credit" => AccountClassifications.CreditCard,
            "loan" => AccountClassifications.Loan,
            "investment" when IsRetirementSubtype(account.Subtype) => AccountClassifications.Retirement,
            "investment" => AccountClassifications.Investment,
            _ => AccountClassifications.Other
        };
        var baseName = string.IsNullOrWhiteSpace(account.OfficialName) ? account.Name : account.OfficialName;
        var name = string.IsNullOrWhiteSpace(account.Mask) ? baseName : $"{baseName} •{account.Mask}";

        return new PlaidAccountImport
        {
            AccountId = account.AccountId,
            ItemId = item.ItemId,
            Name = string.IsNullOrWhiteSpace(name) ? "Plaid account" : name,
            Institution = item.InstitutionName,
            Type = isLiability ? AccountTypes.Liability : AccountTypes.Asset,
            Classification = classification,
            Balance = Math.Abs(account.Balance)
        };
    }

    private static TransactionRecord MapTransaction(
        PlaidApiTransaction transaction,
        IReadOnlyDictionary<string, PlaidAccountImport> accounts)
    {
        accounts.TryGetValue(transaction.AccountId, out var account);
        var amount = -transaction.Amount;
        return new TransactionRecord
        {
            Date = DateOnly.Parse(transaction.Date),
            Description = string.IsNullOrWhiteSpace(transaction.Name) ? "Plaid transaction" : transaction.Name,
            Merchant = string.IsNullOrWhiteSpace(transaction.MerchantName)
                ? transaction.Name
                : transaction.MerchantName,
            Category = MapCategory(transaction.PrimaryCategory, transaction.DetailedCategory),
            Amount = amount,
            TransactionKind = MapTransactionKind(amount, transaction.PrimaryCategory, transaction.DetailedCategory),
            AccountName = account?.Name ?? "Plaid account",
            Institution = account?.Institution ?? string.Empty,
            Source = "Plaid",
            ExternalTransactionId = transaction.TransactionId,
            ExternalAccountId = transaction.AccountId,
            Pending = transaction.Pending,
            ImportedAt = DateTime.UtcNow
        };
    }

    private static InvestmentHoldingRecord MapHolding(
        PlaidItemRecord item,
        PlaidApiHolding holding,
        IReadOnlyDictionary<string, PlaidAccountImport> accounts,
        IReadOnlyDictionary<string, PlaidApiSecurity> securities)
    {
        accounts.TryGetValue(holding.AccountId, out var account);
        securities.TryGetValue(holding.SecurityId, out var security);
        return new InvestmentHoldingRecord
        {
            ExternalItemId = item.ItemId,
            ExternalAccountId = holding.AccountId,
            ExternalSecurityId = holding.SecurityId,
            AccountName = account?.Name ?? "Investment account",
            Institution = account?.Institution ?? item.InstitutionName,
            SecurityName = string.IsNullOrWhiteSpace(security?.Name) ? "Investment holding" : security.Name,
            TickerSymbol = security?.TickerSymbol ?? string.Empty,
            SecurityType = string.IsNullOrWhiteSpace(security?.Subtype) ? security?.Type ?? string.Empty : security.Subtype,
            Quantity = holding.Quantity,
            Price = holding.Price,
            Value = holding.Value,
            CostBasis = holding.CostBasis,
            PriceAsOf = DateOnly.TryParse(holding.PriceAsOf, out var priceAsOf) ? priceAsOf : null,
            UpdatedAt = DateTime.UtcNow
        };
    }

    private static TransactionRecord MapInvestmentTransaction(
        PlaidApiInvestmentTransaction transaction,
        IReadOnlyDictionary<string, PlaidAccountImport> accounts,
        IReadOnlyDictionary<string, PlaidApiSecurity> securities)
    {
        accounts.TryGetValue(transaction.AccountId, out var account);
        securities.TryGetValue(transaction.SecurityId, out var security);
        var amount = -transaction.Amount;
        var kind = MapInvestmentTransactionKind(transaction);
        var securityName = string.IsNullOrWhiteSpace(security?.Name) ? transaction.Name : security.Name;
        return new TransactionRecord
        {
            Date = DateOnly.Parse(transaction.Date),
            Description = string.IsNullOrWhiteSpace(transaction.Name) ? "Investment activity" : transaction.Name,
            Merchant = string.IsNullOrWhiteSpace(securityName) ? account?.Institution ?? string.Empty : securityName,
            Category = kind switch
            {
                TransactionKinds.Income => "Investment income",
                TransactionKinds.Expense => "Investment fees",
                _ => "Investments"
            },
            Amount = amount,
            TransactionKind = kind,
            AccountName = account?.Name ?? "Investment account",
            Institution = account?.Institution ?? string.Empty,
            Source = "Plaid Investments",
            ExternalTransactionId = transaction.TransactionId,
            ExternalAccountId = transaction.AccountId,
            ImportedAt = DateTime.UtcNow
        };
    }

    private static string MapInvestmentTransactionKind(PlaidApiInvestmentTransaction transaction)
    {
        var type = transaction.Type.ToLowerInvariant();
        var subtype = transaction.Subtype.ToLowerInvariant();
        if (type.Contains("fee") || subtype.Contains("fee"))
        {
            return TransactionKinds.Expense;
        }

        if (type.Contains("income") || subtype.Contains("dividend") || subtype.Contains("interest"))
        {
            return TransactionKinds.Income;
        }

        return TransactionKinds.Transfer;
    }

    private static string MapTransactionKind(decimal amount, string primary, string detailed)
    {
        if (primary.StartsWith("TRANSFER_", StringComparison.Ordinal))
        {
            return detailed.Contains("CARD_PAYMENT", StringComparison.Ordinal)
                ? TransactionKinds.CardPayment
                : TransactionKinds.Transfer;
        }

        if (primary == "INCOME")
        {
            return TransactionKinds.Income;
        }

        return amount > 0 ? TransactionKinds.Refund : TransactionKinds.Expense;
    }

    private static string MapCategory(string primary, string detailed) => primary switch
    {
        "FOOD_AND_DRINK" when detailed.Contains("GROCER", StringComparison.Ordinal) => ExpenseCategories.Groceries,
        "FOOD_AND_DRINK" => ExpenseCategories.EatingOut,
        "TRANSPORTATION" when detailed.Contains("GAS", StringComparison.Ordinal)
            || detailed.Contains("FUEL", StringComparison.Ordinal) => ExpenseCategories.Gas,
        "TRANSPORTATION" => ExpenseCategories.CarExpenses,
        "ENTERTAINMENT" => ExpenseCategories.Entertainment,
        "TRAVEL" => ExpenseCategories.Travel,
        "GENERAL_MERCHANDISE" when detailed.Contains("CLOTHING", StringComparison.Ordinal) => ExpenseCategories.Clothes,
        "PERSONAL_CARE" when detailed.Contains("GYM", StringComparison.Ordinal)
            || detailed.Contains("FITNESS", StringComparison.Ordinal) => ExpenseCategories.Fitness,
        "GOVERNMENT_AND_NON_PROFIT" when detailed.Contains("TAX", StringComparison.Ordinal) => ExpenseCategories.Taxes,
        "RENT_AND_UTILITIES" when detailed.Contains("RENT", StringComparison.Ordinal) => ExpenseCategories.RentWaterFees,
        "RENT_AND_UTILITIES" when detailed.Contains("ELECTRIC", StringComparison.Ordinal) => ExpenseCategories.Electricity,
        "RENT_AND_UTILITIES" when detailed.Contains("INTERNET", StringComparison.Ordinal) => ExpenseCategories.Internet,
        "RENT_AND_UTILITIES" when detailed.Contains("PHONE", StringComparison.Ordinal) => ExpenseCategories.Phone,
        _ => ExpenseCategories.Misc
    };

    private static bool IsRetirementSubtype(string subtype)
    {
        var normalized = subtype.ToLowerInvariant();
        return normalized.Contains("401")
            || normalized.Contains("403")
            || normalized.Contains("457")
            || normalized.Contains("ira")
            || normalized.Contains("retirement")
            || normalized.Contains("pension");
    }

    public static string FriendlyMessage(Exception error) => error switch
    {
        PlaidApiException plaid when !string.IsNullOrWhiteSpace(plaid.Code) => $"{plaid.Message} ({plaid.Code})",
        _ => error.Message
    };

    private sealed record PlaidTransactionUpdates(
        IReadOnlyList<TransactionRecord> Added,
        IReadOnlyList<TransactionRecord> Modified,
        IReadOnlyList<string> RemovedTransactionIds,
        string Cursor,
        string UpdateStatus);
}
