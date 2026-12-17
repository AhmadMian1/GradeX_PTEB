<#
  One-time developer setup. Stores random keys and the first Super Admin password in .NET user secrets,
  outside the repository. Existing values are kept, so it is safe to run again.
#>
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '..\backend\GradeX.API'
$existing = (dotnet user-secrets list --project $project) -join "`n"

function New-Key { $bytes = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes); [Convert]::ToBase64String($bytes) }
function Set-Secret([string]$name, [string]$value) {
    if ($existing -match "(?m)^$([regex]::Escape($name)) = ") { Write-Host "Kept    $name"; return }
    dotnet user-secrets set $name $value --project $project | Out-Null
    Write-Host "Created $name"
}

Set-Secret 'Security:JwtSigningKey' (New-Key)
Set-Secret 'Security:EncryptionKey' (New-Key)
Set-Secret 'BootstrapAdmin:Username' 'superadmin'
Set-Secret 'BootstrapAdmin:FullName' 'System Administrator'
Set-Secret 'BootstrapAdmin:Email' 'superadmin@gradex.local'
Set-Secret 'BootstrapAdmin:Password' ('Gx@' + ((New-Key) -replace '[^A-Za-z0-9]', '').Substring(0, 12) + '7a')

$password = (dotnet user-secrets list --project $project | Select-String '^BootstrapAdmin:Password = (.*)$').Matches[0].Groups[1].Value
Write-Host ''
Write-Host 'First sign-in (you will scan a QR code, then choose a new password):'
Write-Host "  Username: superadmin"
Write-Host "  Password: $password"
