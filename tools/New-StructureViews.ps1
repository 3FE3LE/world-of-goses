<#
.SYNOPSIS
Writes the Pixelorama source of a structure: its four orthographic views,
proportioned by rule, ready to retouch.

.DESCRIPTION
GitHub #104. The macro draws a structure from four flat views (front, side,
top, back): the game slices them by depth and projects every slice like the
ground, so retouching these four images retouches every angle. This tool lays
down the first version of those images so nobody starts from a blank canvas
and so every structure starts from the same proportions.

Every measure starts from the door, which is sized so a citizen walks in:
the house is kept as low as that allows.

    door       24 x 48, centred on the facade
    storey     52 px (door plus a 4 px lintel), on a 4 px plinth
    window     16 tall, its head level with the door head; as wide as its
               wall segment allows with 4 px each side, between 10 and 18
    placement  one window centred in each wall segment beside the door,
               dropped when the segment cannot hold the narrowest one;
               upper storeys reuse the ground-floor columns and add one
               above the door
    outline    1 px on every view's silhouette and on the wall/roof seam

The roof is a gable whose ridge runs from the facade to the back, so the
gable faces the street. The palette is flat and provisional on purpose:
colour, shading and detail are the artist's, in the `retoque` layer or on
top of `generado`.

Output: art/source/buildings/<Subject>.pxo, one frame per view tagged
front / side / top / back, layers `generado` and `retoque` (empty). Export
with: pwsh ./tools/Export-Art.ps1 -Category buildings -Subject <Subject>

.EXAMPLE
pwsh ./tools/New-StructureViews.ps1 -Subject home

.EXAMPLE
pwsh ./tools/New-StructureViews.ps1 -Subject town_hall -Width 160 -Pitch 0.35
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$Subject,

    # Width of the solid part of the footprint, in pixels, not of the lot:
    # BuildingFootprintCatalog keeps side setbacks free (the standard profile
    # is 4 of 6 half-tiles, 64 px of a 96 px lot). Multiple of 16 (half-tile).
    [ValidateScript({ $_ % 16 -eq 0 })] [int]$Width = 64,

    # Depth of the solid part, in pixels. The facade stands behind the
    # footprint's front access strip, so solid depth plus that strip is at
    # most one street (96); the standard profile is 64 behind 32 of access.
    [ValidateRange(8, 96)] [int]$Depth = 64,

    [ValidateRange(1, 3)] [int]$Storeys = 1,

    # Gable rise per pixel of half-width. Lower it for wide frontages so the
    # gable does not tower over the street.
    [double]$Pitch = 0.45,

    # Overwrite an existing source. Without it the tool refuses: the source
    # may already hold an artist's retouch.
    [switch]$Force
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$target = Join-Path $repoRoot "art/source/buildings/$Subject.pxo"
$template = Join-Path $repoRoot "art/source/emblems/wog_emblem.pxo"
if ((Test-Path -LiteralPath $target) -and -not $Force) {
    throw "$target exists and may hold retouching. Pass -Force to overwrite it."
}

# ---------------------------------------------------------------- rules

$Plinth = 4
$DoorW = 24; $DoorH = 48
$StoreyPx = $DoorH + 4
$WinMinW = 10; $WinMaxW = 18; $WinH = 16; $Margin = 4
$WinSill = $DoorH - $WinH

$Wall = $Plinth + $Storeys * $StoreyPx
$Ridge = $Wall + [int][math]::Round($Width / 2 * $Pitch)
$Height = $Ridge + 1

$Palette = @{
    wall = 0xB09676; side = 0x8E765C; gable = 0xBEA684; roof = 0x964634; roofFar = 0x7A382C
    plinth = 0x767068; door = 0x462E22; window = 0xE2CC96; trim = 0x604634; beam = 0x6E543E
    line = 0x281C1A
}

function Get-Openings([int]$span, [int]$storey, [bool]$withDoor) {
    $out = @()
    $floor = $Plinth + $storey * $StoreyPx
    $centre = ($span - 1) / 2
    $segments = @(, @(0, ($span - 1)))
    if ($withDoor) {
        $d0 = [int][math]::Round($centre - $DoorW / 2)
        $d1 = $d0 + $DoorW - 1
        $segments = @(@(0, ($d0 - 1)), @(($d1 + 1), ($span - 1)))
        if ($storey -eq 0) {
            $out += , @($d0, $d1, $floor, ($floor + $DoorH - 1), "door")
        }
        else {
            $w = [math]::Min($WinMaxW, $DoorW)
            $u0 = [int][math]::Round($centre - $w / 2)
            $out += , @($u0, ($u0 + $w - 1), ($floor + $WinSill), ($floor + $WinSill + $WinH - 1), "window")
        }
    }
    foreach ($segment in $segments) {
        $a = $segment[0]; $b = $segment[1]
        $w = [math]::Min($WinMaxW, $b - $a + 1 - 2 * $Margin)
        if ($w -lt $WinMinW) { continue }
        $u0 = [int][math]::Round(($a + $b) / 2 - $w / 2)
        $out += , @($u0, ($u0 + $w - 1), ($floor + $WinSill), ($floor + $WinSill + $WinH - 1), "window")
    }
    return , $out
}

