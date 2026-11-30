<#
.SYNOPSIS
Exports Pixelorama sources into the sheets the game imports, by category.

.DESCRIPTION
One entry point for the art pipeline. Paths are derived from the convention in
`docs/presentation/art-pipeline.md` rather than passed in, so a subject cannot
be exported to the wrong place:

    art/source/<category>/<subject>.pxo
    art/exports/<category>/<subject>_sheet.png     + <subject>.tiles.json
    game/assets/<category>/<subject>_sheet.png

## Why there is a lockfile

Pixelorama tile indices are not stable. Its own manual says that in Auto mode
"tiles that are no longer used anywhere in the tilemap get erased from the
tileset" — so removing the last use of a tile from the canvas renumbers every
tile after it, with no deliberate act of deletion. A profile that names tiles by
id would silently start pointing at different art.

So this identifies a tile by the hash of its pixels, not by its position. The
lockfile records id to hash from the previous export; on the next one a tile
whose hash reappears under a different id is a **move**, and the biome profile's
role ids are rewritten to follow it. Renumbering stops being a hazard and
becomes an accounting entry.

## Extending to other categories

Only the reader varies. A tileset yields tiles of one size from
`tilesets/<index>/<id>`; a building will yield construction phases from
`image_data/frames/<n>/<layer>`; a character will yield animation frames the
same way. Everything downstream — grid composition, hashing, the lockfile diff,
promotion, the report — is shared and category-agnostic. Add a reader and a
post-export step in the two dispatch points marked CATEGORY DISPATCH, and the
rest applies unchanged. Unsupported categories fail by name rather than
pretending, because a silent wrong export is worse than a refusal.

.EXAMPLE
pwsh ./tools/Export-Art.ps1 -Category terrain -Subject eirune_ground

