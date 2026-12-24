<#
.SYNOPSIS
    Builds meme mode's clip pack: takes a green-screen video, keys the green out, cuts it into
    short clips and writes them as WebM files the mod can play.

.DESCRIPTION
    Meme mode plays a clip over the HUD when the bouncing scorebug hits a corner. The green is
    removed HERE, once, rather than in the game: a shipped Unity build cannot compile a shader,
    so there is no runtime chroma key to write. What it can do is decode a VP8 stream that
    carries a real alpha channel, which is exactly what this produces.

    Three passes:

      1. Download     yt-dlp fetches the source video (skipped if it is already there).
      2. Profile      One decode pass measures, every couple of seconds, how much of the frame
                      survives the key. That number is what separates the usable stretches from
                      the two kinds of junk a green-screen pack is full of: frames that are pure
                      green and key away to nothing, and frames with no green at all, which key
                      to an opaque rectangle that would blot out the HUD.
      3. Encode       The stretches inside the usable band become clips, spread across the whole
                      video so the pack is varied, encoded VP8 + Vorbis with alpha.

    The clips are written to the repository's gitignored memeclips folder, which the build copies
    next to the DLL and the mod installs on first run, so a pack reaches the game the same way the
    logos do. They are still NOT part of the repository and must not go into a release: they are
    built from somebody else's video, so keep them local.

.PARAMETER Url
    The source video. Defaults to the MLG green-screen pack meme mode was built against.

.PARAMETER OutDir
    Where the clips go. Defaults to the repository's own memeclips folder, which the build copies
    next to the DLL, and which the mod then installs into the Puck config folder on first run.
    Building a pack and rebuilding the mod is therefore all it takes to install one.

    That folder is gitignored, so the clips stay out of the repository. They are cut from
    somebody else's video: keep them local and leave them out of any release.

    Pass the Puck config folder directly if you would rather skip the build step:
    config\ModHub\Scoreboard\memeclips under the game's install.

.PARAMETER Count
    How many clips to produce, spread evenly across the video.

.PARAMETER Seconds
    How long each clip runs.

.PARAMETER MaxSize
    Longest side of a clip in pixels. The clip is fitted inside a box this big, keeping its
    aspect ratio, so the pixel count is bounded whatever shape the crop came out.

    This is the one setting that bounds how sharp a clip can ever look, and 420 is well under
    what it is drawn at: memeClipScale defaults to 1, so MemeClipPlayer.SizeFrame fits the clip
    to the screen's full height, and a 420x236 clip on a 1080p display is blown up about four
    and a half times. That upscale, not the encoder, is why the clips look soft - which is also
    why the quality settings below can be pushed as hard as they are. Raise THIS, not Crf, if a
    pack ever needs to look better; it costs bytes roughly with the pixel count.

.PARAMETER Fps
    Frames a second. These are gag clips over a HUD, not footage anyone studies, and dropping
    from 30 is most of the size saving for none of the effect.

.PARAMETER Crf
    libvpx quality, 4 (best) to 63 (worst).

    58 with the 160k cap below, measured over four clips against the old 46/300k: 35% smaller,
    with the keyed edges unchanged over a rink-blue background and fine detail (keycaps, a
    particle field) still reading at playback size. There is that much room because of the
    upscale described under MaxSize - detail finer than the 4.5x blow-up is thrown away on the
    way to the screen whether or not it was encoded.

    Drop to 54 with a 200k cap for a visually safer pack at 23% off, or go further than 58 only
    with a look at the result: past about 60 the key edges start to crumb.

.PARAMETER AudioBitrate
    Audio bitrate in kbit/s. Mono, because an airhorn does not need a stereo image. Worth little
    either way - Vorbis undershoots this badly on short mono gag audio, so the whole audio track
    measures 5 KB or so a clip against a nominal 24 - so it is set low and forgotten.

.PARAMETER VideoBitrate
    Video bitrate cap in kbit/s. On a busy clip - fire, particles, falling snow - this and not
    Crf is what decides the size, because the quality target asks for more than the cap allows.
    Lower it to squeeze the big clips without touching the quiet ones.

    Note that the cap is paid TWICE over: libvpx encodes the alpha channel as a second VP8
    stream in the WebM side-channel, and it is no free extra - measured at 19% to 43% of every
    finished clip. Nothing exposes a separate quality knob for it, so Crf and this cap are what
    move it, and cleaning the mask first does not help (a median pass over the alpha bought 2%,
    because the mask is genuinely detailed rather than speckled).

.PARAMETER NoCrop
    Keep the full frame instead of cropping to the subject. Cropping is normally a clear win -
    the space around a subject is transparent, so it costs bitrate AND shrinks the subject on
    screen, because the mod scales a clip by its own height. Use this if a clip pack is being
    cut from footage where the framing itself matters.

