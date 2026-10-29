# Renders the brand SVGs (Assets/_Project/Art/Brand/Svg) to the PNGs Unity imports (Assets/_Project/Art/Brand),
# with headless Chrome or Edge, whichever is installed. Run from the repository root:
#   powershell -ExecutionPolicy Bypass -File tools/render-brand.ps1
# The SVG files are the source of truth; edit them and run this again, then let Unity reimport.

param([switch]$EclipseOnly)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$svgDir = Join-Path $root "Assets/_Project/Art/Brand/Svg"
$outDir = Join-Path $root "Assets/_Project/Art/Brand"

$browser = @(
    "C:\Program Files\Google\Chrome\Application\chrome.exe",
    "C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
    "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    "C:\Program Files\Microsoft\Edge\Application\msedge.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $browser) { throw "Neither Chrome nor Edge is installed; cannot render the SVG files." }

$work = Join-Path ([IO.Path]::GetTempPath()) ("star-cartel-brand-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $work | Out-Null

function Render($svgName, $pngName, $width, $height) {
    $svgPath = (Join-Path $svgDir $svgName)
    $svgUri = ([Uri](Resolve-Path $svgPath).Path).AbsoluteUri
    $html = Join-Path $work (($pngName -replace "[\\/]", "-") + ".html")
    "<!doctype html><html><body style=`"margin:0;background:transparent`"><img src=`"$svgUri`" width=`"$width`" height=`"$height`" style=`"display:block`"></body></html>" |
        Set-Content -Encoding utf8 $html
    $png = Join-Path $outDir $pngName
    New-Item -ItemType Directory -Force (Split-Path $png) | Out-Null
    & $browser --headless=new --disable-gpu --hide-scrollbars --allow-file-access-from-files --default-background-color=00000000 --user-data-dir="$work/browser-profile" `
        --force-device-scale-factor=1 --window-size="$width,$height" --screenshot="$png" ([Uri]$html).AbsoluteUri | Out-Null
    if (-not (Test-Path $png)) { throw "Rendering $pngName failed." }
    Write-Host "Rendered $pngName ($width x $height)"
}

# Render only the replaceable splash placeholder with -EclipseOnly; other screens keep their current brand art.
Render "eclipse.svg" "Eclipse.png" 512 512
if (-not $EclipseOnly) {
    # The wordmark is 876 x 140 in its own units; it is rendered at twice that for sharp scaling in the menu.
    Render "wordmark.svg" "Wordmark.png" 1752 280
    Render "emblem.svg" "Emblem.png" 512 512
    Render "app-icon.svg" "Icons/AppIcon.png" 1024 1024
    Render "app-icon-background.svg" "Icons/AppIconBackground.png" 432 432
    Render "app-icon-foreground.svg" "Icons/AppIconForeground.png" 432 432
    Render "app-icon.svg" "Icons/Favicon.png" 64 64

    # The web template ships its own copy of the favicon (templates are copied as they are).
    Copy-Item (Join-Path $outDir "Icons/Favicon.png") (Join-Path $root "Assets/WebGLTemplates/StarCartel/TemplateData/favicon.png") -Force
}

if (-not ([IO.Path]::GetFullPath($work)).StartsWith([IO.Path]::GetFullPath([IO.Path]::GetTempPath()), [StringComparison]::OrdinalIgnoreCase)) {
    throw "The render workspace is outside the temporary directory."
}
Remove-Item -Recurse -Force $work
