$ErrorActionPreference = 'Stop'

$executable = Join-Path $PSScriptRoot 'Ritrama2025.exe'
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw "No se encontro Ritrama2025.exe en la carpeta publicada: $PSScriptRoot"
}

$securePassword = Read-Host 'Contrasena SQL para Ritrama Produccion' -AsSecureString
$plainPassword = [System.Net.NetworkCredential]::new('', $securePassword).Password
$connection = [System.Data.Common.DbConnectionStringBuilder]::new()
$connection['Data Source'] = 'RITRAMASRV01'
$connection['Initial Catalog'] = 'RITRAMA2026-PRO'
$connection['User ID'] = 'Npino'
$connection['Password'] = $plainPassword
$connection['Encrypt'] = 'True'
$connection['TrustServerCertificate'] = 'True'
$connection['Connect Timeout'] = '15'

$exitCode = 1
$previousEnvironment = $env:DOTNET_ENVIRONMENT
try {
    # Forzar Produccion: el default del código es Development (desarrollo local).
    $env:DOTNET_ENVIRONMENT = 'Production'
    $env:ConnectionStringsEnvironment__Produccion = $connection.ConnectionString
    Push-Location $PSScriptRoot
    try {
        & $executable
        $exitCode = $LASTEXITCODE
    }
    finally {
        Pop-Location
    }
}
finally {
    Remove-Item Env:\ConnectionStringsEnvironment__Produccion -ErrorAction SilentlyContinue
    $env:DOTNET_ENVIRONMENT = $previousEnvironment
    $connection.Clear()
    $plainPassword = $null
    $securePassword.Dispose()
}

exit $exitCode
