<#
  Builds one deployable folder: the API with the compiled Angular app inside wwwroot.
  Usage: .\deployment\publish.ps1 [-Output C:\path]
#>
param([string]$Output = (Join-Path $PSScriptRoot 'out'))
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$web = Join-Path $root 'frontend\gradex-angular'

Push-Location $web
try {
    npm.cmd ci; if ($LASTEXITCODE) { throw 'npm ci failed' }
    npm.cmd run build; if ($LASTEXITCODE) { throw 'Angular build failed' }
} finally { Pop-Location }

dotnet publish (Join-Path $root 'backend\GradeX.API') -c Release -o $Output; if ($LASTEXITCODE) { throw 'dotnet publish failed' }
New-Item -ItemType Directory -Force (Join-Path $Output 'wwwroot') | Out-Null
Copy-Item (Join-Path $web 'dist\gradex-angular\browser\*') (Join-Path $Output 'wwwroot') -Recurse -Force
Write-Host "Published to $Output"
