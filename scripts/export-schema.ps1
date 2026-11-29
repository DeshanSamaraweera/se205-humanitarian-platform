# Writes db/schema.sql: every table, index and constraint, as a SQL script that can be run on an empty database.
# Idempotent: it checks the migration history first, so running it twice does no harm. Run from the repository root.
$ErrorActionPreference = 'Stop'

dotnet ef migrations script --idempotent -p src/HumanitarianPlatform.Infrastructure -s src/HumanitarianPlatform.Api -o db/schema.sql
if ($LASTEXITCODE -ne 0) { throw 'Exporting the schema failed. Read the message above.' }

Write-Host 'Wrote db/schema.sql. Roles, demo accounts and sample data are added by the API on first start in Development.'
