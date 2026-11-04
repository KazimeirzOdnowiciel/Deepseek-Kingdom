# Instantiates a new plugin from templates/new-plugin, deterministically.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\new-plugin.ps1 -Name FooBar
#   ... -Name FooBar -DisplayName "Foo Bar" -Punchline "Counts things." -Tags "utility;ui"
#
# Copying the template by hand means renaming fourteen separate tokens across three projects, and
# every one of them that is missed fails in a different place: a missed `PluginName` in the
# previews csproj breaks the golden build, a missed one in `InternalsVisibleTo` breaks the preview
# at run time, and a missed window id resets a user's saved window position. So the rename is done
# here, once, and the result is gated before the command returns.
#
# What it does NOT do, on purpose:
#   - it does not add the plugin to build.ps1 - being in src/ is not publishing (P1);
#   - it does not create icons/<Name>.png - that is a publishing step;
#   - it does not commit anything.
#
# The name becomes the InternalName (config folder, log tag, plugin identity) and cannot change
# after the first release (N7).

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string] $Name,

    # Shown in /xlplugins, the window title, the main heading and the chat prefix.
    # Defaults to the PascalCase name split into words: FooBar -> "Foo Bar".
    [string] $DisplayName,

    # Four parts. Dalamud will not offer an update on a version it has seen before (P4).
    [string] $Version = '0.0.0.1',

    [string] $Punchline,
    [string] $Description,
    [string] $Tags,

    # Skip the gate. The golden is still re-rendered, because a stale golden is a broken gate.
    [switch] $SkipGate,

    # Replace an existing src/<Name> and friends.
    [switch] $Force
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$templateRoot = Join-Path $root 'templates/new-plugin'
$srcRoot = Join-Path $root 'src'

# --- validate -------------------------------------------------------------------------------------

if ($Name -notmatch '^[A-Za-z][A-Za-z0-9]{1,30}$') {
    Write-Host "invalid name '$Name': letters and digits only, starting with a letter, 2-31 characters."
    Write-Host "It becomes the AssemblyName, the namespace and a C# identifier, so no spaces or hyphens."
    exit 2
}

if ($Name -in @('PluginName', 'Tests', 'Previews', 'Plugin')) {
    Write-Host "invalid name '$Name': reserved by the template layout."
    exit 2
}

# C# reserved words would need an @-suffix to be an identifier, and a plugin identity you cannot
# type without escaping is a plugin identity you will regret (N7).
$reserved = @(
    'abstract', 'as', 'base', 'bool', 'break', 'byte', 'case', 'catch', 'char', 'checked', 'class',
    'const', 'continue', 'decimal', 'default', 'delegate', 'do', 'double', 'else', 'enum', 'event',
    'explicit', 'extern', 'false', 'finally', 'fixed', 'float', 'for', 'foreach', 'goto', 'if',
    'implicit', 'in', 'int', 'interface', 'internal', 'is', 'lock', 'long', 'namespace', 'new',
    'null', 'object', 'operator', 'out', 'override', 'params', 'private', 'protected', 'public',
    'readonly', 'ref', 'return', 'sbyte', 'sealed', 'short', 'sizeof', 'stackalloc', 'static',
    'string', 'struct', 'switch', 'this', 'throw', 'true', 'try', 'typeof', 'uint', 'ulong',
    'unchecked', 'unsafe', 'ushort', 'using', 'virtual', 'void', 'volatile', 'while'
)

if ($reserved -contains $Name.ToLowerInvariant()) {
    Write-Host "invalid name '$Name': it is a C# keyword."
    exit 2
}

if ([string]::IsNullOrWhiteSpace($DisplayName)) {
    $DisplayName = [regex]::Replace($Name, '(?<=[a-z0-9])(?=[A-Z])', ' ')
}

if ($DisplayName -notmatch "^[A-Za-z0-9][A-Za-z0-9 .&'()\-_:]{0,60}$") {
    Write-Host "invalid display name '$DisplayName': letters, digits, spaces and .&'()-_: only."
    Write-Host "It is embedded in C# string literals and in the ### window ids, so quotes and # are out."
    exit 2
}

if ($Version -notmatch '^\d+\.\d+\.\d+\.\d+$') {
    Write-Host "invalid version '$Version': four parts, like 0.1.0.0 (P4)."
    exit 2
}

$projects = @(
    @{ Source = 'PluginName'; SourceProject = 'PluginName.csproj'; Folder = $Name; File = "$Name.csproj" },
    @{ Source = 'PluginName.Tests'; SourceProject = 'PluginName.Tests.csproj'; Folder = "$Name.Tests"; File = "$Name.Tests.csproj" },
    @{ Source = 'PluginName.Previews'; SourceProject = 'PluginName.Previews.csproj'; Folder = "$Name.Previews"; File = "$Name.Previews.csproj" }
)

