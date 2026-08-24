#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+(?:[-.][0-9A-Za-z.-]+)?$')]
    [string]$Version
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$RootDir = Split-Path -Parent $PSScriptRoot
$OutDir = Join-Path $RootDir 'artifacts\nuget'
$ContractsProject = Join-Path $RootDir 'src\IranSMS\IranSMS.csproj'
$ClientProject = Join-Path $RootDir 'src\IranSMS.Extensions.DependencyInjection\IranSMS.Extensions.DependencyInjection.csproj'

function Invoke-DotNet {
    param([Parameter(Mandatory)][string[]]$Arguments)

    & dotnet @Arguments
    if($LASTEXITCODE -ne 0) {
        throw "dotnet failed ($LASTEXITCODE): dotnet $($Arguments -join ' ')"
    }
}

if(Test-Path -LiteralPath $OutDir) {
    Remove-Item -LiteralPath $OutDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

Invoke-DotNet @('restore', $ContractsProject)
Invoke-DotNet @('restore', $ClientProject)

foreach($Project in @($ContractsProject, $ClientProject)) {
    Invoke-DotNet @(
        'pack', $Project,
        '--configuration', 'Release',
        '--no-restore',
        '--output', $OutDir,
        "/p:Version=$Version",
        "/p:PackageVersion=$Version"
    )
}

$Expected = @(
    "IranSMS.$Version.nupkg",
    "IranSMS.$Version.snupkg",
    "IranSMS.Extensions.DependencyInjection.$Version.nupkg",
    "IranSMS.Extensions.DependencyInjection.$Version.snupkg"
)

foreach($Name in $Expected) {
    $Path = Join-Path $OutDir $Name
    if(-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "Expected NuGet artifact missing: $Path"
    }
}

$ChecksumPath = Join-Path $OutDir 'SHA256SUMS'
$ChecksumLines = foreach($Name in $Expected | Sort-Object) {
    $Path = Join-Path $OutDir $Name
    $Hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash.ToLowerInvariant()
    "$Hash  $Name"
}
[IO.File]::WriteAllLines($ChecksumPath, $ChecksumLines, [Text.UTF8Encoding]::new($false))

Write-Host "PASS | NuGet packages created"
Write-Host "VERSION=$Version"
Write-Host "OUTPUT=$OutDir"
Write-Host "CHECKSUMS=$ChecksumPath"
