# Compares the cn-* component tokens of a shadcn/ui style preset with the ported sources.
#
# The comparison is per component, not global: a token counts only when the component family that
# names it in the preset also uses it. That catches the failure a global set hides - a token that
# exists somewhere in the port but not in the part the preset assigns it to.
#
# The preset's markup carries semantic `cn-*` classes; the actual styling lives in the preset
# stylesheet (styles/style-<preset>.css). Comparing cn-* tokens therefore checks that every
# component part of the port is wired to its preset class, which is what a style migration is
# about - the utility classes move into the stylesheet and are not repeated in the C# port.
#
# The same pass checks the data-slot names. Radix/Base UI primitives that render no DOM node
# (Root, Portal, Provider, Collection, Sub) are listed as renderless and skipped.
#
# Usage: ./scripts/check-parity.ps1 -ReferenceDir <dir with the preset's *.tsx files>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ReferenceDir
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$srcRoot = Join-Path $root 'src/DB.Blazor.ShadcnUI'

$map = [ordered]@{
    'accordion'     = 'Accordion'
    'aspect-ratio'  = 'AspectRatio'
    'collapsible'   = 'Collapsible'
    'empty'         = 'Empty'
    'scroll-area'   = 'ScrollArea'
    'toggle'        = 'Toggle'
    'toggle-group'  = 'ToggleGroup'
    'alert'         = 'Alert'
    'alert-dialog'  = 'AlertDialog'
    'avatar'        = 'Avatar'
    'badge'         = 'Badge'
    'button-group'  = 'ButtonGroup'
    'item'          = 'Item'
    'breadcrumb'    = 'Breadcrumb'
    'button'        = 'Button'
    'card'          = 'Card'
    'checkbox'      = 'Checkbox'
    'combobox'      = 'Combobox'
    'command'       = 'Command'
    'context-menu'  = 'ContextMenu'
    'dialog'        = 'Dialog'
    'drawer'        = 'Drawer'
    'dropdown-menu' = 'DropdownMenu'
    'field'         = 'Field'
    'hover-card'    = 'HoverCard'
    'input'         = 'Input'
    'input-group'   = 'InputGroup'
    'input-otp'     = 'InputOTP'
    'kbd'           = 'Kbd'
    'label'         = 'Label'
    'menubar'       = 'Menubar'
    'native-select' = 'NativeSelect'
    'pagination'    = 'Pagination'
    'popover'       = 'Popover'
    'progress'      = 'Progress'
    'radio-group'   = 'RadioGroup'
    'select'        = 'Select'
    'separator'     = 'Separator'
    'sheet'         = 'Sheet'
    'sidebar'       = 'Sidebar'
    'skeleton'      = 'Skeleton'
    'slider'        = 'Slider'
    'sonner'        = 'Sonner'
    'spinner'       = 'Spinner'
    'switch'        = 'Switch'
    'table'         = 'Table'
    'tabs'          = 'Tabs'
    'textarea'      = 'Textarea'
    'tooltip'       = 'Tooltip'
    'attachment'      = 'Attachment'
    'bubble'          = 'Bubble'
    'marker'          = 'Marker'
    'message'         = 'Message'
    'trace'           = 'Trace'
    'navigation-menu' = 'NavigationMenu'
    'calendar'        = 'Calendar'
    'carousel'        = 'Carousel'
    'chart'           = 'Chart'
    'code-block'      = 'CodeBlock'
    'data-table'      = 'DataTable'
    'message-scroller' = 'MessageScroller'
    'questionnaire'   = 'Questionnaire'
    'resizable'       = 'Resizable'
    'typography'      = 'Typography'
    'direction'       = 'Direction'
}

# Tokens the preset stylesheet provides for a component the registry source does not name
# (the style's separator.tsx writes utilities, while style-<preset>.css also carries cn-separator).
$knownExtras = @(
    'cn-separator',
    'cn-separator-horizontal',
    'cn-separator-vertical'
)

