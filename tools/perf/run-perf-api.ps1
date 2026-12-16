# Starts a published API (Production settings) against the performance database, for tools/perf/load-test.js.
#   powershell -ExecutionPolicy Bypass -File tools/perf/run-perf-api.ps1 -Folder C:\temp\gymapi-perf-base
param(
    [string]$Folder = "C:\temp\gymapi-perf",
    [string]$Database = "GymPerf",
    [string]$Url = "https://localhost:7090"
)
Set-Location $Folder
$env:ASPNETCORE_ENVIRONMENT = "Production"
$env:ASPNETCORE_URLS = $Url
$env:ConnectionStrings__DefaultConnection = "Server=.;Database=$Database;Trusted_Connection=true;TrustServerCertificate=true"
$env:Jwt__Key = "perf-only-" + [guid]::NewGuid().ToString("N") + [guid]::NewGuid().ToString("N")
$env:SuperAdmin__Email = "superadmin@perf.local"
$env:SuperAdmin__Password = "PerfSuper@2026"
$env:Email__FrontendBaseUrl = "http://localhost:3000"
$env:Smtp__Enabled = "false"
$env:Reminders__Enabled = "false"
$env:RateLimiting__AuthPermitLimit = "100000"
$env:RateLimiting__RefreshPermitLimit = "100000"
$env:RateLimiting__ExpensivePermitLimit = "100000"
$env:Hosting__HttpsRedirection = "false"
$env:DataProtection__KeysPath = "$env:TEMP\gym-perf-keys"
$env:Serilog__MinimumLevel__Default = "Warning"
dotnet GymManagementAPI.dll