# Colour of a wall pixel at horizontal position u and height z.
function Get-WallColour([int]$u, [int]$z, [int]$span, [bool]$withDoor, [int]$base) {
    if ($z -lt $Plinth) { return $Palette.plinth }
    if ($Storeys -gt 1 -and $z -gt $Plinth + 1 -and (($z - $Plinth) % $StoreyPx) -in 0, 1) { return $Palette.beam }
    $storey = [math]::Min([math]::Floor(($z - $Plinth) / $StoreyPx), $Storeys - 1)
    foreach ($o in (Get-Openings $span $storey $withDoor)) {
        if ($u -lt $o[0] -or $u -gt $o[1] -or $z -lt $o[2] -or $z -gt $o[3]) { continue }
        $edge = ($u -eq $o[0] -or $u -eq $o[1] -or $z -eq $o[2] -or $z -eq $o[3])
        if ($o[4] -eq "door") { return $(if ($edge -and $z -ne $o[2]) { $Palette.trim } else { $Palette.door }) }
        return $(if ($edge) { $Palette.trim } else { $Palette.window })
    }
    return $base
}

function Get-GableTop([int]$x) {
    $half = ($Width - 1) / 2
    return $Wall + [int][math]::Round(($Ridge - $Wall) * (1 - [math]::Abs($x - $half) / $half))
}

# ---------------------------------------------------------------- views

# A view is a width x height RGBA buffer, row 0 at the top. Set takes z
# (height above ground) so the rules above read the same in every view.
function New-View([int]$w, [int]$h) { @{ Width = $w; Height = $h; Pixels = (New-Object byte[] ($w * $h * 4)) } }

function Set-Px($view, [int]$x, [int]$z, [int]$rgb) {
    $o = ((($view.Height - 1 - $z) * $view.Width) + $x) * 4
    $view.Pixels[$o] = ($rgb -shr 16) -band 0xFF
    $view.Pixels[$o + 1] = ($rgb -shr 8) -band 0xFF
    $view.Pixels[$o + 2] = $rgb -band 0xFF
    $view.Pixels[$o + 3] = 255
}

function Test-Px($view, [int]$x, [int]$z) {
    if ($x -lt 0 -or $z -lt 0 -or $x -ge $view.Width -or $z -ge $view.Height) { return $false }
    return $view.Pixels[((($view.Height - 1 - $z) * $view.Width) + $x) * 4 + 3] -ne 0
}

# Outline: every opaque pixel with an empty 4-neighbour becomes line colour.
function Add-Outline($view) {
    $marks = @()
    for ($z = 0; $z -lt $view.Height; $z++) {
        for ($x = 0; $x -lt $view.Width; $x++) {
            if (-not (Test-Px $view $x $z)) { continue }
            if (-not (Test-Px $view ($x - 1) $z) -or -not (Test-Px $view ($x + 1) $z) -or
                -not (Test-Px $view $x ($z - 1)) -or -not (Test-Px $view $x ($z + 1))) { $marks += , @($x, $z) }
        }
    }
    foreach ($m in $marks) { Set-Px $view $m[0] $m[1] $Palette.line }
}

function New-Facade([bool]$withDoor) {
    $view = New-View $Width $Height
    for ($x = 0; $x -lt $Width; $x++) {
        $top = Get-GableTop $x
        for ($z = 0; $z -le $top; $z++) {
            $colour = if ($z -le $Wall) { Get-WallColour $x $z $Width $withDoor $Palette.wall }
                      elseif ($top - $z -lt 2) { $Palette.roof }      # verge: the roof seen edge-on
                      else { $Palette.gable }
            Set-Px $view $x $z $colour
        }
        if ($top -gt $Wall) { Set-Px $view $x $Wall $Palette.line } # wall / gable seam
    }
    Add-Outline $view
    return $view
}

$front = New-Facade $true
$back = New-Facade $false

$side = New-View $Depth $Height
for ($y = 0; $y -lt $Depth; $y++) {
    for ($z = 0; $z -le $Ridge; $z++) {
        $colour = if ($z -lt $Wall) { Get-WallColour $y $z $Depth $false $Palette.side }
                  elseif ($z -eq $Wall) { $Palette.line }            # eave
                  else { $Palette.roofFar }
        Set-Px $side $y $z $colour
    }
}
Add-Outline $side

# Seen from above; z is the distance from the facade, so z = 0 is the
# bottom row, the edge that touches the facade.
$top = New-View $Width $Depth
$half = ($Width - 1) / 2
for ($x = 0; $x -lt $Width; $x++) {
    for ($y = 0; $y -lt $Depth; $y++) {
        $colour = if ([math]::Abs($x - $half) -lt 1) { $Palette.line }
                  elseif ($x -lt $half) { $Palette.roof } else { $Palette.roofFar }
        Set-Px $top $x $y $colour
    }
}
Add-Outline $top

# ---------------------------------------------------------------- .pxo

