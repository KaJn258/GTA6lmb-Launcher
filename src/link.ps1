$ErrorActionPreference='Stop'
$source=[IO.Path]::GetFullPath($env:KAJN_SOURCE)
$link=[IO.Path]::GetFullPath($env:KAJN_LINK)
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\locations'))+'\'
if (-not $link.StartsWith($root,[StringComparison]::OrdinalIgnoreCase) -or
    $link.Substring($root.Length) -notmatch '^([0-9a-f]{32})\\([0-9A-F]{8}\\saves|shaders)$' -or
    -not (Test-Path -LiteralPath $source -PathType Container) -or
    (Test-Path -LiteralPath $link) -or
    $link.StartsWith($source.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid data directory' }
New-Item -ItemType Junction -Path $link -Target $source -ErrorAction Stop | Out-Null
