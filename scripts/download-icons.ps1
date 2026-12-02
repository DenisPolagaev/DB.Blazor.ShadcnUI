# Downloads the five icon sets shadcn/ui offers (the exact glyphs the port renders) so
# `node scripts/build-icon-data.mjs` can regenerate Utilities/ShadcnIconData.g.cs.
#
# With -Full it also downloads the whole packages (about 15,700 glyphs) so
# `node scripts/build-icon-libraries.mjs` can regenerate the icon packages
# (src/DB.Blazor.ShadcnUI.Icons.<Set>/Resources/<set>.dat) that resolve <ShadcnIcon Name="..."> by
# the library's own names. Those go to <OutputDirectory>/full/<set>/package.
#
# Sources/versions match the packages shadcn/ui v4 pins (pnpm-lock.yaml):
#   lucide-react 0.474.0, @tabler/icons-react 3.34.1, @hugeicons/core-free-icons 1.2.1,
#   @phosphor-icons/react 2.1.10, @remixicon/react 4.7.0.
# The wrapper-free npm packages below carry the same glyph assets; lucide-static has no 0.474.0
# release, and 0.473.0 ships the identical SVGs for every glyph the port renders.
#   lucide-static 0.473.0, @tabler/icons 3.34.1, @hugeicons/core-free-icons 1.2.1,
#   @phosphor-icons/core 2.1.1, remixicon 4.7.0.
#
# Usage: powershell -ExecutionPolicy Bypass -File scripts/download-icons.ps1 [-Full]
# The generators read $env:ICONS_DIR or %TEMP%\icons.
[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $env:TEMP 'icons'),
    [switch]$Full
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

$lucide = @{
    'chevron-down' = 'chevron-down'; 'chevron-up' = 'chevron-up'; 'chevron-right' = 'chevron-right';
    'chevron-left' = 'chevron-left'; 'more-horizontal' = 'ellipsis'; 'check' = 'check'; 'x' = 'x';
    'search' = 'search'; 'minus' = 'minus'; 'plus' = 'plus'; 'circle' = 'circle'; 'arrow-down' = 'arrow-down';
    'arrow-up-down' = 'arrow-up-down'; 'panel-left' = 'panel-left'; 'circle-check' = 'circle-check';
    'info' = 'info'; 'triangle-alert' = 'triangle-alert'; 'octagon-x' = 'octagon-x'; 'loader' = 'loader-circle';
    'copy' = 'copy'
}
$tabler = @{
    'chevron-down' = 'chevron-down'; 'chevron-up' = 'chevron-up'; 'chevron-right' = 'chevron-right';
    'chevron-left' = 'chevron-left'; 'more-horizontal' = 'dots'; 'check' = 'check'; 'x' = 'x';
    'search' = 'search'; 'minus' = 'minus'; 'plus' = 'plus'; 'circle' = 'circle'; 'arrow-down' = 'arrow-down';
    'arrow-up-down' = 'arrows-up-down'; 'panel-left' = 'layout-sidebar'; 'circle-check' = 'circle-check';
    'info' = 'info-circle'; 'triangle-alert' = 'alert-triangle'; 'octagon-x' = 'alert-octagon';
    'loader' = 'loader'; 'copy' = 'copy'
}
$phosphor = @{
    'chevron-down' = 'caret-down'; 'chevron-up' = 'caret-up'; 'chevron-right' = 'caret-right';
    'chevron-left' = 'caret-left'; 'more-horizontal' = 'dots-three'; 'check' = 'check'; 'x' = 'x';
    'search' = 'magnifying-glass'; 'minus' = 'minus'; 'plus' = 'plus'; 'circle' = 'circle';
    'arrow-down' = 'arrow-down'; 'arrow-up-down' = 'arrows-down-up'; 'panel-left' = 'sidebar';
    'circle-check' = 'check-circle'; 'info' = 'info'; 'triangle-alert' = 'warning';
    'octagon-x' = 'x-circle'; 'loader' = 'spinner'; 'copy' = 'copy'
}
$remixicon = @{
    'chevron-down' = 'Arrows/arrow-down-s-line'; 'chevron-up' = 'Arrows/arrow-up-s-line';
    'chevron-right' = 'Arrows/arrow-right-s-line'; 'chevron-left' = 'Arrows/arrow-left-s-line';
    'more-horizontal' = 'System/more-line'; 'check' = 'System/check-line'; 'x' = 'System/close-line';
    'search' = 'System/search-line'; 'minus' = 'System/subtract-line'; 'plus' = 'System/add-line';
    'circle' = 'System/checkbox-blank-circle-line'; 'arrow-down' = 'Arrows/arrow-down-line';
    'arrow-up-down' = 'Arrows/arrow-up-down-line'; 'panel-left' = 'System/side-bar-line';
    'circle-check' = 'System/checkbox-circle-line'; 'info' = 'System/information-line';
    'triangle-alert' = 'System/error-warning-line'; 'octagon-x' = 'System/close-circle-line';
    'loader' = 'System/loader-line'; 'copy' = 'Document/file-copy-line'
}
$hugeicons = @{
    'chevron-down' = 'ArrowDown01Icon'; 'chevron-up' = 'ArrowUp01Icon'; 'chevron-right' = 'ArrowRight01Icon';
    'chevron-left' = 'ArrowLeft01Icon'; 'more-horizontal' = 'MoreHorizontalCircle01Icon';
    'check' = 'Tick02Icon'; 'x' = 'Cancel01Icon'; 'search' = 'Search01Icon'; 'minus' = 'MinusSignIcon';
    'plus' = 'Add01Icon'; 'circle' = 'CircleIcon'; 'arrow-down' = 'ArrowDown02Icon';
    'arrow-up-down' = 'ArrowUpDownIcon'; 'panel-left' = 'SidebarLeftIcon';
    'circle-check' = 'CheckmarkCircle02Icon'; 'info' = 'InformationCircleIcon';
    'triangle-alert' = 'Alert02Icon'; 'octagon-x' = 'MultiplicationSignCircleIcon';
    'loader' = 'Loading03Icon'; 'copy' = 'Copy01Icon'
}

