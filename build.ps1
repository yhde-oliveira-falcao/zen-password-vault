param(
    [string]$Dotnet = 'dotnet',
    [string]$Iscc = '',
    [switch]$SkipInstaller
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot '.build\cli'
$env:NUGET_PACKAGES = Join-Path $PSScriptRoot '.build\packages'
$env:APPDATA = Join-Path $PSScriptRoot '.build\roaming'
$env:LOCALAPPDATA = Join-Path $PSScriptRoot '.build\local'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = '0'
function Invoke-Dotnet([string[]]$Arguments) {
    & $Dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed with exit code $LASTEXITCODE" }
}
foreach ($project in @('tests/ZenVault.Tests/ZenVault.Tests.csproj','tests/ZenVault.UiChecks/ZenVault.UiChecks.csproj')) {
    Invoke-Dotnet @('restore', $project, '--configfile', 'NuGet.Config', '--locked-mode')
    Invoke-Dotnet @('run', '--project', $project, '-c', 'Release', '--no-restore', '-p:BuildInParallel=false', '-p:UseSharedCompilation=false')
}
# Keep dependencies beside the EXE: no single-file extraction to a shared temporary directory.
Invoke-Dotnet @('restore', 'src/ZenVault.App/ZenVault.App.csproj', '--configfile', 'NuGet.Config', '-r', 'win-x64', '--locked-mode')
Invoke-Dotnet @('publish', 'src/ZenVault.App/ZenVault.App.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true', '--no-restore', '-p:PublishSingleFile=false', '-o', 'dist/app')
Copy-Item 'LICENSE' 'dist/app/LICENSE'
Copy-Item 'docs/USER-GUIDE.md' 'dist/app/USER-GUIDE.md'
Copy-Item 'docs/THIRD-PARTY.md' 'dist/app/THIRD-PARTY.md'
New-Item -ItemType Directory -Force 'dist/app/Licenses' | Out-Null
Copy-Item 'docs/licenses/*' 'dist/app/Licenses/'
if (-not $SkipInstaller) {
    if (-not $Iscc) {
        $candidate = Get-Command ISCC.exe -ErrorAction SilentlyContinue
        if ($candidate) { $Iscc = $candidate.Source }
        else {
            foreach ($path in @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 7\ISCC.exe")) {
                if (Test-Path -LiteralPath $path) { $Iscc = $path; break }
            }
        }
    }
    if (-not $Iscc) { throw 'Install Inno Setup, or pass -Iscc with the compiler path.' }
    & $Iscc /Qp 'installer/ZenVault.iss'
    if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
    Get-FileHash 'dist/ZenPasswordVault-1.0.0-Setup-x64.exe' -Algorithm SHA256 | ForEach-Object { "$($_.Hash.ToLowerInvariant())  ZenPasswordVault-1.0.0-Setup-x64.exe" } | Set-Content 'dist/SHA256SUMS.txt'
}