.PARAMETER KeyColor
    The green to key out, as hex.

.PARAMETER Similarity
    How far from KeyColor still counts as the background, 0.01 to 1. Raise it if green survives
    around the edges of the subject; lower it if parts of the subject are being eaten.

.PARAMETER WorkDir
    Scratch space for the download and the profile. Defaults to a temp folder.

.EXAMPLE
    .\build-memeclips.ps1
    Builds the default 40-clip pack into the repository's memeclips folder. Rebuild the mod
    afterwards and it is copied next to the DLL and installed on the next run.

.EXAMPLE
    .\build-memeclips.ps1 -Url "https://youtu.be/..." -Count 20 -Seconds 3
    A smaller pack of shorter clips from a different video.

.EXAMPLE
    .\build-memeclips.ps1 -Crf 54 -VideoBitrate 200
    The cautious quality setting: about a fifth bigger than the default pack, and the one to
    reach for if a particular source keys badly enough that the default starts to show.
#>

[CmdletBinding()]
param(
    [string] $Url        = 'https://www.youtube.com/watch?v=PPM7m51hoZU',
    # The repository's own memeclips folder, resolved from this script rather than from the
    # working directory, so the default holds wherever the script is run from.
    [string] $OutDir     = (Join-Path (Split-Path -Parent $PSScriptRoot) 'memeclips'),
    [int]    $Count        = 40,
    [double] $Seconds      = 4.0,
    [int]    $MaxSize      = 420,
    [int]    $Fps          = 18,
    [int]    $Crf          = 58,
    [int]    $AudioBitrate = 32,
    [int]    $VideoBitrate = 160,
    [switch] $NoCrop,
    [string] $KeyColor   = '0x00FF00',
    [double] $Similarity = 0.25,
    [string] $WorkDir    = (Join-Path $env:TEMP 'scorebug-memeclips')
)

$ErrorActionPreference = 'Stop'

# How often the profile pass samples the video, in seconds. Also the granularity a clip's start
# can land on, which is why it is not smaller: a finer grid costs a longer pass and buys nothing,
# because a clip four seconds long does not care about a two second shift.
$SampleStep = 2.0

# The usable band, as a mean alpha out of 255 over the sampled frame.
#   below MinAlpha  the frame keys away to nothing - a plain green card, a fade, a gap
#   above MaxAlpha  too little of it is green to be a green screen at all - a title card, a
#                   piece of footage with no key in it, a watermark over white
$MinAlpha = 6
$MaxAlpha = 170

function Require-Tool([string] $name) {
    $cmd = Get-Command $name -ErrorAction SilentlyContinue
    if (-not $cmd) {
        throw "$name is not on PATH. Install it (winget install $name) and run this again."
    }
    return $cmd.Source
}

Write-Host ''
Write-Host 'Meme mode clip pack' -ForegroundColor Cyan
Write-Host '===================' -ForegroundColor Cyan

$ytdlp  = Require-Tool 'yt-dlp'
$ffmpeg = Require-Tool 'ffmpeg'

New-Item -ItemType Directory -Force -Path $WorkDir | Out-Null
New-Item -ItemType Directory -Force -Path $OutDir  | Out-Null

# ---------------------------------------------------------------- 1. download

$source = Get-ChildItem -Path $WorkDir -Filter 'src.*' -File |
          Where-Object { $_.Extension -in '.mkv', '.mp4', '.webm' } |
          Select-Object -First 1

