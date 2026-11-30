$ErrorActionPreference = 'Stop'
$name = if ($env:POSTGRES_DB) { $env:POSTGRES_DB } else { 'ecma_dev' }
if ($name -notmatch '(?i)(dev|test)') { throw "Refusing to reset database '$name'; its name must contain dev or test." }
$postgresHost = if ($env:POSTGRES_HOST) { $env:POSTGRES_HOST } else { 'localhost' }
$postgresPort = if ($env:POSTGRES_PORT) { $env:POSTGRES_PORT } else { '5432' }
$env:ConnectionStrings__ECMA = "Host=$postgresHost;Port=$postgresPort;Database=$name;Username=$($env:POSTGRES_USER);Password=$($env:POSTGRES_PASSWORD)"
dotnet run --project src/ECMA.Web/ECMA.Web.csproj -- --reset-db
if ($LASTEXITCODE -ne 0) { throw 'Database reset failed.' }
