#requires -Version 5.1
[CmdletBinding()]
param([Parameter(Mandatory)][string]$BundlePath)
$ErrorActionPreference = 'Stop'
$folder = (Resolve-Path -LiteralPath $BundlePath).ProviderPath.TrimEnd('\')
$manifest = Join-Path $folder 'FILES.sha256'
$lines = Get-ChildItem -LiteralPath $folder -Recurse -File | Sort-Object FullName | ForEach-Object {
    if ($_.FullName -ne $manifest) {
        $relative = $_.FullName.Substring($folder.Length + 1).Replace('\','/')
        $digest = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        '{0}  {1}' -f $digest, $relative
    }
}
[IO.File]::WriteAllText($manifest, (($lines -join "`n") + "`n"), [Text.UTF8Encoding]::new($false))