.EXAMPLE
pwsh ./tools/Export-Art.ps1 -All -Check
#>
[CmdletBinding()]
param(
    [string]$Category = "",

    [string]$Subject = "",

    [switch]$All,

    # Report what would change and write nothing. Suitable for CI.
    [switch]$Check,

    # Tiles per row in the composed sheet. The exporter owns the sheet geometry
    # and writes it into the profile, so this cannot drift out of sync with what
    # the game reads; the artist never edits TileSize, Separation or Columns.
    [int]$Columns = 10,

    [int]$TilesetIndex = 0
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression.FileSystem

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$SupportedCategories = @("terrain", "characters", "buildings")
$AllCategories = @(
    "characters", "buildings", "terrain", "environments", "creatures",
    "items", "emblems", "effects", "audio", "ui")

# ---------------------------------------------------------------- characters

# Per `art/world-of-goses-sprite-production-inventory.md` §14.2, a character .pxo
# holds four art layers (exported as PNGs) and one data layer (read, not
# exported). Order matches the on-disk z-stack: weapon_back sits below body,
# weapon_front sits above garment.
$ArtLayerNames = @("weapon_back", "body", "garment", "weapon_front")
$AllLayerNames = $ArtLayerNames + @("anchors")

# Per §14.4, the `anchors` layer encodes 7 named anchors as one coloured
# pixel each, drawn inside a 2x2 block whose other 3 cells are transparent.
# The cell that holds the colour is the orientation:
#   bottom-left  -> 0 (down)   bottom-right -> 1 (right)
#   top-left     -> 2 (up)     top-right    -> 3 (left)
# `feet` is the one anchor that does not carry orientation (§14.4).
# The seven RGBs are highly saturated and sit outside the 6-grayscale ramp
# of §6.2, so they cannot appear in body/garment by accident.
$AnchorRgb = @{
    head      = "FF00FF"
    hand_main = "00FFFF"
    hand_off  = "FFFF00"
    hip       = "00FF00"
    back      = "FF8000"
    feet      = "8000FF"
    fx_origin = "FF0080"
}
$AnchorNames = @("head", "hand_main", "hand_off", "hip", "back", "feet", "fx_origin")

# ---------------------------------------------------------------- buildings

# GitHub #104: a structure .pxo holds four orthographic views, one frame each,
# tagged by name. The game derives every angle from them (VolumeSlicer), so
# these four images are the whole of a structure's art. Order is the order the
# report prints them in.
$VolumeViews = @("front", "side", "top", "back")

# ---------------------------------------------------------------- helpers

# Hashes the canonical RGBA pixel buffer of a tile or frame. The lockfile
# relies on the assumption that Pixelorama stores .pxo tile/frame entries
# as raw 4-channel RGBA — if that ever changes (e.g. to PNG-in-zip or a
# different channel order), every entry flips to REPAINTED on the next
# export and the lockfile regenerates from scratch. That's a self-healing
# one-time cost; the name and this comment make the contract explicit so a
# future maintainer knows where the brittleness lives.
function Get-PixelHash([byte[]]$bytes) {
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { return [System.BitConverter]::ToString($sha.ComputeHash($bytes)).Replace("-", "").ToLowerInvariant() }
    finally { $sha.Dispose() }
}

function Read-PxoManifest($archive, [string]$source) {
    $entry = $archive.Entries | Where-Object { $_.FullName -eq "data.json" }
    if ($null -eq $entry) { throw "$source has no data.json; is it a Pixelorama file?" }
    $reader = New-Object System.IO.StreamReader($entry.Open())
    try { return $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Close() }
}

function Read-Entry($archive, [string]$name, [string]$source) {
    $entry = $archive.Entries | Where-Object { $_.FullName -eq $name }
    if ($null -eq $entry) { throw "$source is missing '$name'." }
    $buffer = New-Object System.IO.MemoryStream
    $entry.Open().CopyTo($buffer)
    return $buffer.ToArray()
}

<#
CATEGORY DISPATCH (1 of 2) — reading a source.

Returns @{ Width; Height; Cells = @(byte[] ...) }, one raw RGBA cell per output
grid position, in the order they should be laid out. A tileset reader yields
tiles; a frame reader would yield frames. Nothing downstream cares which.
#>
function Read-TilesetCells($archive, $manifest, [string]$source, [int]$index) {
    $tilesets = @($manifest.tilesets)
    if ($tilesets.Count -le $index) {
        throw "$source holds $($tilesets.Count) tileset(s); index $index does not exist."
    }
    $tileset = $tilesets[$index]

    # Pixelorama serialises the size as the string "(32, 32)".
    if ($tileset.tile_size -notmatch '\(\s*(\d+)\s*,\s*(\d+)\s*\)') {
        throw "Unreadable tile_size '$($tileset.tile_size)' in $source."
    }
    $width = [int]$Matches[1]
    $height = [int]$Matches[2]
    $count = [int]$tileset.tile_amount
    $expected = $width * $height * 4

    $cells = @()
    for ($id = 0; $id -lt $count; $id++) {
        $bytes = Read-Entry $archive "tilesets/$index/$id" $source
        if ($bytes.Length -ne $expected) {
            throw "Tile $id in $source is $($bytes.Length) bytes; expected $expected (raw RGBA)."
        }
        $cells += , $bytes
    }
    return @{ Width = $width; Height = $height; Cells = $cells }
}

<#
CATEGORY DISPATCH (1 of 2, characters) — frame reader for weapon .pxo files.

A character .pxo stores its canvas as a stack of named layers, one entry per
frame at `image_data/frames/<n>/layer_<m>` (verified against
`art/source/terrain/eirune_ground.pxo`). The disk is 1-indexed in both
directions: the first frame is `frames/1/`, the first layer is `layer_1`.
The data.json `layers` array uses a 0-based editor index, so disk index is
editor index + 1.

Returns the per-layer buffers, sized against the canvas, plus the manifest's
fps for the .frames.json output. A layer that is absent from the .pxo is
reported as an empty array; the caller is expected to handle that gracefully.
#>
function Read-FrameCells($archive, $manifest, [string]$source) {
    $width = [int]$manifest.size_x
    $height = [int]$manifest.size_y
    $frameCount = [int]$manifest.frames_count
    $fps = [double]$manifest.fps
    $expected = $width * $height * 4

    # Map each named layer to its 1-based disk index by reading the editor
    # layer list in order. The names are exact — §14.2 says the exporter
    # looks them up by name.
    $diskIndex = @{}
    $i = 0
    foreach ($layer in @($manifest.layers)) {
        $name = "$($layer.name)".Trim()
        $diskIndex[$name] = $i + 1
        $i++
    }

    $layers = @{}
    foreach ($name in $AllLayerNames) {
        $idx = $diskIndex[$name]
        if (-not $idx) {
            Write-Warning "$source has no layer named '$name'; that layer will be empty in the export."
            $layers[$name] = @()
            continue
        }
        $cells = @()
        for ($f = 0; $f -lt $frameCount; $f++) {
            $entry = "image_data/frames/$($f + 1)/layer_$idx"
            $bytes = Read-Entry $archive $entry $source
            if ($bytes.Length -ne $expected) {
                throw "Frame $($f + 1) layer '$name' in $source is $($bytes.Length) bytes; expected $expected (raw RGBA)."
            }
            $cells += , $bytes
        }
        $layers[$name] = $cells
    }

    return @{
        Width      = $width
        Height     = $height
        FrameCount = $frameCount
        Fps        = $fps
        Layers     = $layers
    }
}

<#
CATEGORY DISPATCH (1 of 2, buildings) — view reader for structure .pxo files.

Each of the four views is the frame its tag starts on. Every visible pixel
layer is composited bottom to top, so the generated base and the artist's
`retoque` layer export as one image; an opaque pixel above replaces the one
below. Partial alpha is refused: the pipeline has none, and a half-transparent
pixel would decide solidity by accident.

Each view is then cropped to its opaque bounding box. That is exact for a
solid: the facade spans the full width and height, the side the full depth
and height, the roof the full width and depth. The crop makes the views
independent of where on the canvas the artist drew them, and the size check
afterwards catches a view that does not agree with the other three.
#>
function Read-VolumeViews($archive, $manifest, [string]$source) {
    $width = [int]$manifest.size_x
    $height = [int]$manifest.size_y
    $expected = $width * $height * 4

    $frameOf = @{}
    foreach ($tag in @($manifest.tags)) { $frameOf["$($tag.name)".Trim()] = [int]$tag.from }

    $views = [ordered]@{}
    foreach ($view in $VolumeViews) {
        if (-not $frameOf.ContainsKey($view)) {
            throw "$source has no frame tagged '$view'; a structure needs frames tagged $($VolumeViews -join ', ')."
        }
        $frame = $frameOf[$view]
        $composite = New-Object byte[] $expected
        $disk = 0
        foreach ($layer in @($manifest.layers)) {
            $disk++
            if ([int]$layer.type -ne 0 -or -not $layer.visible) { continue }
            if ([double]$layer.opacity -ne 1.0 -or [int]$layer.blend_mode -ne 0) {
                throw ("Layer '$($layer.name)' in $source uses opacity $($layer.opacity) or blend mode " +
                    "$($layer.blend_mode). Structure views composite opaque layers in normal mode only.")
            }
            $bytes = Read-Entry $archive "image_data/frames/$frame/layer_$disk" $source
            if ($bytes.Length -ne $expected) {
                throw "View '$view' layer '$($layer.name)' in $source is $($bytes.Length) bytes; expected $expected (raw RGBA)."
            }
            for ($i = 0; $i -lt $expected; $i += 4) {
                $alpha = $bytes[$i + 3]
                if ($alpha -eq 0) { continue }
                if ($alpha -ne 255) {
                    $pixel = $i / 4
                    throw ("View '$view' layer '$($layer.name)' in $source has partial alpha ($alpha) at " +
                        "($($pixel % $width), $([math]::Floor($pixel / $width))). Structures use opaque or empty pixels only.")
                }
                [Array]::Copy($bytes, $i, $composite, $i, 4)
            }
        }
        $views[$view] = Get-OpaqueCrop $composite $width $height "$source view '$view'"
    }

    $front = $views["front"]; $side = $views["side"]; $top = $views["top"]; $back = $views["back"]
    $problems = @()
    if ($top.Width -ne $front.Width) { $problems += "top is $($top.Width) wide, front is $($front.Width)" }
    if ($back.Width -ne $front.Width) { $problems += "back is $($back.Width) wide, front is $($front.Width)" }
    if ($top.Height -ne $side.Width) { $problems += "top is $($top.Height) deep, side is $($side.Width)" }
    if ($side.Height -ne $front.Height) { $problems += "side is $($side.Height) tall, front is $($front.Height)" }
    if ($back.Height -ne $front.Height) { $problems += "back is $($back.Height) tall, front is $($front.Height)" }
    if ($problems.Count -gt 0) {
        throw "The four views of $source do not describe one solid: $($problems -join '; ')."
    }
    return $views
}

function Get-OpaqueCrop([byte[]]$pixels, [int]$width, [int]$height, [string]$label) {
    $minX = $width; $minY = $height; $maxX = -1; $maxY = -1
    for ($y = 0; $y -lt $height; $y++) {
        for ($x = 0; $x -lt $width; $x++) {
            if ($pixels[(($y * $width) + $x) * 4 + 3] -eq 0) { continue }
            if ($x -lt $minX) { $minX = $x }; if ($x -gt $maxX) { $maxX = $x }
            if ($y -lt $minY) { $minY = $y }; if ($y -gt $maxY) { $maxY = $y }
        }
    }
    if ($maxX -lt 0) { throw "$label is empty." }
    $cropWidth = $maxX - $minX + 1
    $cropHeight = $maxY - $minY + 1
    $crop = New-Object byte[] ($cropWidth * $cropHeight * 4)
    for ($y = 0; $y -lt $cropHeight; $y++) {
        [Array]::Copy($pixels, ((($minY + $y) * $width) + $minX) * 4, $crop, $y * $cropWidth * 4, $cropWidth * 4)
    }
    return @{ Width = $cropWidth; Height = $cropHeight; Pixels = $crop }
}

<#
CATEGORY DISPATCH (2 of 2, buildings) — one PNG per view, promoted under the
name BuildingArt.GetVolumeViewPath reads: <subject>_<view>.png. A small lock
records each view's size and hash so the report can say which view changed.
#>
function Export-VolumeViews([string]$subject, $views, [bool]$dryRun) {
    $exportDir = Join-Path $repoRoot "art/exports/buildings"
    $promoteDir = Join-Path $repoRoot "game/assets/buildings"
    $lockPath = Join-Path $exportDir "$subject.views.json"
    $previous = $null
    if (Test-Path -LiteralPath $lockPath) { $previous = Get-Content -Raw -LiteralPath $lockPath | ConvertFrom-Json }

    $record = [ordered]@{}
    foreach ($view in $VolumeViews) {
        $image = $views[$view]
        $hash = Get-PixelHash $image.Pixels
        $record[$view] = [ordered]@{ size = @($image.Width, $image.Height); hash = $hash }
        $was = if ($null -ne $previous) { $previous.views.$view } else { $null }
        $state = if ($null -eq $was) { "new" } elseif ($was.hash -eq $hash) { "unchanged" } else { "CHANGED" }
        Write-Output ("  {0,-6} {1,4}x{2,-4} {3}" -f $view, $image.Width, $image.Height, $state)
        if ($dryRun) { continue }
        $exportPath = Join-Path $exportDir "${subject}_$view.png"
        Write-Sheet @(, $image.Pixels) $image.Width $image.Height 1 $exportPath | Out-Null
        New-Item -ItemType Directory -Force -Path $promoteDir | Out-Null
        Copy-Item -LiteralPath $exportPath -Destination (Join-Path $promoteDir "${subject}_$view.png") -Force
    }
    if ($dryRun) { Write-Output "  (check only - nothing written)"; return }
    [ordered]@{ subject = $subject; category = "buildings"; views = $record } |
        ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $lockPath -Encoding utf8
    Write-Output "  promoted to game/assets/buildings/${subject}_<view>.png"
}

function Measure-Cell([byte[]]$pixels, [int]$width, [int]$height) {
    $opaque = 0
    for ($i = 3; $i -lt $pixels.Length; $i += 4) { if ($pixels[$i] -gt 0) { $opaque++ } }

    # Same metric as GroundAtlasTests.EveryFillTile_TilesWithItself: mean
    # per-channel disagreement between opposite edges. A fill repeats across a
    # whole floor, so its edges have to meet.
    $seam = 0.0
    for ($i = 0; $i -lt $width; $i++) {
        $left = (($i * $width) + 0) * 4
        $right = (($i * $width) + ($width - 1)) * 4
        $top = $i * 4
        $bottom = ((($height - 1) * $width) + $i) * 4
        for ($channel = 0; $channel -lt 3; $channel++) {
            $seam += [math]::Abs($pixels[$left + $channel] - $pixels[$right + $channel])
            $seam += [math]::Abs($pixels[$top + $channel] - $pixels[$bottom + $channel])
        }
    }
    $total = $width * $height
    return @{
        Opaque = $opaque
        Total  = $total
        Seam   = [math]::Round($seam / ($width * 2 * 3), 2)
    }
}

function Write-Sheet($cells, [int]$cellWidth, [int]$cellHeight, [int]$columns, [string]$path) {
    $rows = [math]::Ceiling($cells.Count / $columns)
    $sheet = New-Object System.Drawing.Bitmap(
        ($columns * $cellWidth), ($rows * $cellHeight),
        [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        for ($index = 0; $index -lt $cells.Count; $index++) {
            $pixels = $cells[$index]
            $originX = ($index % $columns) * $cellWidth
            $originY = [math]::Floor($index / $columns) * $cellHeight
            for ($y = 0; $y -lt $cellHeight; $y++) {
                for ($x = 0; $x -lt $cellWidth; $x++) {
                    $offset = (($y * $cellWidth) + $x) * 4
                    $sheet.SetPixel($originX + $x, $originY + $y,
                        [System.Drawing.Color]::FromArgb(
                            $pixels[$offset + 3], $pixels[$offset],
                            $pixels[$offset + 1], $pixels[$offset + 2]))
                }
            }
        }
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path) | Out-Null
        $sheet.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
        return @{ Width = $sheet.Width; Height = $sheet.Height; Rows = $rows }
    }
    finally { $sheet.Dispose() }
}

<#
Classifies every cell against the previous export. "Moved" is the one that
matters: same pixels, different id, which is Pixelorama having renumbered.
#>
function Compare-Lock($previous, [string[]]$hashes) {
    $moves = @{}
    $lines = @()
    $previousById = @{}
    $previousByHash = @{}
    if ($null -ne $previous) {
        foreach ($property in $previous.tiles.PSObject.Properties) {
            $previousById[[int]$property.Name] = $property.Value
            if (-not $previousByHash.ContainsKey($property.Value)) {
                $previousByHash[$property.Value] = [int]$property.Name
            }
        }
    }

    for ($id = 0; $id -lt $hashes.Count; $id++) {
        $hash = $hashes[$id]
        if ($previousById.ContainsKey($id) -and $previousById[$id] -eq $hash) { continue }

        if ($previousByHash.ContainsKey($hash)) {
            $from = $previousByHash[$hash]
            if ($from -ne $id) {
                $moves[$from] = $id
                $lines += "  tile $from -> MOVED to id $id"
            }
        }
        elseif ($previousById.ContainsKey($id)) { $lines += "  tile $id -> REPAINTED" }
        elseif ($null -ne $previous) { $lines += "  tile $id -> NEW" }
    }

    # A previous tile is GONE when its id is no longer in the new range and
    # its content was not claimed by a move. The check is `ContainsKey` (the
    # source of a move), not `ContainsValue` (the destination) — a moved
    # tile must not be reported as gone. Tiles that disappear mid-array
    # while the total count stays the same show up as REPAINTED (Pixelorama
    # replaced the slot with an empty tile); that is accurate, just not
    # labelled the way one might first expect.
    foreach ($id in ($previousById.Keys | Sort-Object)) {
        if ($id -lt $hashes.Count) { continue }
        if ($moves.ContainsKey($id)) { continue }
        $lines += "  tile $id -> GONE"
    }
    return @{ Moves = $moves; Lines = $lines }
}

<#
CATEGORY DISPATCH (2 of 2) — what to do with a profile after exporting.

terrain owns a GroundAtlasProfile per subject: the exporter writes the geometry
it just produced, and remaps role ids through any moves. Roles themselves stay
the artist's call — the measurement says which tiles *can* be a fill, not which
one *is* the material.
#>
function Update-GroundProfile([string]$path, $geometry, $moves, [bool]$dryRun) {
    if (-not (Test-Path -LiteralPath $path)) {
        Write-Warning "No profile at $path; sheet exported but nothing declares its roles yet."
        return @()
    }

    $text = Get-Content -Raw -LiteralPath $path
    $changes = @()

    foreach ($pair in @(
            @{ Key = "TileSize"; Value = $geometry.CellWidth },
            @{ Key = "Separation"; Value = 0 },
            @{ Key = "Columns"; Value = $geometry.Columns })) {
        $pattern = "(?m)^$($pair.Key)\s*=\s*(-?\d+)\s*$"
        $match = [regex]::Match($text, $pattern)
        if ($match.Success -and $match.Groups[1].Value -ne "$($pair.Value)") {
            $changes += "  $($pair.Key): $($match.Groups[1].Value) -> $($pair.Value)"
            $text = [regex]::Replace($text, $pattern, "$($pair.Key) = $($pair.Value)")
        }
    }

    if ($moves.Count -gt 0) {
        $fillMatch = [regex]::Match($text, '(?m)^Fill\s*=\s*PackedInt32Array\(([^)]*)\)\s*$')
        if ($fillMatch.Success) {
            $ids = @($fillMatch.Groups[1].Value.Split(',') | ForEach-Object { [int]$_.Trim() })
            $remapped = @($ids | ForEach-Object { if ($moves.ContainsKey($_)) { $moves[$_] } else { $_ } })
            if (($ids -join ',') -ne ($remapped -join ',')) {
                $changes += "  Fill: ($($ids -join ', ')) -> ($($remapped -join ', '))"
                $text = [regex]::Replace($text, '(?m)^Fill\s*=\s*PackedInt32Array\([^)]*\)\s*$',
                    "Fill = PackedInt32Array($($remapped -join ', '))")
            }
        }
        $pathMatch = [regex]::Match($text, '(?m)^Path\s*=\s*(-?\d+)\s*$')
        if ($pathMatch.Success) {
            $id = [int]$pathMatch.Groups[1].Value
            if ($moves.ContainsKey($id)) {
                $changes += "  Path: $id -> $($moves[$id])"
                $text = [regex]::Replace($text, '(?m)^Path\s*=\s*-?\d+\s*$', "Path = $($moves[$id])")
            }
        }
    }

    if ($changes.Count -gt 0 -and -not $dryRun) {
        Set-Content -LiteralPath $path -Value $text -NoNewline -Encoding utf8
    }
    return $changes
}

<#
CATEGORY DISPATCH (2 of 2, characters) — frame export for weapon .pxo files.

For one state .pxo, writes:
  - 4 per-layer PNGs at art/exports/characters/<basename>_<layer>_sheet.png
  - 1 metadata JSON at art/exports/characters/<basename>.frames.json
  - promotes both into game/assets/characters/<family>/<state>_<...>

The metadata carries fps (from the .pxo manifest), loop=true (combat clips
return to guard by design), per-frame anchor positions, and per-layer
per-frame hashes. The lockfile diff below surfaces "body changed, garment
didn't" — the question the `permute/don't permute` architecture
(§5.1, §14.2) exists to make answerable.
#>

# Decodes one frame of the `anchors` layer into a hashtable of
# @{ name = @{ x; y; orient } | $null } entries. The 2x2 indicator is
# recovered by trying all 4 anchor positions for the bounding box and
# accepting the one whose other 3 cells are transparent.
function Decode-AnchorFrame([byte[]]$pixels, [int]$width, [int]$height) {
    $result = @{}
    foreach ($name in $AnchorNames) { $result[$name] = $null }

    for ($y = 0; $y -lt $height; $y++) {
        for ($x = 0; $x -lt $width; $x++) {
            $offset = (($y * $width) + $x) * 4
            if ($offset + 3 -ge $pixels.Length) { continue }
            $a = $pixels[$offset + 3]
            if ($a -eq 0) { continue }
            $color = ("{0:X2}{1:X2}{2:X2}" -f $pixels[$offset], $pixels[$offset + 1], $pixels[$offset + 2])
            $name = $null
            foreach ($candidate in $AnchorNames) {
                if ($AnchorRgb[$candidate] -eq $color) { $name = $candidate; break }
            }
            if (-not $name) { continue }

            # Try each of 4 possible 2x2 placements around (x, y). The cells
            # in each tuple are the 2x2's 4 corners; the first one is the
            # coloured anchor, the rest should be transparent.
            $orient = $null
            foreach ($cand in 0..3) {
                switch ($cand) {
                    0 { $cells = @( @(0, 0), @(1, 0), @(0, 1), @(1, 1) ) }    # BL = down
                    1 { $cells = @( @(-1, 0), @(0, 0), @(-1, 1), @(0, 1) ) } # BR = right
                    2 { $cells = @( @(0, -1), @(1, -1), @(0, 0), @(1, 0) ) }   # TL = up
                    3 { $cells = @( @(-1, -1), @(0, -1), @(-1, 0), @(0, 0) ) }# TR = left
                }
                $allTransparent = $true
                for ($k = 1; $k -lt 4; $k++) {
                    $cx = $x + $cells[$k][0]
                    $cy = $y + $cells[$k][1]
                    if ($cx -lt 0 -or $cx -ge $width) { $allTransparent = $false; break }
                    if ($cy -lt 0 -or $cy -ge $height) { $allTransparent = $false; break }
                    $coffset = (($cy * $width) + $cx) * 4
                    if ($coffset + 3 -ge $pixels.Length) { $allTransparent = $false; break }
                    if ($pixels[$coffset + 3] -ne 0) { $allTransparent = $false; break }
                }
                if ($allTransparent) { $orient = $cand; break }
            }
            if ($null -eq $orient) {
                Write-Warning "Anchor '$name' at ($x, $y) in frame has no 2x2 indicator; defaulting to orientation 0 (down)."
                $orient = 0
            }

            $result[$name] = if ($name -eq "feet") {
                @{ x = $x; y = $y; orient = $null }
            } else {
                @{ x = $x; y = $y; orient = $orient }
            }
        }
    }
    return $result
}

# Per-layer per-frame diff. Returns @{ Lines = @() } with one line per change.
# The report keeps the "did body change while garment stayed?" question
# answerable, which is the value the lockfile buys over a composite hash.
function Compare-FrameLock($previous, [hashtable]$layerHashes) {
    $lines = @()
    foreach ($layer in $ArtLayerNames) {
        $current = $layerHashes[$layer]
        $prevByFrame = $null
        if ($null -ne $previous -and $previous.layerHashes.$layer) {
            $prevByFrame = @{}
            foreach ($entry in @($previous.layerHashes.$layer)) {
                $prevByFrame[[int]$entry.frame] = $entry.hash
            }
        }
        for ($i = 0; $i -lt $current.Count; $i++) {
            $hash = $current[$i]
            $prevHash = if ($prevByFrame) { $prevByFrame[$i] } else { $null }
            if ($null -ne $prevHash) {
                if ($prevHash -ne $hash) { $lines += "  $layer frame $i -> REPAINTED" }
            }
            elseif ($null -ne $previous) { $lines += "  $layer frame $i -> NEW" }
        }
        foreach ($i in ($prevByFrame.Keys | Sort-Object)) {
            if ($i -ge $current.Count) { $lines += "  $layer frame $i -> GONE" }
        }
    }
    return @{ Lines = $lines }
}

function Export-FrameSheets(
    [string]$category, [string]$basename, [string]$family, [string]$state,
    [hashtable]$read, [bool]$dryRun) {

    $exportsDir = Join-Path $repoRoot "art/exports/$category"
    $promoteDir = Join-Path $repoRoot "game/assets/$category/$family"
    $framesPath = Join-Path $exportsDir "$basename.frames.json"
    $promoteFramesPath = Join-Path $promoteDir "$state.frames.json"

    # Per-layer per-frame hashes (skip the data layer — its bytes are
    # consumed by the anchor decoder, not promoted as art).
    $layerHashes = @{}
    foreach ($layer in $ArtLayerNames) {
        $layerHashes[$layer] = @($read.Layers[$layer] | ForEach-Object { Get-PixelHash $_ })
    }

    # Decode anchors for every frame.
    $anchors = @{}
    foreach ($name in $AnchorNames) { $anchors[$name] = @() }
    for ($i = 0; $i -lt $read.FrameCount; $i++) {
        $frame = Decode-AnchorFrame $read.Layers.anchors[$i] $read.Width $read.Height
        foreach ($name in $AnchorNames) { $anchors[$name] += , $frame[$name] }
    }

    $previous = $null
    if (Test-Path -LiteralPath $framesPath) {
        $previous = Get-Content -Raw -LiteralPath $framesPath | ConvertFrom-Json
    }
    $diff = Compare-FrameLock $previous $layerHashes

    if ($null -eq $previous) { Write-Output "  first export - no lockfile to compare against" }
    elseif ($diff.Lines.Count -eq 0) { Write-Output "  no frame changed" }
    else { $diff.Lines | ForEach-Object { Write-Output $_ } }

    if ($dryRun) {
        Write-Output "  (check only - nothing written)"
        return @()
    }

    New-Item -ItemType Directory -Force -Path $exportsDir | Out-Null
    foreach ($layer in $ArtLayerNames) {
        $cells = $read.Layers[$layer]
        $sheetPath = Join-Path $exportsDir "$basename`_$layer`_sheet.png"
        if ($cells.Count -eq 0) {
            # Layer absent from the .pxo — write a 1x1 transparent PNG so the
            # downstream importer doesn't choke, and the JSON records the
            # absence as zero frames.
            $stub = New-Object System.Drawing.Bitmap(1, 1, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
            try { $stub.Save($sheetPath, [System.Drawing.Imaging.ImageFormat]::Png) }
            finally { $stub.Dispose() }
        }
        else {
            Write-Sheet $cells $read.Width $read.Height $Columns $sheetPath | Out-Null
        }
    }

    $hashesExport = [ordered]@{}
    foreach ($layer in $ArtLayerNames) {
        $hashesExport[$layer] = @(
            for ($i = 0; $i -lt $layerHashes[$layer].Count; $i++) {
                [ordered]@{ frame = $i; hash = $layerHashes[$layer][$i] }
            }
        )
    }
    $anchorsExport = [ordered]@{}
    foreach ($name in $AnchorNames) {
        $anchorsExport[$name] = $anchors[$name]
    }
    $metadata = [ordered]@{
        subject     = $family
        state       = $state
        width       = $read.Width
        height      = $read.Height
        framesCount = $read.FrameCount
        fps         = $read.Fps
        loop        = $true
        anchors     = $anchorsExport
        layerHashes = $hashesExport
    }
    $metadata | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $framesPath -Encoding utf8

    New-Item -ItemType Directory -Force -Path $promoteDir | Out-Null
    foreach ($layer in $ArtLayerNames) {
        $src = Join-Path $exportsDir "$basename`_$layer`_sheet.png"
        $dst = Join-Path $promoteDir "$state`_$layer`_sheet.png"
        Copy-Item -LiteralPath $src -Destination $dst -Force
    }
    Copy-Item -LiteralPath $framesPath -Destination $promoteFramesPath -Force

    Write-Output ("  sheets: {0} frames of {1}x{2}, {3} layers, {4} columns" -f `
        $read.FrameCount, $read.Width, $read.Height, $ArtLayerNames.Count, $Columns)
    Write-Output "  promoted to game/assets/$category/$family/"
    return @()
}

