$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$www = Join-Path $root 'src\CardiRaite.Api\wwwroot'
$program = Get-Content (Join-Path $root 'src\CardiRaite.Api\Program.cs') -Raw
$auth = Get-Content (Join-Path $root 'src\CardiRaite.Api\Controllers\AuthController.cs') -Raw
$reservas = Get-Content (Join-Path $root 'src\CardiRaite.Api\Controllers\ReservasController.cs') -Raw
$admin = Get-Content (Join-Path $root 'src\CardiRaite.Api\Controllers\AdminController.cs') -Raw
$settings = Get-Content (Join-Path $root 'src\CardiRaite.Api\appsettings.json') -Raw
$publish = Get-Content (Join-Path $root 'src\CardiRaite.Api\Properties\PublishProfiles\Azure.pubxml') -Raw
$app = Get-Content (Join-Path $www 'app.js') -Raw
$manifest = Get-Content (Join-Path $www 'manifest.json') -Raw | ConvertFrom-Json
$allSource = Get-ChildItem $root -Recurse -File |
    Where-Object { $_.FullName -notmatch '\\(bin|obj|logs)\\' } |
    Get-Content -Raw

$checks = [ordered]@{
    'PWA usa logo vectorizado' = ($manifest.icons.src -match 'logo_vectorizado\.svg')
    'No guarda JWT en localStorage' = ($app -notmatch 'cr_token')
    'Cookie de sesión HttpOnly' = ($auth -match 'HttpOnly\s*=\s*true')
    'Rate limiting de autenticación' = ($program -match 'AddRateLimiter' -and $auth -match 'EnableRateLimiting')
    'Cabeceras de seguridad' = ($program -match 'Content-Security-Policy' -and $program -match 'X-Content-Type-Options')
    'Forwarded headers limitados a proxies configurados' = ($program -match 'KnownProxies' -and $program -match 'ForwardLimit\s*=\s*1' -and $program -match 'RequireHeaderSymmetry')
    'No acepta AllowedHosts comodín' = ($settings -notmatch '"AllowedHosts"\s*:\s*"\*"')
    'Reservas filtran estados cancelados y rechazados' = ($reservas -match 'EstadoReserva\.Solicitada' -and $reservas -match 'EstadoReserva\.Activa')
    'Rate limiting global de API' = ($program -match 'GlobalLimiter' -and $program -match 'PermitLimit = 300')
    'Rate limiting de subida de fotos' = ($program -match 'AddPolicy\("uploads"' -and $app -notmatch 'TODO.*rate')
    'Compresión Brotli/Gzip habilitada' = ($program -match 'AddResponseCompression' -and $program -match 'BrotliCompressionProvider' -and $program -match 'UseResponseCompression')
    'Panel admin paginado y buscable' = ($admin -match 'tamanoPagina' -and $admin -match 'buscar' -and $admin -match 'Skip\(')
    'Acciones admin de moderación' = ($admin -match 'CancelarViaje' -and $admin -match 'RevocarConductor')
    'Publicación no borra fotos existentes' = ($publish -match '<DeleteExistingFiles>false</DeleteExistingFiles>')
    'Sin handlers inline CSP' = ($app -notmatch 'onerror=|onclick=|onload=')
    'Health check de aplicación' = ($program -match 'MapHealthChecks\("/health"')
    'Seed demo solo en Development' = ($program -match 'if \(app\.Environment\.IsDevelopment\(\)\)\s*\{\s*CardiRaiteDbContext\.Seed')
    'Sin referencias Halcon' = ($allSource -notmatch '(?i)halcones|halcon')
}

$fallos = $checks.GetEnumerator() | Where-Object { -not $_.Value }
$checks.GetEnumerator() | ForEach-Object {
    '{0}: {1}' -f ($(if ($_.Value) { 'OK' } else { 'FALLO' }), $_.Key)
}
if ($fallos) { throw "Fallaron $($fallos.Count) verificaciones de producción." }
Write-Output 'Todas las verificaciones estáticas de producción pasaron.'
