using System.Net.Http.Json;
using System.Text.Json;
using BudgetNetWorth.Models;
using Microsoft.Extensions.Options;

namespace BudgetNetWorth.Services;

public sealed class PlaidClient
{
    private readonly HttpClient _httpClient;
    private readonly PlaidOptions _options;

    public PlaidClient(HttpClient httpClient, IOptions<PlaidOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.ClientId)
        && !string.IsNullOrWhiteSpace(_options.Secret);

    public string EnvironmentName => NormalizeEnvironment(_options.Environment);

    public int DaysRequested => Math.Clamp(_options.DaysRequested, 30, 730);

    public async Task<string> CreateLinkTokenAsync(
        string connectionType,
        CancellationToken cancellationToken = default)
    {
        connectionType = PlaidConnectionTypes.Normalize(connectionType);
        var body = new Dictionary<string, object?>
        {
            ["client_name"] = string.IsNullOrWhiteSpace(_options.ClientName) ? "Budget Net Worth" : _options.ClientName,
            ["language"] = "en",
            ["country_codes"] = _options.CountryCodes.Length == 0 ? new[] { "US" } : _options.CountryCodes,
            ["user"] = new { client_user_id = "budget-net-worth-owner" }
        };

        if (connectionType == PlaidConnectionTypes.Investments)
        {
            body["products"] = new[] { "investments" };
        }
        else
        {
            body["products"] = new[] { "transactions" };
            body["transactions"] = new { days_requested = DaysRequested };
        }

        if (!string.IsNullOrWhiteSpace(_options.RedirectUri))
        {
            body["redirect_uri"] = _options.RedirectUri;
        }

        using var document = await PostAsync("link/token/create", body, cancellationToken);
        return RequiredString(document.RootElement, "link_token");
    }

    public async Task<PlaidTokenExchange> ExchangePublicTokenAsync(
        string publicToken,
        CancellationToken cancellationToken = default)
    {
        using var document = await PostAsync(
            "item/public_token/exchange",
            new { public_token = publicToken },
            cancellationToken);
        return new PlaidTokenExchange(
            RequiredString(document.RootElement, "access_token"),
            RequiredString(document.RootElement, "item_id"));
    }

    public async Task<IReadOnlyList<PlaidApiAccount>> GetAccountsAsync(
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        using var document = await PostAsync(
            "accounts/balance/get",
            new { access_token = accessToken },
            cancellationToken);
        return ReadAccounts(document.RootElement);
    }

    private static List<PlaidApiAccount> ReadAccounts(JsonElement root)
    {
        var accounts = new List<PlaidApiAccount>();
        foreach (var account in root.GetProperty("accounts").EnumerateArray())
        {
            var balances = account.GetProperty("balances");
            var balance = NullableDecimal(balances, "current")
                ?? NullableDecimal(balances, "available")
                ?? 0;
            accounts.Add(new PlaidApiAccount(
                RequiredString(account, "account_id"),
                OptionalString(account, "name"),
                OptionalString(account, "official_name"),
                OptionalString(account, "mask"),
                OptionalString(account, "type"),
                OptionalString(account, "subtype"),
                balance));
        }

        return accounts;
    }

    public async Task<PlaidTransactionsPage> GetTransactionsPageAsync(
        string accessToken,
        string cursor,
        CancellationToken cancellationToken = default)
    {
        var body = new Dictionary<string, object?>
        {
            ["access_token"] = accessToken,
            ["count"] = 500
        };
        if (!string.IsNullOrEmpty(cursor))
        {
            body["cursor"] = cursor;
        }

        using var document = await PostAsync("transactions/sync", body, cancellationToken);
        var root = document.RootElement;
        return new PlaidTransactionsPage(
            ReadTransactions(root, "added"),
            ReadTransactions(root, "modified"),
            root.GetProperty("removed").EnumerateArray()
                .Select(value => RequiredString(value, "transaction_id"))
                .ToList(),
            RequiredString(root, "next_cursor"),
            root.GetProperty("has_more").GetBoolean(),
            OptionalString(root, "transactions_update_status"));
    }

