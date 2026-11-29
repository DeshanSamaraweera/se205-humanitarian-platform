# Creates or updates the database from the migrations in the repository. Run from the repository root.
# Needs SQL Server LocalDB (installed with Visual Studio) or the connection string in appsettings.json changed.
$ErrorActionPreference = 'Stop'

if (-not (Get-Command dotnet-ef -ErrorAction SilentlyContinue)) {
  Write-Host 'Installing the dotnet-ef tool (once)...'
  dotnet tool install --global dotnet-ef --version 10.*
}

dotnet ef database update -p src/HumanitarianPlatform.Infrastructure -s src/HumanitarianPlatform.Api
if ($LASTEXITCODE -ne 0) { throw 'The database update failed. Read the message above.' }

Write-Host 'Database is up to date. Start the API once in Development to add roles, demo accounts and sample data.'
