@echo off
setlocal

set "ROOT=%~dp0"
set "CLIENT_APP=%ROOT%BudgetNetWorth\ClientApp"
set "PROJECT=%ROOT%BudgetNetWorth\BudgetNetWorth.csproj"
set "DOTNET_CLI_HOME=%ROOT%.dotnet"
set "APPDATA=%ROOT%.appdata"
set "npm_config_cache=%ROOT%.npm-cache"
set "ASPNETCORE_ENVIRONMENT=Development"

echo Starting Budget Net Worth...
echo.
echo App URL: http://localhost:8080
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