# ---------------------------------------------------------------- one subject

function Export-Subject([string]$category, [string]$subject) {
    if ($category -eq "characters") {
        # Per §14.3 the basename is either `<family>_<state>` (a weapon) or
        # `citizen_<state>` (the shared multi-direction subject). The
        # `citizen` prefix is a single keyword, not a family.
        $split = if ($subject.StartsWith("citizen_")) {
            @{ Family = "citizen"; State = $subject.Substring("citizen_".Length) }
        } else {
            $parts = $subject.Split("_", 2)
            if ($parts.Count -lt 2) {
                throw "Character subject '$subject' must be <family>_<state> or citizen_<state>."
            }
            @{ Family = $parts[0]; State = $parts[1] }
        }
        $family = $split.Family
        $state = $split.State

        $source = Join-Path $repoRoot "art/source/$category/$subject.pxo"
        if (-not (Test-Path -LiteralPath $source)) {
            Write-Warning "No source at $source."
            return @()
        }
        Write-Output ""
        Write-Output "=== $category/$subject ==="

        $archive = [System.IO.Compression.ZipFile]::OpenRead($source)
        try {
            $manifest = Read-PxoManifest $archive $source
            $read = Read-FrameCells $archive $manifest $source
        }
        finally { $archive.Dispose() }

        Export-FrameSheets $category $subject $family $state $read $Check.IsPresent
        return @()
    }

    if ($category -eq "buildings") {
        $source = @("pxo", "pxm") | ForEach-Object { Join-Path $repoRoot "art/source/$category/$subject.$_" } |
            Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        if ($null -eq $source) {
            Write-Warning "No source at art/source/$category/$subject.pxo (or .pxm)."
            return @()
        }
        Write-Output ""
        Write-Output "=== $category/$subject ==="
        $archive = [System.IO.Compression.ZipFile]::OpenRead($source)
        try {
            $manifest = Read-PxoManifest $archive $source
            $views = Read-VolumeViews $archive $manifest $source
        }
        finally { $archive.Dispose() }
        Export-VolumeViews $subject $views $Check.IsPresent
        return @()
    }

    $source = Join-Path $repoRoot "art/source/$category/$subject.pxo"
    $sheetPath = Join-Path $repoRoot "art/exports/$category/${subject}_sheet.png"
    $lockPath = Join-Path $repoRoot "art/exports/$category/$subject.tiles.json"
    $promotePath = Join-Path $repoRoot "game/assets/$category/${subject}_sheet.png"
    $profilePath = Join-Path $repoRoot "game/assets/terrain/biomes/$subject.tres"

    Write-Output ""
    Write-Output "=== $category/$subject ==="

    $archive = [System.IO.Compression.ZipFile]::OpenRead($source)
    try {
        $manifest = Read-PxoManifest $archive $source
        $read = Read-TilesetCells $archive $manifest $source $TilesetIndex
    }
    finally { $archive.Dispose() }

    $hashes = @($read.Cells | ForEach-Object { Get-PixelHash $_ })

    $previous = $null
    if (Test-Path -LiteralPath $lockPath) {
        $previous = Get-Content -Raw -LiteralPath $lockPath | ConvertFrom-Json
    }
    $diff = Compare-Lock $previous $hashes

    if ($null -eq $previous) { Write-Output "  first export - no lockfile to compare against" }
    elseif ($diff.Lines.Count -eq 0) { Write-Output "  no tile changed" }
    else { $diff.Lines | ForEach-Object { Write-Output $_ } }

    if ($Check) {
        Write-Output "  (check only - nothing written)"
    }
    else {
        $sheet = Write-Sheet $read.Cells $read.Width $read.Height $Columns $sheetPath
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $promotePath) | Out-Null
        Copy-Item -LiteralPath $sheetPath -Destination $promotePath -Force

        $tiles = [ordered]@{}
        for ($id = 0; $id -lt $hashes.Count; $id++) { $tiles["$id"] = $hashes[$id] }
        @{
            subject  = $subject
            category = $category
            tileSize = @($read.Width, $read.Height)
            columns  = $Columns
            tiles    = $tiles
        } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $lockPath -Encoding utf8

        Write-Output "  sheet: $($sheet.Width)x$($sheet.Height) - $($read.Cells.Count) cells of $($read.Width)x$($read.Height), $Columns columns, no gutter"
        Write-Output "  promoted to game/assets/$category/${subject}_sheet.png"
    }

    if ($category -eq "terrain") {
        $geometry = @{ CellWidth = $read.Width; Columns = $Columns }
        $profileChanges = Update-GroundProfile $profilePath $geometry $diff.Moves $Check.IsPresent
        if ($profileChanges.Count -gt 0) {
            Write-Output "  profile $subject.tres:"
            $profileChanges | ForEach-Object { Write-Output $_ }
        }
    }

    # Formatted here rather than emitted as objects: Format-Table breaks when a
    # caller pipes the stream through Select-Object, and this report exists to
    # be read in a terminal.
    $lines = @("", "  {0,4}  {1,11}  {2,7}  {3}" -f "id", "opaque", "seam", "usable as")
    for ($id = 0; $id -lt $read.Cells.Count; $id++) {
        $stats = Measure-Cell $read.Cells[$id] $read.Width $read.Height
        # Same 8.0 threshold as GroundAtlasTests.SeamTolerance.
        $usable = if ($stats.Opaque -eq 0) { "empty" }
                  elseif ($stats.Opaque -lt $stats.Total) { "prop (has transparency)" }
                  elseif ($stats.Seam -le 8.0) { "FILL or path" }
                  else { "edge/corner - not a fill" }
        $lines += "  {0,4}  {1,11}  {2,7}  {3}" -f
            $id, "$($stats.Opaque)/$($stats.Total)", $stats.Seam, $usable
    }
    return $lines
}

