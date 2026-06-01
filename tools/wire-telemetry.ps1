# P1.7 — Wire AddBharatTelemetry + MapBharatMetrics into all 20 composition
# roots (19 services + ApiGateway). Idempotent.
# Reason-trace Ns: cinema.prelaunch.telemetry.

$ErrorActionPreference = 'Stop'

$programs = Get-ChildItem -Path src -Recurse -Filter "Program.cs" `
    | Where-Object { $_.FullName -notmatch '\\bin\\|\\obj\\' }

Write-Host "Found $($programs.Count) Program.cs files."

$serviceCount = 0
$gatewayCount = 0
foreach ($p in $programs) {
    $rel  = $p.FullName.Substring($PWD.Path.Length + 1)
    $text = Get-Content -LiteralPath $p.FullName -Raw

    # Service name = directory containing Program.cs.
    $svcName = Split-Path -Leaf (Split-Path -Parent $p.FullName)

    # 1) using directive (after the existing SharedLibrary.Security.ServiceAuth using).
    if ($text -notmatch 'using\s+SharedLibrary\.Diagnostics\s*;') {
        $u = New-Object System.Text.RegularExpressions.Regex '(?m)^using\s+SharedLibrary\.Security\.ServiceAuth\s*;\s*$'
        $text = $u.Replace($text, "using SharedLibrary.Security.ServiceAuth;`r`nusing SharedLibrary.Diagnostics;", 1)
    }

    # 2) AddBharatTelemetry call — inject directly AFTER AddBharatServiceAuth
    #    (services) OR AFTER AddBharatGatewayAuth (gateway).
    if ($text -notmatch 'AddBharatTelemetry\s*\(') {
        if ($text -match 'AddBharatServiceAuth\(builder\.Configuration, builder\.Environment\);') {
            $injection = "`r`nbuilder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, `"$svcName`");"
            $text = $text -replace [regex]::Escape('builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);'),
                                   ('builder.Services.AddBharatServiceAuth(builder.Configuration, builder.Environment);' + $injection)
            $serviceCount++
        } elseif ($text -match 'AddBharatGatewayAuth\s*\(') {
            $injection = "`r`nbuilder.Services.AddBharatTelemetry(builder.Configuration, builder.Environment, `"ApiGateway`");"
            $rx = New-Object System.Text.RegularExpressions.Regex '(builder\.Services\.AddBharatGatewayAuth\([^;]*?\);)'
            $text = $rx.Replace($text, "`$1$injection", 1)
            $gatewayCount++
        } else {
            throw "$rel : no AddBharatServiceAuth/AddBharatGatewayAuth call found to anchor telemetry."
        }
    }

    # 3) MapBharatMetrics call — inject directly AFTER the /health map.
    if ($text -notmatch 'MapBharatMetrics\s*\(') {
        $rx = New-Object System.Text.RegularExpressions.Regex '(app\.MapHealthChecks\("/health"\)\.AllowAnonymous\(\);)'
        $text = $rx.Replace($text, "`$1`r`napp.MapBharatMetrics();", 1)
    }

    Set-Content -LiteralPath $p.FullName -Value $text -NoNewline
}

Write-Host "Telemetry wired: $serviceCount services + $gatewayCount gateway."
