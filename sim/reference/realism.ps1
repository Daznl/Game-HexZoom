# The measuring stick of docs/REAL_WORLD_PLAN.md section 2: runs a history for each seed, side by side in processes of their own,
# and writes OUT\realism-LABEL.md with the figures at years 25, 50, 100 and 150, beside the targets. The world file is copied
# into OUT and only the copy is used. Nothing opens a window. The same build gives the same file, byte for byte.
#
#   powershell -ExecutionPolicy Bypass -File sim\reference\realism.ps1                       # seeds 1-5, 150 years, about 10 minutes
#   ... -World FILE -Seeds 1,2 -Years 100 -Out DIR -Label NAME
#   -NoBuild skips the build; -NoRun makes the table again from the runs already in OUT.
param(
    [string]$World,
    [string]$Seeds = '1,2,3,4,5',   # a string: powershell -File reads 1,2 given to an int[] as the number 12
    [int]$Years = 150,
    [string]$Out,
    [string]$Label = 'base',
    [switch]$NoBuild,
    [switch]$NoRun
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$worlds = Join-Path (Split-Path $root -Parent) 'HexZoomWorld'
if (-not $World) { $World = Join-Path $worlds 'god-world.json' }
if (-not $Out) { $Out = Join-Path $worlds "realism\$Label" }
if (-not (Test-Path $World)) { Write-Host "No world at $World"; exit 2 }
$seedList = @($Seeds -split '[,; ]+' | Where-Object { $_ } | ForEach-Object { [int]$_ })
$inv = [Globalization.CultureInfo]::InvariantCulture
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$runs = Join-Path $Out 'runs'

if (-not $NoRun) {
    if (-not $NoBuild) {
        & dotnet build (Join-Path $root 'dotnet\HexZoom.Cli') -c Release --nologo -v q | Out-Host
        if ($LASTEXITCODE -ne 0) { Write-Host 'Build failed.'; exit 2 }
    }
    $copies = Join-Path $Out 'world'
    New-Item -ItemType Directory -Force $copies | Out-Null
    $copy = Join-Path $copies (Split-Path $World -Leaf)
    Copy-Item $World $copy -Force
    # Old results must not be taken for new ones if a seed fails.
    foreach ($seed in $seedList) {
        foreach ($f in 'timeline.csv', 'timeline-events.csv', 'realism.csv', 'realism-towns.csv', 'realism-race.csv', 'realism-world.csv', 'realism-end.csv') {
            $old = Join-Path $runs "seed-$seed\$f"
            if (Test-Path $old) { Remove-Item $old }
        }
    }
    $exe = Join-Path $root 'dotnet\HexZoom.Cli\bin\Release\net9.0\hexzoom.exe'
    & $exe history --world $copy --years $Years --seeds ($seedList -join ',') --pictures no --realism yes --out $runs | Out-Host
    if ($LASTEXITCODE -ne 0) { Write-Host 'hexzoom history failed.'; exit 1 }
}

$checkpoints = @(25, 50, 100, 150 | Where-Object { $_ -le $Years })
if (-not $checkpoints) { $checkpoints = @($Years) }
# name, decimals, target
$figures = @(
    @('People', 0, ''),
    @('Settlements', 0, ''),
    @('Races extinct (so far)', 1, ''),
    @('Famine events (so far)', 0, ''),
    @('Deaths by hunger (so far)', 0, ''),
    @('Food workers, % of those at work', 1, '60-80 before iron and plough, 50-70 after'),
    @('Land worked, slots a person', 2, '0.3-1.0'),
    @('Land slots standing', 0, ''),
    @('Land slots standing a person', 2, ''),
    @('Settlement growth, % a year (median)', 2, 'at most 1.5-2'),
    @('Urban share, % (tier 3 and up)', 1, 'under 15 before trade_routes, up to 25 after'),
    @('Urban births per death', 2, 'under 1 before sanitation and wells')
)

function Get-Median($values) {
    $sorted = @($values | Sort-Object)
    if ($sorted.Count -eq 0) { return $null }
    $mid = [int][Math]::Floor($sorted.Count / 2)
    if ($sorted.Count % 2) { return $sorted[$mid] }
    return ($sorted[$mid - 1] + $sorted[$mid]) / 2
}

function Format-Figure($value, [int]$decimals) {
    if ($null -eq $value) { return 'n/a' }
    return ([double]$value).ToString("N$decimals", $inv)
}

# results[seed][year] = the figures, in $figures' order
$results = @{}
foreach ($seed in $seedList) {
    $dir = Join-Path $runs "seed-$seed"
    foreach ($f in 'timeline.csv', 'timeline-events.csv', 'realism.csv', 'realism-towns.csv', 'realism-race.csv', 'realism-world.csv', 'realism-end.csv') {
        if (-not (Test-Path (Join-Path $dir $f))) { Write-Host "seed ${seed}: no $f in $dir"; exit 1 }
    }
    $timeline = Import-Csv (Join-Path $dir 'timeline.csv')
    $events = @(Get-Content (Join-Path $dir 'timeline-events.csv') | Select-Object -Skip 1 | ForEach-Object {
        $p = $_ -split ',', 3
        [pscustomobject]@{ year = [int]$p[1]; text = $p[2] }
    })
    $land = Import-Csv (Join-Path $dir 'realism.csv')
    $towns = @(Import-Csv (Join-Path $dir 'realism-towns.csv'))
    $byTown = $towns | Group-Object { "$($_.race)/$($_.town)" }

    $results[$seed] = @{}
    $before = 0
    foreach ($year in $checkpoints) {
        $now = @($timeline | Where-Object { [int]$_.year -eq $year })
        $people = ($now | ForEach-Object { [double]$_.pop } | Measure-Object -Sum).Sum
        $settlements = ($now | Where-Object { [double]$_.pop -gt 0 } | ForEach-Object { [double]$_.towns } | Measure-Object -Sum).Sum
        $extinct = @($events | Where-Object { $_.year -le $year -and $_.text -ceq 'EXTINCT' }).Count
        $famines = @($events | Where-Object { $_.year -le $year -and ($_.text -clike 'HUNGER*' -or $_.text -ceq 'DROUGHT' -or $_.text -ceq 'BLIGHT') }).Count
        $hunger = ($timeline | Where-Object { [int]$_.year -le $year } | ForEach-Object { [double]$_.'d.hunger' } | Measure-Object -Sum).Sum

        $rows = @($land | Where-Object { [int]$_.year -eq $year })
        $food = 0.0; $jobs = 0.0; $worked = 0.0; $standing = 0.0; $alive = 0.0
        foreach ($r in $rows) {
            $food += [double]$r.food_jobs; $jobs += [double]$r.jobs; $worked += [double]$r.land_worked
            $standing += [double]$r.slots_standing; $alive += [double]$r.people
        }

        # Each settlement's own rate over the twenty years up to now, not counting anything before year 30.
        $rates = @()
        foreach ($g in $byTown) {
            $from = [Math]::Max(30, $year - 20)
            $span = @($g.Group | Where-Object { [int]$_.year -ge $from -and [int]$_.year -le $year -and [int]$_.people -ge 10 })
            if ($span.Count -lt 2) { continue }
            $first = $span[0]; $last = $span[-1]
            $n = [int]$last.year - [int]$first.year
            if ([int]$last.year -ne $year -or $n -lt 10) { continue }
            $rates += 100 * ([Math]::Pow([double]$last.people / [double]$first.people, 1.0 / $n) - 1)
        }

        $inTowns = 0.0; $urban = 0.0; $births = 0.0; $deaths = 0.0
        foreach ($t in $towns) {
            $y = [int]$t.year
            $isUrban = [int]$t.tier -ge 3
            if ($y -eq $year) {
                $inTowns += [int]$t.people
                if ($isUrban) { $urban += [int]$t.people }
            }
            if ($isUrban -and $y -gt $before -and $y -le $year) { $births += [int]$t.births; $deaths += [int]$t.deaths }
        }

        $results[$seed][$year] = @(
            $people, $settlements, $extinct, $famines, $hunger,
            $(if ($jobs) { 100 * $food / $jobs }),
            $(if ($alive) { $worked / $alive }),
            $standing,
            $(if ($alive) { $standing / $alive }),
            (Get-Median $rates),
            $(if ($inTowns) { 100 * $urban / $inTowns }),
            $(if ($deaths) { $births / $deaths })
        )
        $before = $year
    }
}

$md = New-Object System.Collections.Generic.List[string]
$md.Add("# Realism figures: $Label")
$md.Add('')
$md.Add("World $(Split-Path $World -Leaf), $Years years, seeds $($seedList -join ', '). Made by ``sim/reference/realism.ps1``; how each figure is worked out is in docs/DECISIONS.md 102-105.")
$md.Add('')
$md.Add('## Mean of the seeds')
$md.Add('')
$md.Add('| Figure | ' + (($checkpoints | ForEach-Object { "Year $_" }) -join ' | ') + ' | Target |')
$md.Add('|---|' + ('---|' * $checkpoints.Count) + '---|')
for ($i = 0; $i -lt $figures.Count; $i++) {
    $name, $decimals, $target = $figures[$i]
    $cells = foreach ($year in $checkpoints) {
        $values = @($seedList | ForEach-Object { $results[$_][$year][$i] } | Where-Object { $null -ne $_ })
        $mean = if ($values.Count) { ($values | Measure-Object -Average).Average }
        Format-Figure $mean $decimals
    }
    $md.Add("| $name | " + ($cells -join ' | ') + " | $target |")
}
foreach ($year in $checkpoints) {
    $md.Add('')
    $md.Add("## Year $year, each seed")
    $md.Add('')
    $md.Add('| Figure | ' + (($seedList | ForEach-Object { "Seed $_" }) -join ' | ') + ' |')
    $md.Add('|---|' + ('---|' * $seedList.Count))
    for ($i = 0; $i -lt $figures.Count; $i++) {
        $name, $decimals, $target = $figures[$i]
        $cells = foreach ($seed in $seedList) { Format-Figure $results[$seed][$year][$i] $decimals }
        $md.Add("| $name | " + ($cells -join ' | ') + ' |')
    }
}
$md.Add('')
$md.Add('## Not measured yet')
$md.Add('')
$md.Add('- **Fallow share of cropland:** nothing lies fallow in the sim (package L3).')
$md.Add('- **Herd growth:** herds are job slots, not animals (L4).')
$md.Add('- **Founding to first harvest, first-year yield:** there is no sowing or harvest; a slot yields from the day it is worked (L2).')
$md.Add('- **Abandonment to scrub and young forest:** no such states; an unused slot only falls to ruin (L5).')

$file = Join-Path $Out "realism-$Label.md"
[IO.File]::WriteAllText($file, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding($false)))
$md | ForEach-Object { Write-Host $_ }
Write-Host "Written to $file"
exit 0
