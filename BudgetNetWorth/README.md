# Budget Net Worth

An ASP.NET Core + Vue personal finance app for importing financial institution CSVs, tracking spending, and recording account-level net worth history.

## Client App

The frontend is a Vue 3 + Vite app in `ClientApp`. Components are authored as `.vue` single-file components using the Composition API and built into `wwwroot`.

```powershell
cd C:\budget_networth\BudgetNetWorth\ClientApp
npm install
npm run build
```

## Run

```powershell
cd C:\budget_networth\BudgetNetWorth
$env:DOTNET_CLI_HOME='C:\budget_networth\.dotnet'
dotnet run
```

Open the local URL printed by `dotnet run`.

You can also run the root script:

```cmd
C:\budget_networth\run-app.cmd
```

The root script installs/builds the Vue client before starting ASP.NET on `http://localhost:8080`.

## CSV Import

The importer recognizes common statement headers including `Date`, `Transaction Date`, `Post Date`, `Description`, `Merchant`, `Category`, `Type`, `Amount`, `Debit`, and `Credit`.

Amounts are stored as signed cash flow:

- Spending is negative.
- Income, refunds, deposits, and credits are positive.
- Credit card payments and transfers are kept in the transaction ledger but excluded from income, spending, and cash-flow analytics.
- Duplicate rows are skipped using a fingerprint of date, amount, description, account, and institution.

Use `sample-credit-card.csv` to test the upload flow.

## Net Worth Tracking

Create one account for each asset or liability you want to track, such as checking, brokerage, 401k, mortgage, student loan, or credit card debt. Then record balance snapshots for each account over time.

The dashboard graphs:

- Total net worth across all tracked accounts.
- Each individual account trajectory.
- Latest account balances and their positive or negative contribution to net worth.

Liability balances should be entered as positive numbers. The app subtracts liability accounts automatically.
