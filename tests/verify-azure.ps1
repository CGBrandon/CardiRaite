[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^https://')]
    [string]$BaseUrl,
    [string]$TestEmail,
    [string]$TestPassword
)

$ErrorActionPreference = 'Stop'
$base = $BaseUrl.TrimEnd('/')
$passed = 0
$failed = 0

function Assert-Check([string]$Name, [bool]$Condition, [string]$Detail = '') {
    if ($Condition) {
        Write-Output "OK: $Name"
        $script:passed++
    } else {
        Write-Output "FALLO: $Name $Detail"
        $script:failed++
    }
}

try {
    $health = Invoke-WebRequest "$base/health" -UseBasicParsing -TimeoutSec 20
    Assert-Check 'Health de aplicación y SQL' ($health.StatusCode -eq 200) "HTTP $($health.StatusCode)"
} catch {
    Assert-Check 'Health de aplicación y SQL' $false $_.Exception.Message
}

try {
    $live = Invoke-WebRequest "$base/health/live" -UseBasicParsing -TimeoutSec 20
    Assert-Check 'Health liveness' ($live.StatusCode -eq 200) "HTTP $($live.StatusCode)"
} catch {
    Assert-Check 'Health liveness' $false $_.Exception.Message
}

try {
    $manifest = Invoke-WebRequest "$base/manifest.json" -UseBasicParsing -TimeoutSec 20
    $json = $manifest.Content | ConvertFrom-Json
    $logo = @($json.icons | Where-Object { $_.src -match 'logo_vectorizado\.svg' }).Count -gt 0
    Assert-Check 'Manifest servido' ($manifest.StatusCode -eq 200)
    Assert-Check 'Manifest usa logo oficial' $logo
} catch {
    Assert-Check 'Manifest PWA' $false $_.Exception.Message
}

try {
    $logo = Invoke-WebRequest "$base/logo_vectorizado.svg" -UseBasicParsing -TimeoutSec 20
    Assert-Check 'Logo oficial servido' ($logo.StatusCode -eq 200 -and $logo.Content -match '<svg')
} catch {
    Assert-Check 'Logo oficial servido' $false $_.Exception.Message
}

try {
    $unauth = Invoke-WebRequest "$base/api/usuarios/yo" -UseBasicParsing -SkipHttpErrorCheck -TimeoutSec 20
    Assert-Check 'API protegida sin sesión' ($unauth.StatusCode -eq 401) "HTTP $($unauth.StatusCode)"
} catch {
    Assert-Check 'API protegida sin sesión' $false $_.Exception.Message
}

if ($TestEmail -and $TestPassword) {
    try {
        $body = @{ correoInstitucional = $TestEmail; password = $TestPassword } | ConvertTo-Json
        $login = Invoke-WebRequest "$base/api/auth/login" -Method Post -ContentType 'application/json' -Body $body -SessionVariable session -TimeoutSec 20
        Assert-Check 'Login de prueba' ($login.StatusCode -eq 200)
        $me = Invoke-WebRequest "$base/api/usuarios/yo" -WebSession $session -UseBasicParsing -TimeoutSec 20
        Assert-Check 'Sesión por cookie HttpOnly' ($me.StatusCode -eq 200)
    } catch {
        Assert-Check 'Login/sesión de prueba' $false $_.Exception.Message
    }
} else {
    Write-Output 'AVISO: omitiendo login; proporciona -TestEmail y -TestPassword para probar sesión.'
}

Write-Output "Resultado: $passed correctas, $failed fallidas."
if ($failed -gt 0) { exit 1 }
