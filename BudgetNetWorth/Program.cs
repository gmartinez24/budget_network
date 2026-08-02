using BudgetNetWorth.Models;
using BudgetNetWorth.Services;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<FinanceStore>();
builder.Services.AddSingleton<CsvTransactionImporter>();
builder.Services.Configure<PlaidOptions>(builder.Configuration.GetSection("Plaid"));
var dataProtectionKeysPath = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "DataProtectionKeys");
Directory.CreateDirectory(dataProtectionKeysPath);
var dataProtection = builder.Services
    .AddDataProtection()
    .SetApplicationName("BudgetNetWorth")
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));
if (OperatingSystem.IsWindows())
{
    dataProtection.ProtectKeysWithDpapi();
}
builder.Services.AddSingleton<PlaidItemStore>();
builder.Services.AddHttpClient<PlaidClient>();
builder.Services.AddScoped<PlaidService>();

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

app.MapGet("/api/investment-holdings", async (FinanceStore store) =>
{
    var data = await store.LoadAsync();
    return Results.Ok(data.InvestmentHoldings
        .OrderBy(holding => holding.Institution)
        .ThenBy(holding => holding.AccountName)
        .ThenBy(holding => holding.SecurityName)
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

app.MapPost("/api/income/payroll", async (PayrollIncomeRequest request, FinanceStore store) =>
{
    if (request.Date == default)
    {
        request = request with { Date = DateOnly.FromDateTime(DateTime.Today) };
    }

    var amounts = new[]
    {
        request.GrossIncome,
        request.HealthInsurance,
        request.DentalInsurance,
        request.VisionInsurance,
        request.FederalTax,
        request.FicaTax,
        request.Retirement401k
    };
    if (request.GrossIncome <= 0)
    {
        return Results.BadRequest(new { message = "Gross income must be greater than zero." });
    }

    if (amounts.Any(amount => amount < 0))
    {
        return Results.BadRequest(new { message = "Income, deductions, and savings cannot be negative." });
    }

    var source = string.IsNullOrWhiteSpace(request.Description) ? "Income" : request.Description.Trim();
    var deductions = new List<PayrollDeductionRecord>();
    void AddDeduction(string description, string category, decimal amount)
    {
        if (amount <= 0)
        {
            return;
        }

        deductions.Add(new PayrollDeductionRecord
        {
            Date = request.Date,
            Description = description,
            Category = category,
            Amount = amount,
            Source = source
        });
    }

    AddDeduction("Health insurance", ExpenseCategories.HealthInsurance, request.HealthInsurance);
    AddDeduction("Dental insurance", ExpenseCategories.DentalInsurance, request.DentalInsurance);
    AddDeduction("Vision insurance", ExpenseCategories.VisionInsurance, request.VisionInsurance);
    AddDeduction("Federal tax", ExpenseCategories.Taxes, request.FederalTax);
    AddDeduction("FICA tax", ExpenseCategories.Taxes, request.FicaTax);

    var saved = await store.AddPayrollIncomeEntryAsync(
        new IncomeRecord
        {
            Date = request.Date,
            Source = source,
            GrossIncome = request.GrossIncome
        },
        deductions,
        request.Retirement401k > 0
            ? new SavingsInvestmentRecord
            {
                Date = request.Date,
                Amount = request.Retirement401k,
                AccountName = "401k",
                Category = "Retirement",
                Description = $"{source} 401k contribution"
            }
            : null);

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

app.MapGet("/api/goals", async (FinanceStore store) =>
{
    var data = await store.LoadAsync();
    return Results.Ok(data.SavingsGoals
        .OrderBy(goal => goal.TargetDate is null)
        .ThenBy(goal => goal.TargetDate)
        .ThenBy(goal => goal.Name)
        .ToList());
});

app.MapPost("/api/goals", async (SavingsGoalRequest request, FinanceStore store) =>
{
    var error = ValidateGoal(request);
    if (error is not null)
    {
        return error;
    }

    var saved = await store.UpsertSavingsGoalAsync(ToSavingsGoal(Guid.NewGuid(), request));
    return Results.Ok(saved);
});

app.MapPut("/api/goals/{goalId:guid}", async (Guid goalId, SavingsGoalRequest request, FinanceStore store) =>
{
    var error = ValidateGoal(request);
    if (error is not null)
    {
        return error;
    }

    var data = await store.LoadAsync();
    if (data.SavingsGoals.All(goal => goal.Id != goalId))
    {
        return Results.NotFound(new { message = "Goal was not found." });
    }

    var saved = await store.UpsertSavingsGoalAsync(ToSavingsGoal(goalId, request));
    return Results.Ok(saved);
});

app.MapDelete("/api/goals/{goalId:guid}", async (Guid goalId, FinanceStore store) =>
{
    var deleted = await store.DeleteSavingsGoalAsync(goalId);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapPost("/api/goals/{goalId:guid}/contributions", async (
    Guid goalId,
    GoalContribution contribution,
    FinanceStore store) =>
{
    if (contribution.Amount <= 0)
    {
        return Results.BadRequest(new { message = "Contribution amount must be greater than zero." });
    }

    if (contribution.Date == default)
    {
        contribution.Date = DateOnly.FromDateTime(DateTime.Today);
    }

    var saved = await store.AddGoalContributionAsync(goalId, contribution);
    return saved is null
        ? Results.NotFound(new { message = "Goal was not found." })
        : Results.Ok(saved);
});

app.MapDelete("/api/goals/{goalId:guid}/contributions/{contributionId:guid}", async (
    Guid goalId,
    Guid contributionId,
    FinanceStore store) =>
{
    var deleted = await store.DeleteGoalContributionAsync(goalId, contributionId);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapPost("/api/goals/{goalId:guid}/milestones", async (
    Guid goalId,
    GoalMilestone milestone,
    FinanceStore store) =>
{
    if (string.IsNullOrWhiteSpace(milestone.Name) || milestone.TargetAmount <= 0)
    {
        return Results.BadRequest(new { message = "Milestone name and amount are required." });
    }

    milestone.Id = Guid.NewGuid();
    var saved = await store.UpsertGoalMilestoneAsync(goalId, milestone);
    return saved is null
        ? Results.NotFound(new { message = "Goal was not found." })
        : Results.Ok(saved);
});

app.MapPut("/api/goals/{goalId:guid}/milestones/{milestoneId:guid}", async (
    Guid goalId,
    Guid milestoneId,
    GoalMilestone milestone,
    FinanceStore store) =>
{
    if (string.IsNullOrWhiteSpace(milestone.Name) || milestone.TargetAmount <= 0)
    {
        return Results.BadRequest(new { message = "Milestone name and amount are required." });
    }

    milestone.Id = milestoneId;
    var saved = await store.UpsertGoalMilestoneAsync(goalId, milestone);
    return saved is null
        ? Results.NotFound(new { message = "Goal was not found." })
        : Results.Ok(saved);
});

app.MapDelete("/api/goals/{goalId:guid}/milestones/{milestoneId:guid}", async (
    Guid goalId,
    Guid milestoneId,
    FinanceStore store) =>
{
    var deleted = await store.DeleteGoalMilestoneAsync(goalId, milestoneId);
    return deleted ? Results.NoContent() : Results.NotFound();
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

app.MapGet("/api/plaid/status", async (PlaidService plaid) =>
    Results.Ok(await plaid.GetStatusAsync()));

app.MapPost("/api/plaid/link-token", async (
    PlaidLinkTokenRequest request,
    PlaidService plaid,
    CancellationToken cancellationToken) =>
{
    try
    {
        var linkToken = await plaid.CreateLinkTokenAsync(request.ConnectionType, cancellationToken);
        return Results.Ok(new { linkToken });
    }
    catch (Exception error)
    {
        return PlaidFailure(error);
    }
});

app.MapPost("/api/plaid/exchange", async (
    PlaidExchangeRequest request,
    PlaidService plaid,
    CancellationToken cancellationToken) =>
{
    try
    {
        return Results.Ok(await plaid.ExchangeAndSyncAsync(request, cancellationToken));
    }
    catch (Exception error)
    {
        return PlaidFailure(error);
    }
});

app.MapPost("/api/plaid/items/{itemId}/sync", async (
    string itemId,
    PlaidService plaid,
    CancellationToken cancellationToken) =>
{
    try
    {
        return Results.Ok(await plaid.SyncAsync(itemId, cancellationToken));
    }
    catch (Exception error)
    {
        return PlaidFailure(error);
    }
});

app.MapDelete("/api/plaid/items/{itemId}", async (
    string itemId,
    PlaidService plaid,
    CancellationToken cancellationToken) =>
{
    try
    {
        await plaid.RemoveAsync(itemId, cancellationToken);
        return Results.NoContent();
    }
    catch (Exception error)
    {
        return PlaidFailure(error);
    }
});

app.Run();

static IResult PlaidFailure(Exception error)
{
    var status = error switch
    {
        ArgumentException => StatusCodes.Status400BadRequest,
        KeyNotFoundException => StatusCodes.Status404NotFound,
        InvalidOperationException when error is not PlaidApiException => StatusCodes.Status400BadRequest,
        _ => StatusCodes.Status502BadGateway
    };
    return Results.Json(new { message = PlaidService.FriendlyMessage(error) }, statusCode: status);
}

static IResult? ValidateGoal(SavingsGoalRequest request)
{
    if (string.IsNullOrWhiteSpace(request.Name))
    {
        return Results.BadRequest(new { message = "Goal name is required." });
    }

    if (request.TargetAmount <= 0)
    {
        return Results.BadRequest(new { message = "Goal target must be greater than zero." });
    }

    return null;
}

static SavingsGoal ToSavingsGoal(Guid id, SavingsGoalRequest request) => new()
{
    Id = id,
    Name = request.Name,
    TargetAmount = request.TargetAmount,
    TargetDate = request.TargetDate,
    Notes = request.Notes ?? string.Empty,
    LinkedAccountIds = request.LinkedAccountIds?.ToList() ?? []
};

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

public sealed record SavingsGoalRequest(
    string Name,
    decimal TargetAmount,
    DateOnly? TargetDate,
    string? Notes,
    IReadOnlyList<Guid>? LinkedAccountIds);

public sealed record PayrollIncomeRequest(
    DateOnly Date,
    string Description,
    decimal GrossIncome,
    decimal HealthInsurance,
    decimal DentalInsurance,
    decimal VisionInsurance,
    decimal FederalTax,
    decimal FicaTax,
    decimal Retirement401k);
