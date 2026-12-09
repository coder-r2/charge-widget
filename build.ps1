<#
.SYNOPSIS
    One-command build entry point for Charge Widget (PLAN P0.5).

.EXAMPLE
    ./build.ps1            # build (Debug)
    ./build.ps1 test       # build + run unit tests
    ./build.ps1 publish    # single-file, self-contained exe -> artifacts/ChargeWidget.exe
#>
[CmdletBinding()]
param(
    [ValidateSet('build', 'test', 'publish', 'clean')]
    [string]$Target = 'build',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration
)

$ErrorActionPreference = 'Stop'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

$root      = $PSScriptRoot
$solution  = Join-Path $root 'ChargeWidget.sln'
$appProj   = Join-Path $root 'src\ChargeWidget\ChargeWidget.csproj'
$artifacts = Join-Path $root 'artifacts'

if (-not $Configuration) {
    if ($Target -eq 'publish') { $Configuration = 'Release' } else { $Configuration = 'Debug' }
}

function Invoke-Dotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($args -join ' ') failed with exit code $LASTEXITCODE" }
}

switch ($Target) {
    'build' {
        Invoke-Dotnet build $solution -c $Configuration
    }
    'test' {
        Invoke-Dotnet test $solution -c $Configuration
    }
    'publish' {
        if (Test-Path $artifacts) { Remove-Item $artifacts -Recurse -Force }
        # Publish settings (self-contained, single-file, compressed) live in ChargeWidget.csproj.
        Invoke-Dotnet publish $appProj -c $Configuration -o $artifacts
        $exe = Join-Path $artifacts 'ChargeWidget.exe'
        if (-not (Test-Path $exe)) { throw "Publish did not produce $exe" }
        $extra = Get-ChildItem $artifacts -File | Where-Object { $_.Name -ne 'ChargeWidget.exe' }
        if ($extra) { throw "Publish produced extra files (expected a single exe): $($extra.Name -join ', ')" }
        $mb = [math]::Round((Get-Item $exe).Length / 1MB, 1)
        Write-Host "Published $exe ($mb MB)"
    }
    'clean' {
        Invoke-Dotnet clean $solution -c $Configuration
        if (Test-Path $artifacts) { Remove-Item $artifacts -Recurse -Force }
    }
}