    public async Task RemoveItemAsync(string accessToken, CancellationToken cancellationToken = default)
    {
        using var document = await PostAsync(
            "item/remove",
            new { access_token = accessToken },
            cancellationToken);
    }

    public async Task<PlaidInvestmentHoldingsResponse> GetInvestmentHoldingsAsync(
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        using var document = await PostAsync(
            "investments/holdings/get",
            new { access_token = accessToken },
            cancellationToken);
        var root = document.RootElement;
        return new PlaidInvestmentHoldingsResponse(
            ReadAccounts(root),
            ReadHoldings(root),
            ReadSecurities(root));
    }

    public async Task<PlaidInvestmentTransactionsPage> GetInvestmentTransactionsPageAsync(
        string accessToken,
        DateOnly startDate,
        DateOnly endDate,
        int offset,
        CancellationToken cancellationToken = default)
    {
        using var document = await PostAsync(
            "investments/transactions/get",
            new
            {
                access_token = accessToken,
                start_date = startDate.ToString("yyyy-MM-dd"),
                end_date = endDate.ToString("yyyy-MM-dd"),
                options = new { count = 500, offset }
            },
            cancellationToken);
        var root = document.RootElement;
        return new PlaidInvestmentTransactionsPage(
            ReadInvestmentTransactions(root),
            ReadSecurities(root),
            root.GetProperty("total_investment_transactions").GetInt32());
    }

    private static List<PlaidApiTransaction> ReadTransactions(JsonElement root, string propertyName)
    {
        var transactions = new List<PlaidApiTransaction>();
        foreach (var transaction in root.GetProperty(propertyName).EnumerateArray())
        {
            var category = transaction.TryGetProperty("personal_finance_category", out var categoryValue)
                && categoryValue.ValueKind == JsonValueKind.Object
                ? categoryValue
                : default;
            transactions.Add(new PlaidApiTransaction(
                RequiredString(transaction, "transaction_id"),
                RequiredString(transaction, "account_id"),
                RequiredString(transaction, "date"),
                OptionalString(transaction, "name"),
                OptionalString(transaction, "merchant_name"),
                transaction.GetProperty("amount").GetDecimal(),
                category.ValueKind == JsonValueKind.Object ? OptionalString(category, "primary") : string.Empty,
                category.ValueKind == JsonValueKind.Object ? OptionalString(category, "detailed") : string.Empty,
                transaction.TryGetProperty("pending", out var pending) && pending.GetBoolean()));
        }

        return transactions;
    }

    private static List<PlaidApiHolding> ReadHoldings(JsonElement root)
    {
        var holdings = new List<PlaidApiHolding>();
        foreach (var holding in root.GetProperty("holdings").EnumerateArray())
        {
            holdings.Add(new PlaidApiHolding(
                RequiredString(holding, "account_id"),
                RequiredString(holding, "security_id"),
                holding.GetProperty("quantity").GetDecimal(),
                holding.GetProperty("institution_price").GetDecimal(),
                holding.GetProperty("institution_value").GetDecimal(),
                NullableDecimal(holding, "cost_basis"),
                OptionalString(holding, "institution_price_as_of")));
        }

        return holdings;
    }

    private static List<PlaidApiSecurity> ReadSecurities(JsonElement root)
    {
        var securities = new List<PlaidApiSecurity>();
        foreach (var security in root.GetProperty("securities").EnumerateArray())
        {
            securities.Add(new PlaidApiSecurity(
                RequiredString(security, "security_id"),
                OptionalString(security, "name"),
                OptionalString(security, "ticker_symbol"),
                OptionalString(security, "type"),
                OptionalString(security, "subtype")));
        }

        return securities;
    }

