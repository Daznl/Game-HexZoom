# The save's main test (docs/DECISIONS.md 78): a history run without stopping, then the same history saved along the way and
# carried on from every save in a new process. The timeline files and history.txt must be byte for byte the uninterrupted ones
# (history.txt apart from how long it took). One history at a time: about 8 minutes each at 150 years.
#
#   powershell -ExecutionPolicy Bypass -File sim\reference\resume.ps1                          # seed 1, years 1, 50 and 100
#   ... -Seeds 1,2 -SaveAt "1,50,100,winter@60,voyage@60" -World FILE -Years 150 -Keep -NoBuild
# Exit code 0 when everything is identical. The world file is only read.
param(
    [int[]]$Seeds = @(1),
    [string]$SaveAt = '1,50,100',
    [int]$Years = 150,
    [string]$World,
    [switch]$Keep,
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (-not $World) { $World = Join-Path (Split-Path $root -Parent) 'HexZoomWorld\god-world.json' }
if (-not (Test-Path $World)) { Write-Host "No world at $World"; exit 2 }
$World = (Resolve-Path $World).Path
$exe = Join-Path $root 'dotnet\HexZoom.Cli\bin\Release\net9.0\hexzoom.exe'
if (-not $NoBuild) {
    & dotnet build (Join-Path $root 'dotnet\HexZoom.Cli') -c Release --nologo -v q | Out-Host
    if ($LASTEXITCODE -ne 0) { Write-Host 'Build failed.'; exit 2 }
}
$out = Join-Path ([IO.Path]::GetTempPath()) ("sim-resume-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Force $out | Out-Null
$script:failed = 0

# Runs hexzoom history and returns what it said on the way (saves, loads, times).
function Invoke-History([string[]]$more, [string]$folder) {
    $log = Join-Path $out ((Split-Path $folder -Leaf) + '.log')
    $all = @('history', '--world', "`"$World`"", '--years', "$Years", '--pictures', 'no', '--brief', 'yes', '--out', "`"$folder`"") + $more
    $p = Start-Process $exe -ArgumentList $all -NoNewWindow -PassThru -Wait -RedirectStandardOutput "$log.out" -RedirectStandardError $log
    if ($p.ExitCode -ne 0) { Write-Host (Get-Content $log -Raw); throw "hexzoom failed ($($p.ExitCode))" }
    Get-Content "$log.out" | Where-Object { $_ -match '^seed ' } | ForEach-Object { Write-Host "  $_" }
    Get-Content $log | Where-Object { $_ -match '^(saved|loaded|NOT SAVED|WARNING)' } | ForEach-Object { Write-Host "  $_" }
}

function Get-Lines([string]$path) {
    [IO.File]::ReadAllText($path) -replace 'ran in [0-9.]+ s', 'ran in - s'
}

function Compare-Run([string]$whole, [string]$other, [string]$what) {
    foreach ($f in 'timeline.txt', 'timeline.csv', 'timeline-events.csv', 'history.txt') {
        $a = Join-Path $whole $f
        $b = Join-Path $other $f
        $same = if ($f -eq 'history.txt') { (Get-Lines $a) -ceq (Get-Lines $b) }
                else { (Get-FileHash $a -Algorithm SHA256).Hash -eq (Get-FileHash $b -Algorithm SHA256).Hash }
        if ($same) { Write-Host "  $what ${f}: identical ($((Get-Item $b).Length) bytes)" }
        else { $script:failed++; Write-Host "  $what ${f}: DIFFERENT" }
    }
}

foreach ($seed in $Seeds) {
    Write-Host "seed ${seed}: without stopping"
    $whole = Join-Path $out "seed$seed-whole"
    Invoke-History @('--seed', "$seed") $whole

    Write-Host "seed ${seed}: saving at $SaveAt"
    $saving = Join-Path $out "seed$seed-saving"
    $save = Join-Path $out "seed$seed.hxz"
    Invoke-History @('--seed', "$seed", '--save', "`"$save`"", '--save-at', "`"$SaveAt`"") $saving
    Compare-Run $whole $saving 'while saving'

    $files = Get-ChildItem $out -Filter "seed$seed*.hxz" | Sort-Object LastWriteTime
    $wanted = @($SaveAt -split ',').Count
    if ($files.Count -ne $wanted) { $script:failed++; Write-Host "  only $($files.Count) of $wanted saves were made" }
    foreach ($file in $files) {
        Write-Host "seed ${seed}: carrying on from $($file.Name)"
        $resumed = Join-Path $out ("resumed-" + $file.BaseName)
        Invoke-History @('--load', "`"$($file.FullName)`"") $resumed
        Compare-Run $whole $resumed "from $($file.BaseName)"
    }
}

if ($Keep -or $script:failed) { Write-Host "Runs and saves: $out" } else { Remove-Item -Recurse -Force $out }
if ($script:failed) { Write-Host "$script:failed difference(s)."; exit 1 }
Write-Host 'Every history carried on is identical.'
exit 0
