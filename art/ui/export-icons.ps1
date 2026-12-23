$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$sourceRoot = Join-Path $PSScriptRoot 'source'
$outputRoot = Join-Path $root 'Packages/com.camitan.content/Textures/UI'
New-Item -ItemType Directory -Force -Path $outputRoot | Out-Null

function Get-LongestRun {
    param([bool[]] $Filled)
    $start = 0; $best = 0; $bestStart = 0
    for ($i = 0; $i -le $Filled.Length; $i++) {
        if ($i -lt $Filled.Length -and $Filled[$i]) { continue }
        if ($i - $start -gt $best) { $best = $i - $start; $bestStart = $start }
        $start = $i + 1
    }
    return @($bestStart, $best)
}

function Export-Sprite {
    param(
        [System.Drawing.Bitmap] $Bitmap,
        [int] $CellX,
        [int] $CellY,
        [int] $CellWidth,
        [int] $CellHeight,
        [string] $Name
    )

    $rows = [bool[]]::new($CellHeight)
    $columns = [bool[]]::new($CellWidth)
    for ($y = 0; $y -lt $CellHeight; $y++) {
        for ($x = 0; $x -lt $CellWidth; $x++) {
            if ($Bitmap.GetPixel($CellX + $x, $CellY + $y).A -gt 8) { $rows[$y] = $true; $columns[$x] = $true }
        }
    }
    # The longest filled run drops slivers of neighbouring icons that cross the cell border.
    $rowRun = Get-LongestRun $rows
    $columnRun = Get-LongestRun $columns
    if ($rowRun[1] -eq 0 -or $columnRun[1] -eq 0) { throw "No visible pixels in sprite cell for $Name." }
    $left = $CellX + $columnRun[0]
    $right = $left + $columnRun[1] - 1
    $top = $CellY + $rowRun[0]
    $bottom = $top + $rowRun[1] - 1

    $cropWidth = $right - $left + 1
    $cropHeight = $bottom - $top + 1
    # Tight square canvas: a 24 px icon in the UI shows 23 px of art, not a small picture inside a transparent margin.
    $targetSize = [int][Math]::Ceiling([Math]::Max($cropWidth, $cropHeight) / 0.96)
    $drawWidth = $cropWidth
    $drawHeight = $cropHeight
    $destinationX = [Math]::Floor(($targetSize - $drawWidth) / 2)
    $destinationY = [Math]::Floor(($targetSize - $drawHeight) / 2)

    $output = [System.Drawing.Bitmap]::new($targetSize, $targetSize, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($output)
    $graphics.Clear([System.Drawing.Color]::Transparent)
    $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceOver
    $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $sourceRectangle = [System.Drawing.Rectangle]::new($left, $top, $cropWidth, $cropHeight)
    $destinationRectangle = [System.Drawing.Rectangle]::new($destinationX, $destinationY, $drawWidth, $drawHeight)
    $graphics.DrawImage($Bitmap, $destinationRectangle, $sourceRectangle, [System.Drawing.GraphicsUnit]::Pixel)
    $graphics.Dispose()

    $path = Join-Path $outputRoot ($Name + '.png')
    $output.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $output.Dispose()
    Write-Output "Exported $path"
}

$resources = @('Wood', 'Brick', 'Wool', 'Grain', 'Ore')
$resourceAtlas = [System.Drawing.Bitmap]::FromFile((Join-Path $sourceRoot 'resource-icons-atlas.png'))
try {
    for ($i = 0; $i -lt $resources.Count; $i++) {
        $x0 = [Math]::Floor($i * $resourceAtlas.Width / $resources.Count)
        $x1 = [Math]::Floor(($i + 1) * $resourceAtlas.Width / $resources.Count)
        Export-Sprite $resourceAtlas $x0 0 ($x1 - $x0) $resourceAtlas.Height ("Resource_" + $resources[$i])
    }
}
finally { $resourceAtlas.Dispose() }

$actions = @(
    'RollDice', 'EndTurn', 'BuildRoad', 'BuildSettlement',
    'UpgradeCity', 'BuyDevelopmentCard', 'MaritimeTrade', 'DomesticTrade',
    'DiscardResources', 'MoveBandit', 'PlayGuard', 'PlayRoadCrew',
    'PlayBountifulYear', 'PlayMonopoly', 'AcceptTrade', 'RejectTrade'
)
$actionAtlas = [System.Drawing.Bitmap]::FromFile((Join-Path $sourceRoot 'action-icons-atlas.png'))
try {
    for ($i = 0; $i -lt $actions.Count; $i++) {
        $column = $i % 4
        $row = [Math]::Floor($i / 4)
        $x0 = [Math]::Floor($column * $actionAtlas.Width / 4)
        $x1 = [Math]::Floor(($column + 1) * $actionAtlas.Width / 4)
        $y0 = [Math]::Floor($row * $actionAtlas.Height / 4)
        $y1 = [Math]::Floor(($row + 1) * $actionAtlas.Height / 4)
        Export-Sprite $actionAtlas $x0 $y0 ($x1 - $x0) ($y1 - $y0) ("Action_" + $actions[$i])
    }
}
finally { $actionAtlas.Dispose() }

$controls = @('Pause', 'Resume', 'Save', 'SpeedOne', 'SpeedTwo', 'SkipAnimations')
$controlAtlas = [System.Drawing.Bitmap]::FromFile((Join-Path $sourceRoot 'control-icons-atlas.png'))
try {
    for ($i = 0; $i -lt $controls.Count; $i++) {
        $column = $i % 3
        $row = [Math]::Floor($i / 3)
        $x0 = [Math]::Floor($column * $controlAtlas.Width / 3)
        $x1 = [Math]::Floor(($column + 1) * $controlAtlas.Width / 3)
        $y0 = [Math]::Floor($row * $controlAtlas.Height / 2)
        $y1 = [Math]::Floor(($row + 1) * $controlAtlas.Height / 2)
        Export-Sprite $controlAtlas $x0 $y0 ($x1 - $x0) ($y1 - $y0) ("Action_" + $controls[$i])
    }
}
finally { $controlAtlas.Dispose() }

$steal = [System.Drawing.Bitmap]::FromFile((Join-Path $sourceRoot 'action-steal-resource.png'))
try { Export-Sprite $steal 0 0 $steal.Width $steal.Height 'Action_StealResource' }
finally { $steal.Dispose() }

# The logo, cat heads, paw, and glyphs come from art/ui/patada/build.py.