# ---------------------------------------------------------------- entry

if (-not $All -and [string]::IsNullOrWhiteSpace($Category)) {
    throw "Pass -Category <name>, optionally with -Subject <name>, or -All."
}

$categories = if ($All) { $SupportedCategories } else { @($Category) }

foreach ($name in $categories) {
    if ($SupportedCategories -notcontains $name) {
        if ($AllCategories -contains $name) {
            throw ("Category '$name' is a real category but has no reader yet: its sources are " +
                "canvas frames, not a uniform tileset, so composing them needs a second reader. " +
                "See the CATEGORY DISPATCH points in this script.")
        }
        throw ("'$name' is not a category. The pipeline defines: $($AllCategories -join ', '). " +
            "See docs/presentation/art-pipeline.md.")
    }

    $sourceDirectory = Join-Path $repoRoot "art/source/$name"
    if (-not (Test-Path -LiteralPath $sourceDirectory)) {
        Write-Warning "No sources under art/source/$name."
        continue
    }

    # Pixelorama sources may ship as `.pxo` or `.pxm` (art-pipeline.md §3).
    # Match by extension rather than `-Filter "*.pxo"`, which silently drops
    # the second format.
    $subjects = if ([string]::IsNullOrWhiteSpace($Subject)) {
        @(Get-ChildItem -LiteralPath $sourceDirectory |
            Where-Object { -not $_.PSIsContainer -and $_.Extension -match '^\.px[om]$' } |
            ForEach-Object { $_.BaseName } | Sort-Object -Unique)
    }
    else { @($Subject) }

    if ($subjects.Count -eq 0) { Write-Warning "No .pxo under art/source/$name."; continue }

    foreach ($each in $subjects) {
        Export-Subject $name $each | ForEach-Object { Write-Output $_ }
    }
}

$processedTerrain = ($categories -contains "terrain")
$processedCharacters = ($categories -contains "characters")

if ($processedTerrain) {
    Write-Output ""
    Write-Output "Only cells marked FILL are safe in a profile's Fill or Path: a fill repeats across"
    Write-Output "the whole floor, so its opposite edges have to match. GroundAtlasTests enforces the"
    Write-Output "same threshold. Which of the candidates is the material and which the patch is an"
    Write-Output "art decision, and stays yours."
}

if ($processedCharacters) {
    Write-Output ""
    Write-Output "Per-frame anchor data lives next to each state at <basename>.frames.json; the per-layer"
    Write-Output "sheet names carry the layer suffix (_body_sheet.png, _garment_sheet.png, etc.). A"
    Write-Output "frame's layerHashes array lets the report say 'body changed, garment did not' — that"
    Write-Output "is the answer the permute/don't-permute architecture exists to surface."
}