    private static List<PlaidApiInvestmentTransaction> ReadInvestmentTransactions(JsonElement root)
    {
        var transactions = new List<PlaidApiInvestmentTransaction>();
        foreach (var transaction in root.GetProperty("investment_transactions").EnumerateArray())
        {
            transactions.Add(new PlaidApiInvestmentTransaction(
                RequiredString(transaction, "investment_transaction_id"),
                RequiredString(transaction, "account_id"),
                OptionalString(transaction, "security_id"),
                OptionalString(transaction, "cancel_transaction_id"),
                RequiredString(transaction, "date"),
                OptionalString(transaction, "name"),
                transaction.GetProperty("amount").GetDecimal(),
                NullableDecimal(transaction, "fees") ?? 0,
                OptionalString(transaction, "type"),
                OptionalString(transaction, "subtype")));
        }

        return transactions;
    }

    private async Task<JsonDocument> PostAsync(
        string endpoint,
        object body,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://{EnvironmentName}.plaid.com/{endpoint}")
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("PLAID-CLIENT-ID", _options.ClientId.Trim());
        request.Headers.Add("PLAID-SECRET", _options.Secret.Trim());
        request.Headers.Add("Plaid-Version", "2020-09-14");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return document;
        }

        var code = OptionalString(document.RootElement, "error_code");
        var message = OptionalString(document.RootElement, "error_message");
        document.Dispose();
        throw new PlaidApiException(code, string.IsNullOrWhiteSpace(message) ? "Plaid rejected the request." : message);
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "Plaid is not configured. Set Plaid__ClientId and Plaid__Secret before connecting an institution.");
        }
    }

    private static string NormalizeEnvironment(string value) =>
        string.Equals(value, "production", StringComparison.OrdinalIgnoreCase) ? "production" : "sandbox";

    private static string RequiredString(JsonElement value, string propertyName)
    {
        var result = OptionalString(value, propertyName);
        return string.IsNullOrWhiteSpace(result)
            ? throw new InvalidOperationException($"Plaid response did not include {propertyName}.")
            : result;
    }

    private static string OptionalString(JsonElement value, string propertyName) =>
        value.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? string.Empty
            : string.Empty;

    private static decimal? NullableDecimal(JsonElement value, string propertyName) =>
        value.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.Number
            ? property.GetDecimal()
            : null;
}

public sealed class PlaidApiException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed record PlaidTokenExchange(string AccessToken, string ItemId);
public sealed record PlaidApiAccount(
    string AccountId,
    string Name,
    string OfficialName,
    string Mask,
    string Type,
    string Subtype,
    decimal Balance);
public sealed record PlaidApiTransaction(
    string TransactionId,
    string AccountId,
    string Date,
    string Name,
    string MerchantName,
    decimal Amount,
    string PrimaryCategory,
    string DetailedCategory,
    bool Pending);
public sealed record PlaidTransactionsPage(
    IReadOnlyList<PlaidApiTransaction> Added,
    IReadOnlyList<PlaidApiTransaction> Modified,
    IReadOnlyList<string> RemovedTransactionIds,
    string NextCursor,
    bool HasMore,
    string UpdateStatus);
public sealed record PlaidApiHolding(
    string AccountId,
    string SecurityId,
    decimal Quantity,
    decimal Price,
    decimal Value,
    decimal? CostBasis,
    string PriceAsOf);
public sealed record PlaidApiSecurity(
    string SecurityId,
    string Name,
    string TickerSymbol,
    string Type,
    string Subtype);
public sealed record PlaidApiInvestmentTransaction(
    string TransactionId,
    string AccountId,
    string SecurityId,
    string CancelTransactionId,
    string Date,
    string Name,
    decimal Amount,
    decimal Fees,
    string Type,
    string Subtype);
public sealed record PlaidInvestmentHoldingsResponse(
    IReadOnlyList<PlaidApiAccount> Accounts,
    IReadOnlyList<PlaidApiHolding> Holdings,
    IReadOnlyList<PlaidApiSecurity> Securities);
public sealed record PlaidInvestmentTransactionsPage(
    IReadOnlyList<PlaidApiInvestmentTransaction> Transactions,
    IReadOnlyList<PlaidApiSecurity> Securities,
    int TotalTransactions);
