# Re-renders the UI goldens for one plugin.
#
# The deliberate counterpart to scripts/check.ps1 step 4: that one compares, this one writes. Run it
# after an intended UI change, LOOK at the images it writes, then commit them (CONTRIBUTING.md T6).
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\render-goldens.ps1 -Name FooBar

param(
    [Parameter(Mandatory = $true)]
    [string] $Name,

    # Where the plugin's three projects live, relative to the repository root. The template is laid
    # out exactly like a plugin, so -Base templates/new-plugin re-renders its golden too.
    [string] $Base = 'src'
)

$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$previews = Join-Path $root "$Base/$Name.Previews/$Name.Previews.csproj"
$goldens = Join-Path $root "$Base/$Name.Previews/goldens"
$dll = Join-Path $root "$Base/$Name.Previews/bin/Release/$Name.Previews.dll"

if (-not (Test-Path $previews)) {
    Write-Host "no previews project at $previews"
    exit 2
}

& dotnet build $previews -c Release -v q --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "the previews project did not build"
    exit 1
}

if (-not (Test-Path $dll)) {
    Write-Host "no previews assembly at $dll"
    exit 1
}

$hostProject = Join-Path $root "tools/preview/PreviewHost/PreviewHost.csproj"

# --update writes the renders over the goldens instead of comparing them. Same renderer the gate
# uses, so what you look at here is byte-for-byte what check.ps1 will compare next time.
& dotnet run --project $hostProject -c Release --nologo -- `
    --assembly $dll --compare $goldens --update

if ($LASTEXITCODE -eq 0) {
    Write-Host ""
    Write-Host "Goldens rewritten in $goldens. Look at each PNG, then commit it with the change."
}

exit $LASTEXITCODE
