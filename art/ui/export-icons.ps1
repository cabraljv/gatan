$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$sourceRoot = Join-Path $PSScriptRoot 'source'
$outputRoot = Join-Path $root 'Packages/com.camitan.content/Textures/UI'
New-Item -ItemType Directory -Force -Path $outputRoot | Out-Null

function Export-Sprite {
    param(
        [System.Drawing.Bitmap] $Bitmap,
        [int] $CellX,
        [int] $CellY,
        [int] $CellWidth,
        [int] $CellHeight,
        [string] $Name
    )

    $left = $Bitmap.Width
    $top = $Bitmap.Height
    $right = -1
    $bottom = -1
    for ($y = $CellY; $y -lt ($CellY + $CellHeight); $y++) {
        for ($x = $CellX; $x -lt ($CellX + $CellWidth); $x++) {
            if ($Bitmap.GetPixel($x, $y).A -gt 8) {
                if ($x -lt $left) { $left = $x }
                if ($x -gt $right) { $right = $x }
                if ($y -lt $top) { $top = $y }
                if ($y -gt $bottom) { $bottom = $y }
            }
        }
    }
    if ($right -lt $left -or $bottom -lt $top) { throw "No visible pixels in sprite cell for $Name." }

    $cropWidth = $right - $left + 1
    $cropHeight = $bottom - $top + 1
    $longest = [Math]::Max($cropWidth, $cropHeight)
    $targetSize = 512
    $drawSize = [Math]::Floor($targetSize * 0.84)
    $scale = [Math]::Min(1.0, $drawSize / $longest)
    $drawWidth = [Math]::Round($cropWidth * $scale)
    $drawHeight = [Math]::Round($cropHeight * $scale)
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

$logo = [System.Drawing.Bitmap]::FromFile((Join-Path $sourceRoot 'camitan-logo.png'))
try {
    $logoPath = Join-Path $outputRoot 'CamitanLogo.png'
    $logo.Save($logoPath, [System.Drawing.Imaging.ImageFormat]::Png)
    Write-Output "Exported $logoPath"
}
finally { $logo.Dispose() }
