param(
    [switch]$SkipInit
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$cliProject = Join-Path $repoRoot "PracticeDev.Cli\PracticeDev.Cli.csproj"
$nupkgDir = Join-Path $repoRoot "PracticeDev.Cli\nupkg"

Write-Host "Packing PracticeDev.Cli..." -ForegroundColor Cyan
dotnet pack $cliProject -c Release -o $nupkgDir --nologo

Write-Host "Installing/updating global dotnet tool 'pd'..." -ForegroundColor Cyan
dotnet tool uninstall -g PracticeDev.Cli 2>$null | Out-Null
dotnet tool install -g PracticeDev.Cli --add-source $nupkgDir --no-cache

if (-not $SkipInit) {
    Write-Host "Registering default workspace: $repoRoot" -ForegroundColor Cyan
    pd init $repoRoot
}

Write-Host ""
Write-Host "Done. Run 'pd status' from any directory." -ForegroundColor Green
