@echo off
setlocal

set "ROOT=%~dp0"
set "CLIENT_APP=%ROOT%BudgetNetWorth\ClientApp"
set "PROJECT=%ROOT%BudgetNetWorth\BudgetNetWorth.csproj"
set "DOTNET_CLI_HOME=%ROOT%.dotnet"
set "APPDATA=%ROOT%.appdata"
set "npm_config_cache=%ROOT%.npm-cache"
set "ASPNETCORE_ENVIRONMENT=Development"
set "PLAID_CONFIG=%ROOT%.env.plaid"

rem Load optional Plaid credentials from a local, git-ignored file.
rem Environment variables that were already set take precedence.
if exist "%PLAID_CONFIG%" (
    for /f "usebackq eol=# tokens=1,* delims==" %%A in ("%PLAID_CONFIG%") do (
        if /i "%%A"=="Plaid__ClientId" if not defined Plaid__ClientId set "Plaid__ClientId=%%B"
        if /i "%%A"=="Plaid__Secret" if not defined Plaid__Secret set "Plaid__Secret=%%B"
        if /i "%%A"=="Plaid__Environment" if not defined Plaid__Environment set "Plaid__Environment=%%B"
        if /i "%%A"=="Plaid__RedirectUri" if not defined Plaid__RedirectUri set "Plaid__RedirectUri=%%B"
    )
)

if not defined Plaid__Environment set "Plaid__Environment=sandbox"
set "PLAID_READY="
if defined Plaid__ClientId if defined Plaid__Secret set "PLAID_READY=1"

echo Starting Budget Net Worth...
echo.
echo App URL: http://localhost:8080
if defined PLAID_READY (
    echo Plaid: %Plaid__Environment% credentials loaded
) else (
    echo Plaid: not configured
    echo   To enable it, copy .env.plaid.example to .env.plaid and add your Plaid keys.
)
echo Press Ctrl+C in this window to stop the app.
echo.

if not exist "%CLIENT_APP%\package.json" (
    echo Could not find the Vue client app at "%CLIENT_APP%".
    exit /b 1
)

pushd "%CLIENT_APP%"
if errorlevel 1 exit /b %errorlevel%

call npm.cmd install --no-audit --no-fund
if errorlevel 1 (
    popd
    exit /b 1
)

call npm.cmd run build
if errorlevel 1 (
    popd
    exit /b 1
)

popd

dotnet run --project "%PROJECT%" --urls "http://localhost:8080"
set "EXIT_CODE=%errorlevel%"

endlocal & exit /b %EXIT_CODE%
