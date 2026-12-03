[CmdletBinding()]
param(
    [string]$HostName = "localhost",
    [int]$Port = 5432,
    [string]$Database = "zpage",
    [string]$Username = "postgres",
    [string]$OutputDirectory = (Join-Path $PSScriptRoot "..\backups")
)

$ErrorActionPreference = "Stop"
$pgDump = Get-Command "pg_dump" -ErrorAction SilentlyContinue
if (-not $pgDump) {
    throw "No se encontró pg_dump. Instala PostgreSQL o agrega su carpeta bin al PATH."
}
if ($Database -notmatch '^[A-Za-z0-9_]+$') {
    throw "El nombre de la base de datos contiene caracteres no permitidos."
}

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$backupPath = Join-Path $OutputDirectory "${Database}-${timestamp}.dump"
$securePassword = Read-Host "Contraseña de PostgreSQL para $Username@$HostName/$Database" -AsSecureString
$pointer = [IntPtr]::Zero

try {
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
    $plainPassword = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    $env:PGPASSWORD = $plainPassword

    & $pgDump.Source --host $HostName --port $Port --username $Username --dbname $Database `
        --format=custom --no-owner --no-acl --file $backupPath

    if ($LASTEXITCODE -ne 0) {
        Remove-Item -LiteralPath $backupPath -ErrorAction SilentlyContinue
        throw "pg_dump terminó con código $LASTEXITCODE. No se considera válido el respaldo."
    }

    Write-Host "Respaldo creado: $backupPath" -ForegroundColor Green
    Write-Host "Protege este archivo: contiene datos comerciales y hashes de contraseñas." -ForegroundColor Yellow
}
finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    if ($pointer -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    }
    $plainPassword = $null
    $securePassword.Dispose()
}