if ($source) {
    Write-Host "[1/3] Source already downloaded: $($source.Name)" -ForegroundColor DarkGray
} else {
    Write-Host '[1/3] Downloading the source video...' -ForegroundColor Yellow
    & $ytdlp -f 'bv*[height<=720]+ba/b[height<=720]' --no-warnings `
             -o (Join-Path $WorkDir 'src.%(ext)s') $Url
    if ($LASTEXITCODE -ne 0) {
        throw "yt-dlp failed. If it reported HTTP 403 or asked for a reload, run 'yt-dlp -U' and try again."
    }
    $source = Get-ChildItem -Path $WorkDir -Filter 'src.*' -File |
              Where-Object { $_.Extension -in '.mkv', '.mp4', '.webm' } |
              Select-Object -First 1
    if (-not $source) { throw 'yt-dlp reported success but produced no file.' }
}

$srcPath = $source.FullName

# ---------------------------------------------------------- 2. profile the key

$profilePath = Join-Path $WorkDir 'alpha.txt'

if (Test-Path $profilePath) {
    Write-Host '[2/3] Reusing the alpha profile from a previous run.' -ForegroundColor DarkGray
} else {
    Write-Host '[2/3] Measuring how much of each frame survives the key...' -ForegroundColor Yellow

    # format=yuva420p BEFORE chromakey matters: without an alpha channel on the way in, the
    # filter has nowhere to write the key and the whole chain fails to reinitialise.
    $profileFilter = "fps=1/$SampleStep,scale=160:-2,format=yuva420p," +
                     "chromakey=${KeyColor}:${Similarity}:0.08,alphaextract,format=gray," +
                     'signalstats,metadata=print'

    $raw = & $ffmpeg -hide_banner -nostdin -i $srcPath -an -vf $profileFilter -f null - 2>&1
    $raw | Select-String -Pattern 'YAVG=([0-9.]+)' -AllMatches |
        ForEach-Object { $_.Matches } |
        ForEach-Object { $_.Groups[1].Value } |
        Set-Content -Path $profilePath
}

$alpha = @(Get-Content $profilePath | ForEach-Object { [double] $_ })
if ($alpha.Count -eq 0) { throw 'The profile pass measured nothing. Is the source video readable?' }

Write-Host ("      $($alpha.Count) samples over " +
            ('{0:N0}' -f ($alpha.Count * $SampleStep)) + 's of video.') -ForegroundColor DarkGray

# --------------------------------------------------------- 3. choose and encode

# A window is usable when every sample inside it keys to something, and to not too much. Checking
# every sample rather than the average keeps out windows that straddle a cut from a good clip
# into a title card - the mean would look fine and half the clip would be a white rectangle.
$samplesPerClip = [Math]::Max(1, [int][Math]::Ceiling($Seconds / $SampleStep))
$candidates = New-Object System.Collections.Generic.List[int]

for ($i = 0; $i -le $alpha.Count - $samplesPerClip; $i++) {
    $ok = $true
    for ($j = 0; $j -lt $samplesPerClip; $j++) {
        $v = $alpha[$i + $j]
        if ($v -lt $MinAlpha -or $v -gt $MaxAlpha) { $ok = $false; break }
    }
    if ($ok) { $candidates.Add($i) | Out-Null }
}

Write-Host "      $($candidates.Count) usable windows." -ForegroundColor DarkGray
if ($candidates.Count -eq 0) {
    throw 'Nothing in this video keys cleanly. Try a different -Similarity, or a different video.'
}

# Spread the picks across the whole video instead of taking the first N, which would make a pack
# entirely out of the opening minute, and keep them from overlapping so no two clips share
# footage.
$chosen = New-Object System.Collections.Generic.List[int]
$stride = [Math]::Max(1, [int]($candidates.Count / $Count))
$lastEnd = -1

for ($k = 0; $k -lt $candidates.Count -and $chosen.Count -lt $Count; $k += $stride) {
    $idx = $candidates[$k]
    if ($idx -le $lastEnd) { continue }
    $chosen.Add($idx) | Out-Null
    $lastEnd = $idx + $samplesPerClip - 1
}

Write-Host "[3/3] Encoding $($chosen.Count) clips to:" -ForegroundColor Yellow
Write-Host "      $OutDir" -ForegroundColor DarkGray

# Clear out a previous pack so a rebuild with a smaller -Count does not leave the old extras
# behind, which would quietly make the pack bigger than asked for.
Get-ChildItem -Path $OutDir -Filter 'memeclip-*.webm' -File -ErrorAction SilentlyContinue |
    Remove-Item -Force

# The key itself, shared by the crop probe and the encode so the two always agree on what counts
# as background. despill takes the green cast off the edges of the subject, which is otherwise
# what gives a keyed clip its tell-tale lime halo over a dark background - and the rink is dark.
$key = "format=yuva420p,chromakey=${KeyColor}:${Similarity}:0.08"

# The source's own size, to bound a detected crop box and to pad it without running off the edge.
$probe = & $ffmpeg -hide_banner -nostdin -i $srcPath -f null - 2>&1 |
         Select-String -Pattern 'Stream.*Video.*?\s(\d{2,5})x(\d{2,5})' | Select-Object -First 1
$srcW = if ($probe) { [int] $probe.Matches[0].Groups[1].Value } else { 1920 }
$srcH = if ($probe) { [int] $probe.Matches[0].Groups[2].Value } else { 1080 }

# How much to leave around a detected subject, so nothing is shaved off a soft edge or a bit of
# motion the probe's sampling missed.
$pad = [int] ([Math]::Max($srcW, $srcH) * 0.02)

<#
    The subject's bounding box over the whole clip, as an ffmpeg crop filter, or $null to keep
    the full frame.

    cropdetect is run on the ALPHA channel, where transparent reads as black, so what it finds is
    exactly the region the key left behind. reset=0 accumulates over every frame, so a subject
    that moves or enters late keeps all the room it ever uses.

    It is parsed strictly, and that is not fussiness: on a stretch that keys away to nothing
    cropdetect has no bounding box to report and emits an inverted one - crop=18:-718:622:720 is
    a real example from this very video. A loose parse feeds that straight into the encoder and
    produces an 18-pixel-wide clip. Anything that is not four plain integers, or that comes out
    implausibly small, means "do not crop".
#>
function Get-SubjectCrop([double] $start) {
    $out = & $ffmpeg -hide_banner -nostdin -ss $start -t $Seconds -i $srcPath `
                     -vf "$key,alphaextract,cropdetect=limit=24:round=2:reset=0" -f null - 2>&1

    $m = $out | Select-String -Pattern 'crop=(\d+):(\d+):(\d+):(\d+)' -AllMatches |
         ForEach-Object { $_.Matches } | Select-Object -Last 1
    if (-not $m) { return $null }

    $w = [int] $m.Groups[1].Value
    $h = [int] $m.Groups[2].Value
    $x = [int] $m.Groups[3].Value
    $y = [int] $m.Groups[4].Value

    # Degenerate or barely-there boxes are not worth trusting - a subject smaller than this is
    # more likely to be a stray pixel that survived the key than anything anyone wants to see.
    if ($w -lt 64 -or $h -lt 64) { return $null }
    if ($w -gt $srcW -or $h -gt $srcH) { return $null }

    # Pad, then clamp back inside the frame. Even numbers throughout: yuv420 chroma is subsampled
    # and an odd offset or size makes the encoder reject the filter.
    $x2 = [Math]::Min($srcW, $x + $w + $pad)
    $y2 = [Math]::Min($srcH, $y + $h + $pad)
    $x  = [Math]::Max(0, $x - $pad)
    $y  = [Math]::Max(0, $y - $pad)
    $w  = ($x2 - $x) - (($x2 - $x) % 2)
    $h  = ($y2 - $y) - (($y2 - $y) % 2)
    $x  = $x - ($x % 2)
    $y  = $y - ($y % 2)

    # Cropping almost the whole frame is all cost and no benefit.
    if ($w * $h -gt $srcW * $srcH * 0.97) { return $null }

    return "crop=${w}:${h}:${x}:${y}"
}

