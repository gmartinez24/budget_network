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

## Plaid Setup

Plaid is integrated on the Accounts screen. Bank connections import balances and use `/transactions/sync` for added, changed, and removed transactions. Investment connections import account balances, holdings, securities, and up to 730 days of investment activity. Access tokens are encrypted with ASP.NET Core Data Protection and saved only in the ignored `App_Data/plaid-items.json` file.

1. Create a Plaid Dashboard account and copy the Client ID and Sandbox secret from **Team Settings → Keys**.
2. Copy the included local configuration template, edit `.env.plaid`, and then use the normal runner:

```powershell
Copy-Item C:\budget_networth\.env.plaid.example C:\budget_networth\.env.plaid
notepad C:\budget_networth\.env.plaid
C:\budget_networth\run-app.cmd
```

`run-app.cmd` loads `.env.plaid` automatically. The real file is ignored by Git so your Plaid secret is not committed. Already-defined `Plaid__...` environment variables take precedence over values in the file.

3. Open **Accounts → Connected Accounts**. Use **Connect Bank** for checking, savings, and credit accounts, or **Connect Investment** for Fidelity and other brokerage/retirement accounts. In Sandbox, use Plaid's test institution and test credentials (`user_good` / `pass_good`). Sandbox uses fake data and does not consume a Trial Item.
4. After Sandbox works, verify your email and activate the free Trial in Plaid. Change the secret and environment before connecting real accounts:

```powershell
$env:Plaid__Secret='your-production-secret'
$env:Plaid__Environment='production'
dotnet run
```

Current Plaid Trial plans allow 10 lifetime Production Items. An Item is normally one institution login and may contain several accounts. Removing an Item does not restore its slot, so test in Sandbox first.

Bank connections request only the Transactions product. Investment connections separately request the Investments product and use `/investments/holdings/get` plus `/investments/transactions/get`. Trades and transfers are classified as transfers so they do not inflate spending; dividends and interest are income, and investment fees are expenses. Plaid Trial includes Investments while the account remains within its 10-lifetime-Production-Item allowance.

OAuth institutions require an HTTPS redirect URI that is also allow-listed in the Plaid Dashboard. Set it with `Plaid__RedirectUri`; a plain `http://localhost` callback is not accepted for Production OAuth.
