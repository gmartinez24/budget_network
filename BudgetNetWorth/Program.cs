using BudgetNetWorth.Models;
using BudgetNetWorth.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<FinanceStore>();
builder.Services.AddSingleton<CsvTransactionImporter>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        context.Context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
        context.Context.Response.Headers.Pragma = "no-cache";
        context.Context.Response.Headers.Expires = "0";
    }
});

app.MapGet("/api/overview", async (FinanceStore store) =>
{
    var data = await store.LoadAsync();
    return Results.Ok(FinanceAnalytics.BuildOverview(data));
});

app.MapGet("/api/transactions", async (FinanceStore store) =>
{
    var data = await store.LoadAsync();
    return Results.Ok(data.Transactions
        .OrderByDescending(transaction => transaction.Date)
        .ThenBy(transaction => transaction.Description)
        .ToList());
});

app.MapGet("/api/accounts", async (FinanceStore store) =>
{
    var data = await store.LoadAsync();
    return Results.Ok(data.Accounts
        .OrderBy(account => AccountTypes.IsLiability(account.Type))
        .ThenBy(account => account.Name)
        .ToList());
});

app.MapGet("/api/account-classifications", () => Results.Ok(AccountClassifications.All));

app.MapGet("/api/expense-categories", () => Results.Ok(ExpenseCategories.All));

app.MapGet("/api/category-rules", async (FinanceStore store) =>
{
    var data = await store.LoadAsync();
    return Results.Ok(data.CategoryRules
        .OrderBy(rule => rule.MatchTarget)
        .ThenBy(rule => rule.MatchText)
        .ToList());
});

app.MapPost("/api/category-rules", async (CategoryRuleRequest request, FinanceStore store) =>
{
    if (string.IsNullOrWhiteSpace(request.MatchText))
    {
        return Results.BadRequest(new { message = "Rule match text is required." });
    }

    if (string.IsNullOrWhiteSpace(request.Category))
    {
        return Results.BadRequest(new { message = "Category is required." });
    }

    var saved = await store.UpsertCategoryRuleAsync(request);
    return saved is null
        ? Results.BadRequest(new { message = "Rule match text is required." })
        : Results.Ok(saved);
});