function Save-Icon([string]$library, [string]$key, [string]$url, [string]$extension) {
    $directory = Join-Path $OutputDirectory $library
    New-Item -ItemType Directory -Force -Path $directory | Out-Null
    $path = Join-Path $directory "$key.$extension"

    for ($attempt = 0; $attempt -lt 4; $attempt++) {
        try {
            Invoke-WebRequest -UseBasicParsing $url -OutFile $path -TimeoutSec 60
            return
        }
        catch {
            Start-Sleep -Milliseconds 300
        }
    }

    throw "Failed to download $library/$key from $url"
}

foreach ($key in $lucide.Keys) {
    Save-Icon 'lucide' $key "https://unpkg.com/lucide-static@0.473.0/icons/$($lucide[$key]).svg" 'svg'
}
foreach ($key in $tabler.Keys) {
    Save-Icon 'tabler' $key "https://unpkg.com/@tabler/icons@3.34.1/icons/outline/$($tabler[$key]).svg" 'svg'
}
foreach ($key in $phosphor.Keys) {
    Save-Icon 'phosphor' $key "https://unpkg.com/@phosphor-icons/core@2.1.1/assets/regular/$($phosphor[$key]).svg" 'svg'
}
foreach ($key in $remixicon.Keys) {
    Save-Icon 'remixicon' $key "https://unpkg.com/remixicon@4.7.0/icons/$($remixicon[$key]).svg" 'svg'
}
foreach ($key in $hugeicons.Keys) {
    Save-Icon 'hugeicons' $key "https://unpkg.com/@hugeicons/core-free-icons@1.2.1/dist/esm/$($hugeicons[$key]).js" 'js'
}

if ($Full) {
    # The whole packages, for the names outside the slot table. A tarball is one request per set and
    # `tar` ships with Windows, so this stays a few downloads instead of ~15,700.
    $packages = [ordered]@{
        'lucide' = 'https://registry.npmjs.org/lucide-static/-/lucide-static-0.473.0.tgz'
        'tabler' = 'https://registry.npmjs.org/@tabler/icons/-/icons-3.34.1.tgz'
        'phosphor' = 'https://registry.npmjs.org/@phosphor-icons/core/-/core-2.1.1.tgz'
        'remixicon' = 'https://registry.npmjs.org/remixicon/-/remixicon-4.7.0.tgz'
        'hugeicons' = 'https://registry.npmjs.org/@hugeicons/core-free-icons/-/core-free-icons-1.2.1.tgz'
    }

    foreach ($name in $packages.Keys) {
        $tgz = Join-Path $OutputDirectory "$name-full.tgz"
        $destination = Join-Path $OutputDirectory "full\$name"
        if (Test-Path (Join-Path $destination 'package')) {
            continue
        }

        for ($attempt = 0; $attempt -lt 4; $attempt++) {
            try {
                Invoke-WebRequest -UseBasicParsing $packages[$name] -OutFile $tgz -TimeoutSec 600
                break
            }
            catch {
                Start-Sleep -Milliseconds 300
                if ($attempt -eq 3) {
                    throw "Failed to download $($packages[$name])"
                }
            }
        }

        New-Item -ItemType Directory -Force -Path $destination | Out-Null
        tar -xzf $tgz -C $destination
        Write-Host "Extracted $name to $destination"
    }
}

Get-ChildItem $OutputDirectory -Recurse -File | Group-Object DirectoryName | Select-Object Name, Count
