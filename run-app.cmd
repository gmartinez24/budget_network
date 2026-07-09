@echo off
setlocal

set "ROOT=%~dp0"
set "DOTNET_CLI_HOME=%ROOT%.dotnet"
set "APPDATA=%ROOT%.appdata"
set "npm_config_cache=%ROOT%.npm-cache"
set "ASPNETCORE_ENVIRONMENT=Development"

echo Starting Budget Net Worth...
echo.
echo App URL: http://localhost:8080
echo Press Ctrl+C in this window to stop the app.
echo.

npm.cmd install --prefix "%ROOT%BudgetNetWorth\ClientApp"
if errorlevel 1 exit /b %errorlevel%

npm.cmd run build --prefix "%ROOT%BudgetNetWorth\ClientApp"
if errorlevel 1 exit /b %errorlevel%

dotnet run --project "%ROOT%BudgetNetWorth\BudgetNetWorth.csproj" --urls "http://localhost:8080"

endlocal