# data-slot names of primitives that render no element (Radix Root/Portal/Provider, Base UI
# Collection/Sub). They cannot appear in the port's markup because there is no DOM node.
$renderlessSlots = @(
    'alert-dialog', 'collapsible', 'context-menu', 'context-menu-portal', 'context-menu-sub',
    'dialog', 'drawer', 'drawer-portal', 'dropdown-menu', 'dropdown-menu-portal',
    'dropdown-menu-sub', 'hover-card', 'hover-card-portal', 'menubar', 'menubar-menu',
    'menubar-portal', 'menubar-sub', 'popover', 'select', 'sheet', 'sheet-portal', 'tooltip',
    'tooltip-provider', 'combobox-collection', 'input-group-button'
)

function Get-CnTokens([string]$path) {
    $content = Get-Content $path -Raw
    return @([regex]::Matches($content, 'cn-[a-z0-9-]+') | ForEach-Object { $_.Value } | Sort-Object -Unique)
}

function Get-DataSlots([string]$path) {
    $content = Get-Content $path -Raw
    $slots = @([regex]::Matches($content, 'data-slot="([a-z0-9-]+)"') | ForEach-Object { $_.Groups[1].Value })
    $slots += @([regex]::Matches($content, 'DataSlot="([a-z0-9-]+)"') | ForEach-Object { $_.Groups[1].Value })
    # A component that renames its slot keeps the default in a parameter: `DataSlot ... = "x"`.
    $slots += @([regex]::Matches($content, 'DataSlot\s*(?:\{[^}]*\})?\s*=\s*"([a-z0-9-]+)"') | ForEach-Object { $_.Groups[1].Value })
    $slots += @([regex]::Matches($content, '\bSlot\s*=>\s*"([a-z0-9-]+)"') | ForEach-Object { $_.Groups[1].Value })
    # RenderTreeBuilder writes: builder.AddAttribute(1, "data-slot", "x").
    $slots += @([regex]::Matches($content, '"data-slot",\s*"([a-z0-9-]+)"') | ForEach-Object { $_.Groups[1].Value })
    return @($slots | Sort-Object -Unique)
}

$totalMissing = 0
$slotMissing = 0
foreach ($name in $map.Keys) {
    $tsx = Join-Path $ReferenceDir "$name.tsx"
    if (-not (Test-Path $tsx)) { Write-Host "no reference for $name" -ForegroundColor DarkGray; continue }

    $folder = Join-Path $srcRoot "Components/$($map[$name])"
    $ownFiles = @()
    if (Test-Path $folder) { $ownFiles += @(Get-ChildItem $folder -Recurse -Include *.razor, *.cs -File | Select-Object -ExpandProperty FullName) }
    $ownFiles += @(Get-ChildItem (Join-Path $srcRoot 'Variants') -Filter "$($map[$name])*.cs" -File | Select-Object -ExpandProperty FullName)
    if ($ownFiles.Count -eq 0) { continue }

    $referenceTokens = @(Get-CnTokens $tsx | Where-Object { $knownExtras -notcontains $_ })
    $ownTokens = @($ownFiles | ForEach-Object { Get-CnTokens $_ } | Sort-Object -Unique)

    $missing = @($referenceTokens | Where-Object { $ownTokens -notcontains $_ })
    if ($missing.Count -gt 0) {
        $totalMissing += $missing.Count
        Write-Host "`n[$name] $($missing.Count) cn token(s) missing from the component:" -ForegroundColor Yellow
        $missing | ForEach-Object { Write-Host "  $_" }
    }

    $referenceSlots = @(Get-DataSlots $tsx | Where-Object { $renderlessSlots -notcontains $_ })
    $ownSlots = @($ownFiles | ForEach-Object { Get-DataSlots $_ } | Sort-Object -Unique)
    $missingSlots = @($referenceSlots | Where-Object { $ownSlots -notcontains $_ })
    if ($missingSlots.Count -gt 0) {
        $slotMissing += $missingSlots.Count
        Write-Host "[$name] $($missingSlots.Count) data-slot name(s) missing:" -ForegroundColor Yellow
        $missingSlots | ForEach-Object { Write-Host "  $_" }
    }
}

if ($totalMissing -eq 0 -and $slotMissing -eq 0) {
    Write-Host "`nEvery preset cn token and data-slot is present in its component ($($map.Count) components)." -ForegroundColor Green
}
else {
    Write-Host "`n$totalMissing cn token(s) and $slotMissing data-slot name(s) missing across $($map.Count) components." -ForegroundColor Yellow
    exit 1
}
