#requires -Version 7.0
[CmdletBinding()]
param(
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+(?:[-.][0-9A-Za-z.-]+)?$')]
    [string]$Version = '1.0.0'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$Repo = 'C:\Topshipping\Platform-Archive\Source\IranSMS'
$PackScript = Join-Path $Repo 'scripts\pack-client.ps1'
$NuGetDir = Join-Path $Repo 'artifacts\nuget'
$NuGetUploadUrl = 'https://www.nuget.org/packages/manage/upload'

function Write-Step {
    param(
        [Parameter(Mandatory)][string]$Level,
        [Parameter(Mandatory)][string]$Message
    )
    Write-Host "$Level | $Message"
}

function Invoke-Native {
    param(
        [Parameter(Mandatory)][string]$File,
        [Parameter(Mandatory)][string[]]$Arguments,
        [Parameter(Mandatory)][string]$Label
    )

    & $File @Arguments
    if($LASTEXITCODE -ne 0) {
        throw "$Label failed with exit code $LASTEXITCODE"
    }
}

function Find-Chrome {
    $Candidates = @(
        "$env:ProgramFiles\Google\Chrome\Application\chrome.exe",
        "${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe",
        "$env:LOCALAPPDATA\Google\Chrome\Application\chrome.exe"
    ) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }

    foreach($Path in $Candidates) {
        if(Test-Path -LiteralPath $Path -PathType Leaf) {
            return $Path
        }
    }

    foreach($RegistryPath in @(
        'Registry::HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe',
        'Registry::HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe'
    )) {
        try {
            $Value = (Get-ItemProperty -LiteralPath $RegistryPath -ErrorAction Stop).'(default)'
            if(-not [string]::IsNullOrWhiteSpace($Value) -and
               (Test-Path -LiteralPath $Value -PathType Leaf)) {
                return $Value
            }
        }
        catch {
            # Continue discovery.
        }
    }

    $Cmd = Get-Command chrome.exe -ErrorAction SilentlyContinue
    if($null -ne $Cmd -and -not [string]::IsNullOrWhiteSpace($Cmd.Source)) {
        return $Cmd.Source
    }

    throw 'Google Chrome was not found.'
}

try {
    Write-Step 'INFO' 'IranSMS NuGet local test + pack + upload helper'
    Write-Step 'INFO' "version=$Version"
    Write-Step 'INFO' "repo=$Repo"

    if(-not (Test-Path -LiteralPath $Repo -PathType Container)) {
        throw "Repository not found: $Repo"
    }

    if(-not (Test-Path -LiteralPath $PackScript -PathType Leaf)) {
        throw "Pack script not found: $PackScript"
    }

    foreach($Command in @('git.exe','dotnet.exe','pwsh.exe','explorer.exe')) {
        if(-not (Get-Command $Command -ErrorAction SilentlyContinue)) {
            throw "Required command not found: $Command"
        }
    }

    # Fail closed if there are multiple/no tracked solutions.
    $TrackedSolutions = @(
        & git.exe -C $Repo ls-files -- '*.sln' '*.slnx' |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
    )
    if($LASTEXITCODE -ne 0) {
        throw 'Unable to discover tracked solution files.'
    }

    if(@($TrackedSolutions).Count -ne 1) {
        throw "Expected exactly one tracked .sln/.slnx, found $(@($TrackedSolutions).Count): $($TrackedSolutions -join ', ')"
    }

    $SolutionRelative = $TrackedSolutions[0]
    $Solution = Join-Path $Repo ($SolutionRelative -replace '/', '\')

    if(-not (Test-Path -LiteralPath $Solution -PathType Leaf)) {
        throw "Tracked solution not found on disk: $SolutionRelative"
    }

    Write-Step 'PASS' "solution=$SolutionRelative"

    Write-Step 'INFO' '1/4 restore'
    Invoke-Native 'dotnet.exe' @(
        'restore',
        $Solution
    ) 'dotnet restore'
    Write-Step 'PASS' 'restore'

    Write-Step 'INFO' '2/4 build Release'
    Invoke-Native 'dotnet.exe' @(
        'build',
        $Solution,
        '--configuration','Release',
        '--no-restore'
    ) 'dotnet build'
    Write-Step 'PASS' 'build Release'

    Write-Step 'INFO' '3/4 tests'
    Invoke-Native 'dotnet.exe' @(
        'test',
        $Solution,
        '--configuration','Release',
        '--no-build',
        '--no-restore'
    ) 'dotnet test'
    Write-Step 'PASS' 'tests'

    Write-Step 'INFO' '4/4 local NuGet pack'
    & pwsh.exe -NoProfile -ExecutionPolicy Bypass -File $PackScript -Version $Version
    if($LASTEXITCODE -ne 0) {
        throw "pack-client.ps1 failed with exit code $LASTEXITCODE"
    }
    Write-Step 'PASS' 'pack-client.ps1'

    $ExpectedArtifacts = @(
        "IranSMS.$Version.nupkg",
        "IranSMS.$Version.snupkg",
        "IranSMS.Extensions.DependencyInjection.$Version.nupkg",
        "IranSMS.Extensions.DependencyInjection.$Version.snupkg",
        'SHA256SUMS'
    )

    foreach($Name in $ExpectedArtifacts) {
        $Path = Join-Path $NuGetDir $Name
        if(-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
            throw "Expected artifact missing: $Path"
        }
    }

    Write-Step 'PASS' 'expected NuGet artifacts verified'

    Write-Host ''
    Write-Host 'NuGet output:'
    Get-ChildItem -LiteralPath $NuGetDir -File |
        Where-Object { $_.Name -in $ExpectedArtifacts } |
        Sort-Object Name |
        ForEach-Object {
            $SizeKB = [Math]::Round($_.Length / 1KB, 1)
            Write-Host "  $($_.Name)  ($SizeKB KB)"
        }

    # Only open UI after all technical gates passed.
    $Chrome = Find-Chrome
    Write-Step 'PASS' "chrome=$Chrome"

    Start-Process -FilePath 'explorer.exe' -ArgumentList @($NuGetDir)
    Start-Process -FilePath $Chrome -ArgumentList @($NuGetUploadUrl)

    Write-Host ''
    Write-Host 'RESULT | PASS'
    Write-Host "VERSION | $Version"
    Write-Host 'TESTS | PASS'
    Write-Host 'PACKAGE | PASS'
    Write-Host "NUGET_FOLDER | $NuGetDir"
    Write-Host "NUGET_UPLOAD | $NuGetUploadUrl"
    Write-Host 'NEXT | Upload the .nupkg files to nuget.org'
    exit 0
}
catch {
    Write-Host ''
    Write-Host "RESULT | FAIL | $($_.Exception.Message)"
    Write-Host 'PACKAGE_UPLOAD_PAGE_OPENED | false'
    Write-Host 'NUGET_FOLDER_OPENED | false'
    exit 1
}