app.MapDelete("/api/category-rules/{id:guid}", async (Guid id, FinanceStore store) =>
{
    var deleted = await store.DeleteCategoryRuleAsync(id);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapPost("/api/transactions/import/preview", async (
    HttpRequest request,
    FinanceStore store,
    CsvTransactionImporter importer) =>
{
    var parsed = await ParseCsvImportAsync(request, store, importer);
    return parsed.Error ?? Results.Ok(new ImportPreviewResult
    {
        Count = parsed.Transactions.Count,
        Transactions = parsed.Transactions
    });
});

app.MapPost("/api/transactions/import/commit", async (
    ImportCommitRequest request,
    FinanceStore store) =>
{
    if (request.Transactions.Count == 0)
    {
        return Results.BadRequest(new { message = "No previewed transactions were provided to save." });
    }

    var result = await store.AddTransactionsAsync(request.Transactions, applyCategoryRules: false);
    return Results.Ok(result);
});

app.MapPost("/api/transactions/import", async (
    HttpRequest request,
    FinanceStore store,
    CsvTransactionImporter importer) =>
{
    var parsed = await ParseCsvImportAsync(request, store, importer);
    if (parsed.Error is not null)
    {
        return parsed.Error;
    }

    var result = await store.AddTransactionsAsync(parsed.Transactions);
    return Results.Ok(result);
});

app.MapPost("/api/transactions", async (TransactionRecord transaction, FinanceStore store) =>
{
    if (transaction.Date == default)
    {
        transaction.Date = DateOnly.FromDateTime(DateTime.Today);
    }

    if (string.IsNullOrWhiteSpace(transaction.Description))
    {
        return Results.BadRequest(new { message = "Description is required." });
    }

    if (transaction.Amount == 0)
    {
        return Results.BadRequest(new { message = "Amount must be nonzero." });
    }

    transaction.Source = "Manual";
    if (string.IsNullOrWhiteSpace(transaction.AccountName))
    {
        transaction.AccountName = "Manual entry";
    }

    var saved = await store.AddTransactionAsync(transaction);
    return Results.Ok(saved);
});

app.MapGet("/api/income", async (FinanceStore store) =>
{
    var data = await store.LoadAsync();
    return Results.Ok(data.IncomeRecords
        .OrderByDescending(record => record.Date)
        .ThenBy(record => record.Source)
        .ToList());
});

app.MapPost("/api/income", async (IncomeRecord record, FinanceStore store) =>
{
    if (record.Date == default)
    {
        record.Date = DateOnly.FromDateTime(DateTime.Today);
    }

    if (record.GrossIncome < 0)
    {
        return Results.BadRequest(new { message = "Income amount should be zero or greater." });
    }

    var saved = await store.AddIncomeRecordAsync(record);
    return Results.Ok(saved);
});

app.MapGet("/api/payroll-deductions", async (FinanceStore store) =>
{
    var data = await store.LoadAsync();
    return Results.Ok(data.PayrollDeductionRecords
        .OrderByDescending(record => record.Date)
        .ThenBy(record => record.Description)
        .ToList());
});

app.MapPost("/api/payroll-deductions", async (PayrollDeductionRecord record, FinanceStore store) =>
{
    if (record.Date == default)
    {
        record.Date = DateOnly.FromDateTime(DateTime.Today);
    }

    if (record.Amount <= 0)
    {
        return Results.BadRequest(new { message = "Enter a payroll deduction amount greater than zero." });
    }

    var saved = await store.AddPayrollDeductionRecordAsync(record);
    return Results.Ok(saved);
});

app.MapGet("/api/savings-investments", async (FinanceStore store) =>
{
    var data = await store.LoadAsync();
    return Results.Ok(data.SavingsInvestmentRecords
        .OrderByDescending(record => record.Date)
        .ThenBy(record => record.AccountName)
        .ToList());
});

app.MapPost("/api/savings-investments", async (SavingsInvestmentRecord record, FinanceStore store) =>
{
    if (record.Date == default)
    {
        record.Date = DateOnly.FromDateTime(DateTime.Today);
    }

    if (record.Amount <= 0)
    {
        return Results.BadRequest(new { message = "Enter a savings or investment amount greater than zero." });
    }

    var saved = await store.AddSavingsInvestmentRecordAsync(record);
    return Results.Ok(saved);
});

app.MapPost("/api/accounts", async (NetWorthAccount account, FinanceStore store) =>
{
    if (string.IsNullOrWhiteSpace(account.Name))
    {
        return Results.BadRequest(new { message = "Account name is required." });
    }

    account.Type = AccountTypes.Normalize(account.Type);
    account.Classification = AccountClassifications.Normalize(account.Classification);
    account.Snapshots ??= [];

    if (account.Snapshots.Any(snapshot => snapshot.Balance < 0))
    {
        return Results.BadRequest(new { message = "Enter account balances as positive numbers. Liability accounts are subtracted automatically." });
    }

    var saved = await store.UpsertAccountAsync(account);
    return Results.Ok(saved);
});

app.MapPut("/api/accounts/{accountId:guid}", async (
    Guid accountId,
    AccountUpdateRequest request,
    FinanceStore store) =>
{
    if (string.IsNullOrWhiteSpace(request.Name))
    {
        return Results.BadRequest(new { message = "Account name is required." });
    }

    if (request.Balance < 0)
    {
        return Results.BadRequest(new { message = "Enter account balances as positive numbers. Liability accounts are subtracted automatically." });
    }

    var updated = await store.UpdateAccountAsync(
        accountId,
        new NetWorthAccount
        {
            Id = accountId,
            Name = request.Name,
            Type = AccountTypes.Normalize(request.Type),
            Classification = AccountClassifications.Normalize(request.Classification),
            Institution = request.Institution
        },
        new AccountSnapshot
        {
            Date = request.BalanceDate,
            Balance = request.Balance
        });

    return updated is null
        ? Results.NotFound(new { message = "Account was not found." })
        : Results.Ok(updated);
});

app.MapPost("/api/accounts/{accountId:guid}/snapshots", async (
    Guid accountId,
    AccountSnapshot snapshot,
    FinanceStore store) =>
{
    if (snapshot.Balance < 0)
    {
        return Results.BadRequest(new { message = "Enter balances as positive numbers. Liability accounts are subtracted automatically." });
    }

    var saved = await store.AddAccountSnapshotAsync(accountId, snapshot);
    return saved is null
        ? Results.NotFound(new { message = "Account was not found." })
        : Results.Ok(saved);
});

app.MapPost("/api/net-worth", async (NetWorthSnapshot snapshot, FinanceStore store) =>
{
    if (snapshot.Assets < 0 || snapshot.Liabilities < 0)
    {
        return Results.BadRequest(new { message = "Assets and liabilities should be zero or greater." });
    }

    var saved = await store.UpsertSnapshotAsync(snapshot);
    return Results.Ok(saved);
});

app.MapDelete("/api/transactions/{id:guid}", async (Guid id, FinanceStore store) =>
{
    var deleted = await store.DeleteTransactionAsync(id);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapDelete("/api/transactions", async (FinanceStore store) =>
{
    var deleted = await store.ClearTransactionsAsync();
    return Results.Ok(new { deleted });
});

app.MapPut("/api/transactions/{id:guid}/category", async (
    Guid id,
    CategoryUpdateRequest request,
    FinanceStore store) =>
{
    if (string.IsNullOrWhiteSpace(request.Category))
    {
        return Results.BadRequest(new { message = "Category is required." });
    }

    var result = await store.UpdateTransactionCategoryAsync(id, request);
    return result is null
        ? Results.NotFound(new { message = "Transaction was not found." })
        : Results.Ok(result);
});

app.MapDelete("/api/income/{id:guid}", async (Guid id, FinanceStore store) =>
{
    var deleted = await store.DeleteIncomeRecordAsync(id);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapDelete("/api/payroll-deductions/{id:guid}", async (Guid id, FinanceStore store) =>
{
    var deleted = await store.DeletePayrollDeductionRecordAsync(id);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapDelete("/api/savings-investments/{id:guid}", async (Guid id, FinanceStore store) =>
{
    var deleted = await store.DeleteSavingsInvestmentRecordAsync(id);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapDelete("/api/accounts/{id:guid}", async (Guid id, FinanceStore store) =>
{
    var deleted = await store.DeleteAccountAsync(id);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapDelete("/api/net-worth/{id:guid}", async (Guid id, FinanceStore store) =>
{
    var deleted = await store.DeleteSnapshotAsync(id);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.Run();

static async Task<(IResult? Error, IReadOnlyList<TransactionRecord> Transactions)> ParseCsvImportAsync(
    HttpRequest request,
    FinanceStore store,
    CsvTransactionImporter importer)
{
    if (!request.HasFormContentType)
    {
        return (Results.BadRequest(new { message = "Upload a CSV file using multipart form data." }), []);
    }

    var form = await request.ReadFormAsync();
    var file = form.Files.GetFile("file");

    if (file is null || file.Length == 0)
    {
        return (Results.BadRequest(new { message = "Choose a CSV file to import." }), []);
    }

    var options = new CsvImportOptions
    {
        Institution = form["institution"].FirstOrDefault() ?? string.Empty,
        AccountName = form["accountName"].FirstOrDefault() ?? "Imported account",
        TreatPositiveAmountsAsExpenses = bool.TryParse(
            form["treatPositiveAmountsAsExpenses"].FirstOrDefault(),
            out var positiveExpenses) && positiveExpenses
    };

    var data = await store.LoadAsync();
    options.CategoryRules = data.CategoryRules;

    await using var stream = file.OpenReadStream();
    using var reader = new StreamReader(stream);
    var csv = await reader.ReadToEndAsync();
    var imported = importer.Import(csv, options);

    return imported.Count == 0
        ? (Results.BadRequest(new { message = "No transactions were found. Check that the file has recognizable CSV headers." }), [])
        : (null, imported);
}

public sealed record AccountUpdateRequest(
    string Name,
    string Type,
    string Classification,
    string Institution,
    DateOnly BalanceDate,
    decimal Balance);
