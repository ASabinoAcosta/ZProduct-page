[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$BackupFile,
    [string]$HostName = "localhost",
    [int]$Port = 5432,
    [string]$TargetDatabase = "zpage_restore_test",
    [string]$Username = "postgres"
)

$ErrorActionPreference = "Stop"
$createdb = Get-Command "createdb" -ErrorAction SilentlyContinue
$pgRestore = Get-Command "pg_restore" -ErrorAction SilentlyContinue
if (-not $createdb -or -not $pgRestore) {
    throw "No se encontraron createdb y/o pg_restore. Instala PostgreSQL o agrega su carpeta bin al PATH."
}
if (-not (Test-Path -LiteralPath $BackupFile -PathType Leaf)) {
    throw "No existe el archivo de respaldo: $BackupFile"
}
if ($TargetDatabase -notmatch '^[A-Za-z0-9_]+$') {
    throw "El nombre de la base de datos destino contiene caracteres no permitidos."
}
if ($TargetDatabase -eq "zpage") {
    throw "Por seguridad, este script no restaura sobre zpage. Usa una base de pruebas distinta."
}

Write-Host "Se creará una base de datos nueva: $TargetDatabase" -ForegroundColor Yellow
Write-Host "El script no elimina ni sobrescribe bases de datos existentes."
$confirmation = Read-Host "Escribe CREAR para continuar"
if ($confirmation -cne "CREAR") {
    Write-Host "Operación cancelada."
    exit 0
}

$securePassword = Read-Host "Contraseña de PostgreSQL para $Username@$HostName" -AsSecureString
$pointer = [IntPtr]::Zero

try {
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
    $plainPassword = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    $env:PGPASSWORD = $plainPassword

    & $createdb.Source --host $HostName --port $Port --username $Username $TargetDatabase
    if ($LASTEXITCODE -ne 0) {
        throw "No se pudo crear la base destino. Comprueba que no exista y que tengas permisos. No se sobrescribió ninguna base."
    }

    & $pgRestore.Source --host $HostName --port $Port --username $Username --dbname $TargetDatabase `
        --no-owner --no-acl --exit-on-error $BackupFile
    if ($LASTEXITCODE -ne 0) {
        throw "pg_restore terminó con código $LASTEXITCODE. La base destino puede estar parcialmente restaurada; no la uses."
    }

    Write-Host "Restauración completada en la base nueva: $TargetDatabase" -ForegroundColor Green
    Write-Host "Verifica tablas y datos antes de cambiar la cadena de conexión de la aplicación."
}
finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    if ($pointer -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    }
    $plainPassword = $null
    $securePassword.Dispose()
}