$existing = @($projects | Where-Object { Test-Path (Join-Path $srcRoot $_.Folder) })
if ($existing.Count -gt 0 -and -not $Force) {
    Write-Host "already exists: $(($existing | ForEach-Object { "src/$($_.Folder)" }) -join ', ')"
    Write-Host "pass -Force to replace it, or pick another name."
    exit 2
}

if (-not (Test-Path (Join-Path $templateRoot 'PluginName/PluginName.csproj'))) {
    Write-Host "no template at $templateRoot"
    exit 2
}

# --- copy -----------------------------------------------------------------------------------------

# A manual recursive copy rather than Copy-Item -Recurse so bin/ and obj/ never travel: they hold
# absolute paths and stale assemblies from the template, and a copied obj/ makes the first build
# of the new plugin fail in a way that looks like a code error.
function Copy-Tree {
    param([string] $From, [string] $To)

    New-Item -ItemType Directory -Force -Path $To | Out-Null
    foreach ($item in Get-ChildItem -LiteralPath $From -Force) {
        if ($item.PSIsContainer) {
            if ($item.Name -in @('bin', 'obj', '.vs', 'artifacts')) { continue }
            Copy-Tree -From $item.FullName -To (Join-Path $To $item.Name)
        }
        else {
            Copy-Item -LiteralPath $item.FullName -Destination (Join-Path $To $item.Name) -Force
        }
    }
}

foreach ($project in $projects) {
    $target = Join-Path $srcRoot $project.Folder
    if (Test-Path $target) { Remove-Item -LiteralPath $target -Recurse -Force }

    Copy-Tree -From (Join-Path $templateRoot $project.Source) -To $target
}

# --- rename the project files ---------------------------------------------------------------------

foreach ($project in $projects) {
    $folder = Join-Path $srcRoot $project.Folder
    Rename-Item -LiteralPath (Join-Path $folder $project.SourceProject) -NewName $project.File
}

# --- rename the tokens ----------------------------------------------------------------------------

$command = '/' + $Name.ToLowerInvariant()

# Order matters only in that the tokens are disjoint; each is replaced everywhere it appears.
# PluginName    -> the InternalName (namespaces, csproj refs, InternalsVisibleTo, ### ids, the
#                  WindowSystem name and the preview's sample config path)
# Plugin Name   -> the display name (heading, window titles, csproj <Name>, DisplayName)
# /newplugin    -> the slash command
#
# The display name reaches two languages that disagree about `&`: a C# string literal wants it raw,
# the csproj <Name> element wants `&amp;`. Unescaped it is not a formatting problem, it is invalid
# XML - restore fails before the compiler ever runs.
function Escape-Xml {
    param([string] $Value)

    $Value.Replace('&', '&amp;').Replace('<', '&lt;').Replace('>', '&gt;')
}

$codeReplacements = [ordered]@{
    'PluginName'  = $Name
    'Plugin Name' = $DisplayName
    '/newplugin'  = $command
}

$xmlReplacements = [ordered]@{
    'PluginName'  = $Name
    'Plugin Name' = (Escape-Xml $DisplayName)
    '/newplugin'  = $command
}

$textExtensions = @('.cs', '.csproj', '.props', '.xml', '.json', '.md', '.txt')

function Write-Utf8NoBom {
    param([string] $Path, [string] $Text)

    # The gate enforces LF (ENDOFLINE); a CRLF file written here would fail it before the code
    # was ever looked at.
    $normalized = $Text -replace "`r`n", "`n"
    [System.IO.File]::WriteAllText($Path, $normalized, (New-Object System.Text.UTF8Encoding($false)))
}

foreach ($project in $projects) {
    $folder = Join-Path $srcRoot $project.Folder
    $files = Get-ChildItem -LiteralPath $folder -Recurse -File |
        Where-Object { $textExtensions -contains $_.Extension }

    foreach ($file in $files) {
        $text = [System.IO.File]::ReadAllText($file.FullName)
        $changed = $text
        $replacements = if ($file.Extension -in @('.csproj', '.props', '.xml')) { $xmlReplacements } else { $codeReplacements }

        foreach ($token in $replacements.Keys) {
            $changed = $changed.Replace($token, $replacements[$token])
        }

        if ($changed -ne $text) {
            Write-Utf8NoBom -Path $file.FullName -Text $changed
        }

        # A CRLF file that needed no renaming still fails the gate.
        elseif ($text -match "`r`n") {
            Write-Utf8NoBom -Path $file.FullName -Text $text
        }
    }
}

