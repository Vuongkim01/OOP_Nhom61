$ErrorActionPreference = 'Stop'
$projectPath = Join-Path $PSScriptRoot '..\tests\TamQuoc.Checks.csproj'
dotnet run --project $projectPath --configuration Release
if ($LASTEXITCODE -ne 0) { throw 'Kiểm thử C# thất bại.' }