$canvasW = [int]([math]::Ceiling([math]::Max($Width, $Depth) / 32) * 32)
$canvasH = [int]([math]::Ceiling([math]::Max($Height, $Depth) / 32) * 32)

# Views sit bottom-left on the shared canvas; the exporter crops each to its
# opaque bounds, so the placement only has to be convenient to paint on.
function Get-CanvasBytes($view) {
    $bytes = New-Object byte[] ($canvasW * $canvasH * 4)
    $offsetY = $canvasH - $view.Height
    for ($row = 0; $row -lt $view.Height; $row++) {
        [Array]::Copy($view.Pixels, $row * $view.Width * 4, $bytes, (($offsetY + $row) * $canvasW) * 4, $view.Width * 4)
    }
    return , $bytes
}

$views = [ordered]@{ front = $front; side = $side; top = $top; back = $back }

$templateArchive = [System.IO.Compression.ZipFile]::OpenRead($template)
try {
    $reader = New-Object System.IO.StreamReader(($templateArchive.GetEntry("data.json")).Open())
    try { $data = $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Close() }
    # Pixelorama stores a cel's palette indices only in indexed colour mode;
    # in RGBA mode (color_mode 5) it writes a single zero byte whatever the
    # canvas size, as every source in art/source does.
    $indices = [byte[]]@(0)
}
finally { $templateArchive.Dispose() }

$layerTemplate = $data.layers[0]
$celTemplate = $data.frames[0].cels[0]
$layers = foreach ($name in "generado", "retoque") {
    $layer = $layerTemplate | ConvertTo-Json -Depth 10 | ConvertFrom-Json
    $layer.name = $name; $layer.locked = $false; $layer.visible = $true; $layer.parent = -1; $layer.type = 0
    $layer
}
$frames = @(); $tags = @(); $index = 1
foreach ($name in $views.Keys) {
    $frames += [pscustomobject]@{
        cels     = @(($celTemplate | ConvertTo-Json | ConvertFrom-Json), ($celTemplate | ConvertTo-Json | ConvertFrom-Json))
        duration = 1.0
        metadata = [pscustomobject]@{}
    }
    $tags += [pscustomobject]@{ name = $name; color = "(0.4, 0.6, 1.0, 1.0)"; from = $index; to = $index; user_data = "" }
    $index++
}
$data.size_x = $canvasW; $data.size_y = $canvasH
$data.frames = $frames; $data.layers = @($layers); $data.tags = $tags
$data.current_frame = 0; $data.current_layer = 0
$data.export_file_name = $Subject; $data.export_directory_path = ""
$data.tile_mode_x_basis_x = $canvasW; $data.tile_mode_y_basis_y = $canvasH
$symmetryX = [double]($canvasW - 1)
$symmetryY = [double]($canvasH - 1)
$data.symmetry_points = @($symmetryX, $symmetryY)
$data.guides = @(); $data.reference_images = @()

New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target }
$archive = [System.IO.Compression.ZipFile]::Open($target, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    function Add-Entry([string]$name, [byte[]]$bytes) {
        $stream = $archive.CreateEntry($name).Open()
        try { $stream.Write($bytes, 0, $bytes.Length) } finally { $stream.Dispose() }
    }
    Add-Entry "data.json" ([System.Text.Encoding]::UTF8.GetBytes(($data | ConvertTo-Json -Depth 20 -Compress)))
    Add-Entry "mimetype" ([System.Text.Encoding]::ASCII.GetBytes("application/x-pixelorama"))
    $empty = New-Object byte[] ($canvasW * $canvasH * 4)
    $frame = 1
    foreach ($name in $views.Keys) {
        Add-Entry "image_data/frames/$frame/layer_1" (Get-CanvasBytes $views[$name])
        Add-Entry "image_data/frames/$frame/indices_layer_1" $indices
        Add-Entry "image_data/frames/$frame/layer_2" $empty
        Add-Entry "image_data/frames/$frame/indices_layer_2" $indices
        $frame++
    }

    # Preview: the facade, as Pixelorama's file dialog shows it.
    $bitmap = New-Object System.Drawing.Bitmap($canvasW, $canvasH, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $p = Get-CanvasBytes $front
        for ($y = 0; $y -lt $canvasH; $y++) {
            for ($x = 0; $x -lt $canvasW; $x++) {
                $o = ($y * $canvasW + $x) * 4
                $bitmap.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($p[$o + 3], $p[$o], $p[$o + 1], $p[$o + 2]))
            }
        }
        $png = New-Object System.IO.MemoryStream
        $bitmap.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
        Add-Entry "preview.png" $png.ToArray()
    }
    finally { $bitmap.Dispose() }
}
finally { $archive.Dispose() }

Write-Output "Wrote $target"
Write-Output ("  canvas {0}x{1}; front {2}x{3}, side {4}x{3}, top {2}x{4}; storeys {5}, ridge {6} px" -f
    $canvasW, $canvasH, $Width, $Height, $Depth, $Storeys, $Ridge)
Write-Output "  next: pwsh ./tools/Export-Art.ps1 -Category buildings -Subject $Subject"