# --- the manifest ---------------------------------------------------------------------------------

$csproj = Join-Path (Join-Path $srcRoot $Name) "$Name.csproj"

function Set-ManifestElement {
    param([string] $Path, [string] $Element, [string] $Value)

    $text = [System.IO.File]::ReadAllText($Path)
    $pattern = '(?s)<' + $Element + '>.*?</' + $Element + '>'
    if ($text -notmatch $pattern) {
        Write-Host "warning: no <$Element> element in $Path"
        return
    }

    $replacement = '<' + $Element + '>' + (Escape-Xml $Value) + '</' + $Element + '>'
    Write-Utf8NoBom -Path $Path -Text ([regex]::Replace($text, $pattern, $replacement))
}

Set-ManifestElement -Path $csproj -Element 'Version' -Value $Version
if ($Punchline) { Set-ManifestElement -Path $csproj -Element 'Punchline' -Value $Punchline }
if ($Description) { Set-ManifestElement -Path $csproj -Element 'Description' -Value $Description }
if ($Tags) { Set-ManifestElement -Path $csproj -Element 'Tags' -Value $Tags }

# --- formatting -----------------------------------------------------------------------------------

# The template is format-clean, but renaming is not name-neutral: the plugin's own namespace now
# sorts differently among the usings (`using Abc.Windows;` belongs after `using Dalamud.Plugin.Services;`
# and before `using Abc.Views;`). The gate reports that as IMPORTS, so the invariant is restored here
# rather than left for the first gate run to fail on.
Write-Host "[1/3] formatting $Name (the rename can reorder usings)"
foreach ($project in $projects) {
    $projectPath = Join-Path (Join-Path $srcRoot $project.Folder) $project.File
    & dotnet format $projectPath --verbosity quiet
    if ($LASTEXITCODE -ne 0) {
        Write-Host "dotnet format failed for $projectPath"
        exit 1
    }
}

# --- golden ---------------------------------------------------------------------------------------

# The template's golden is a render of its placeholder text, and both the heading and the sample
# config path contain the name. It has to be re-rendered or the very first gate run reports a
# preview mismatch that is not a defect.
Write-Host "[2/3] rendering the golden for $Name"
& (Join-Path $PSScriptRoot 'render-goldens.ps1') -Name $Name
if ($LASTEXITCODE -ne 0) {
    Write-Host "the golden did not render; fix the previews project before continuing."
    exit 1
}

# --- gate -----------------------------------------------------------------------------------------

$gate = 'skipped'
if (-not $SkipGate) {
    Write-Host ""
    Write-Host "[3/3] gate $Name (build, tests, format, previews)"
    & (Join-Path $PSScriptRoot 'check.ps1') -Name $Name
    $gate = if ($LASTEXITCODE -eq 0) { 'passed' } else { 'failed' }
}

# --- report ---------------------------------------------------------------------------------------

$golden = Join-Path (Join-Path $srcRoot "$Name.Previews") 'goldens/main.png'

$steps = @(
    "Look at $golden before committing it - a moved golden is intentional only after you have seen it (T6)."
)

if (-not ($Punchline -and $Description -and $Tags)) {
    $steps += "Replace <Punchline>, <Description> and <Tags> in src/$Name/$Name.csproj; they are still the template's placeholder text, and they are what users read in /xlplugins."
}

$steps += 'Write the plugin body: logic that can be tested goes in Services/ (Dalamud-free, T1), drawing in Views/, the window shell in Windows/.'
$steps += 'Publishing is a separate, deliberate step: add it to `$plugins in build.ps1, drop icons/' + $Name + '.png, set a real version, then commit dist/ with repo.json (P1, P4).'

Write-Host ""
Write-Host "created src/$Name, src/$Name.Tests, src/$Name.Previews"
Write-Host "  InternalName  $Name   (frozen after the first release, N7)"
Write-Host "  display name  $DisplayName"
Write-Host "  command       $command"
Write-Host "  window ids    ###${Name}Main, ###${Name}Config"
Write-Host "  golden        $golden"
Write-Host ""
Write-Host "next:"
for ($i = 0; $i -lt $steps.Count; $i++) {
    Write-Host ("  {0}. {1}" -f ($i + 1), $steps[$i])
}

Write-Host ""
Write-Host "not done on purpose: build.ps1 is untouched and nothing is committed."

[ordered]@{
    plugin = $Name
    golden = 'rendered'
    gate   = $gate
    ok     = ($gate -ne 'failed')
} | ConvertTo-Json -Compress

if ($gate -eq 'failed') { exit 1 }
exit 0
