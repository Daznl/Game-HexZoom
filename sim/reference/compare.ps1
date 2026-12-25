# Reruns the reference histories with the sim as it is now and compares them byte for byte with
# the ones saved from God Simulator Rebuilt (detailed-terrain, 8998d86) before it moved here.
# The god simulator plan's test for "nothing changed": every file must be identical.
#
#   powershell -ExecutionPolicy Bypass -File sim\reference\compare.ps1            # all of them
#   powershell -ExecutionPolicy Bypass -File sim\reference\compare.ps1 -Only everly-seed1
#   ... -Keep   keeps the new runs (their folder is printed), -NoBuild skips the build,
#   -OneAtATime runs them one after another, for timings
#
# Each history is a folder here holding timeline.txt, timeline.csv and timeline-events.csv.
# A folder with a world.txt runs on that world (a path; %APPDATA% and the like are expanded) and
# checks the file against world.sha256 first; without one it runs on the bundled sim/Data/world1.json.
# The runs go side by side, one process each (Release). Exit code 0 when all are identical.
param(
    [string[]]$Only,
    [switch]$Keep,
    [switch]$NoBuild,
    [switch]$OneAtATime   # run them one after another (steadier timings) instead of side by side
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$tests = Join-Path (Split-Path $here -Parent) 'Tests'
$files = 'timeline.txt', 'timeline.csv', 'timeline-events.csv'

$histories = Get-ChildItem $here -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'timeline.csv') }
if ($Only) { $histories = $histories | Where-Object { $Only -contains $_.Name } }
if (-not $histories) { Write-Host 'No reference histories found.'; exit 2 }

if (-not $NoBuild) {
    & dotnet build $tests -c Release --nologo -v q | Out-Host
    if ($LASTEXITCODE -ne 0) { Write-Host 'Build failed.'; exit 2 }
}

$out = Join-Path ([IO.Path]::GetTempPath()) ("sim-compare-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Force $out | Out-Null
$runs = @()
$skipped = @()
foreach ($h in $histories) {
    $seed = [int]($h.Name -replace '^.*seed(\d+)$', '$1')
    $world = ''
    $worldTxt = Join-Path $h.FullName 'world.txt'
    if (Test-Path $worldTxt) {
        $world = [Environment]::ExpandEnvironmentVariables((Get-Content $worldTxt -TotalCount 1).Trim())
        if (-not (Test-Path $world)) { $skipped += "$($h.Name): world not found ($world)"; continue }
        $want = (Get-Content (Join-Path $h.FullName 'world.sha256') -TotalCount 1).Trim()
        $have = (Get-FileHash $world -Algorithm SHA256).Hash
        if ($want -ne $have) { $skipped += "$($h.Name): world file changed since the reference ($world)"; continue }
    }
    $dir = Join-Path $out $h.Name
    New-Item -ItemType Directory -Force $dir | Out-Null
    $env:HISTORY_OUT = $dir
    $env:HISTORY_SEED = "$seed"
    $env:HISTORY_YEARS = '150'
    $env:HISTORY_WORLD = $world
    $p = Start-Process dotnet -ArgumentList @('test', "`"$tests`"", '-c', 'Release', '--no-build', '--nologo',
        '--filter', 'FullyQualifiedName~ReferenceHistory') -NoNewWindow -PassThru `
        -RedirectStandardOutput (Join-Path $out "$($h.Name).log") -RedirectStandardError (Join-Path $out "$($h.Name).err")
    $null = $p.Handle # Windows PowerShell forgets a process's times unless its handle is taken now
    $run = [pscustomobject]@{ Name = $h.Name; Ref = $h.FullName; Dir = $dir; Process = $p; Start = Get-Date; Seconds = 0 }
    $runs += $run
    if ($OneAtATime) { $p.WaitForExit(); $run.Seconds = ((Get-Date) - $run.Start).TotalSeconds }
    Write-Host "Started $($h.Name) (seed $seed$(if ($world) { ", $(Split-Path $world -Leaf)" }))"
}
Remove-Item Env:HISTORY_OUT, Env:HISTORY_SEED, Env:HISTORY_YEARS, Env:HISTORY_WORLD -ErrorAction SilentlyContinue

$failed = 0
foreach ($r in $runs) {
    $r.Process.WaitForExit()
    $secs = if ($r.Seconds) { [int]$r.Seconds } else { [int]($r.Process.ExitTime - $r.Process.StartTime).TotalSeconds }
    foreach ($f in $files) {
        $a = Join-Path $r.Ref $f
        $b = Join-Path $r.Dir $f
        if (-not (Test-Path $b)) { Write-Host "$($r.Name) ${f}: NOT WRITTEN (see $out\$($r.Name).log)"; $failed++; continue }
        $same = (Get-FileHash $a -Algorithm SHA256).Hash -eq (Get-FileHash $b -Algorithm SHA256).Hash
        if ($same) { Write-Host "$($r.Name) ${f}: identical ($((Get-Item $a).Length) bytes)" }
        else {
            $failed++
            $ra = Get-Content $a; $rb = Get-Content $b
            $n = 0; while ($n -lt [Math]::Min($ra.Count, $rb.Count) -and $ra[$n] -ceq $rb[$n]) { $n++ }
            Write-Host "$($r.Name) ${f}: DIFFERENT from line $($n + 1)"
            if ($n -lt $ra.Count) { Write-Host "  reference: $($ra[$n])" }
            if ($n -lt $rb.Count) { Write-Host "  now:       $($rb[$n])" }
        }
    }
    Write-Host "  ($($r.Name) ran $secs s)"
}
foreach ($s in $skipped) { Write-Host "SKIPPED $s" }

if ($Keep -or $failed) { Write-Host "New runs: $out" } else { Remove-Item -Recurse -Force $out }
if ($failed) { Write-Host "$failed file(s) differ."; exit 1 }
if ($skipped) { Write-Host "All that ran are identical; $($skipped.Count) skipped."; exit 3 }
Write-Host "All $($runs.Count) histories identical."
exit 0