$made = 0
$n = 0
$cropped = 0
foreach ($idx in $chosen) {
    $n++
    $start = $idx * $SampleStep
    $out = Join-Path $OutDir ('memeclip-{0:D3}.webm' -f $n)

    Write-Progress -Activity 'Encoding clips' -Status "$n of $($chosen.Count)" `
                   -PercentComplete (100.0 * $n / $chosen.Count)

    $crop = if ($NoCrop) { $null } else { Get-SubjectCrop $start }
    if ($crop) { $cropped++ }

    # Fit inside a MaxSize box rather than forcing a height: after a crop the aspect ratio is
    # whatever the subject happened to be, and a fixed height would blow a tall narrow crop up
    # into far more pixels than a wide one.
    $scale = "scale=${MaxSize}:${MaxSize}:force_original_aspect_ratio=decrease:force_divisible_by=2"
    # -join rather than Join-String: this has to run under Windows PowerShell 5.1 too.
    $filter = (@($key, 'despill=type=green', $crop, $scale, "fps=$Fps") |
               Where-Object { $_ }) -join ','

    # -auto-alt-ref 0 is required: libvpx cannot use alternate reference frames and an alpha
    # channel at the same time, and with it left on the alpha is silently dropped.
    # alpha_mode=1 is the WebM tag that tells a decoder the alpha side-channel is there at all.
    & $ffmpeg -hide_banner -nostdin -loglevel error `
        -ss $start -t $Seconds -i $srcPath `
        -vf $filter `
        -c:v libvpx -pix_fmt yuva420p -auto-alt-ref 0 -crf $Crf -b:v "${VideoBitrate}k" `
        -c:a libvorbis -b:a "${AudioBitrate}k" -ac 1 `
        -metadata:s:v:0 alpha_mode=1 `
        -y $out 2>&1 | Out-Null

    if ($LASTEXITCODE -eq 0 -and (Test-Path $out)) { $made++ }
    else { Write-Warning "Clip $n (at ${start}s) failed to encode." }
}

Write-Progress -Activity 'Encoding clips' -Completed

$size = (Get-ChildItem -Path $OutDir -Filter 'memeclip-*.webm' -File |
         Measure-Object -Property Length -Sum).Sum

Write-Host ''
Write-Host ("Done: $made clips, $('{0:N1}' -f ($size / 1MB)) MB " +
            "($('{0:N0}' -f ($size / 1KB / [Math]::Max(1,$made))) KB each, " +
            "$cropped cropped to the subject).") -ForegroundColor Green
Write-Host 'Switch MEME MODE on under STYLES in the scorebug config panel.' -ForegroundColor Green
Write-Host ''
