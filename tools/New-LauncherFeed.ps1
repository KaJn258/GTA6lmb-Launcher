# Run in the Windows signing account. The signing key is not part of this repository.
param(
 [Parameter(Mandatory=$true)][version]$Version,
 [Parameter(Mandatory=$true)][string]$Notes,
 [string]$Patch,[string[]]$BaseHashes,
 [string]$Full,
 [string]$Output
)
$ErrorActionPreference='Stop'
if(!$Output){$Output=Join-Path $PSScriptRoot '..\updates\stable.json'}
if($Version.Revision -lt 0 -or $Notes.Length -gt 550){throw 'A four-component version and a short description are required'}
$packages=@()
function New-LauncherAsset([string]$Path,[string]$Type){
 $f=Get-Item -LiteralPath $Path
 if($f.Name -cnotmatch '^GTA6lmb-[a-zA-Z0-9._-]{1,92}\.exe$' -or $f.Length -gt 2000000000 -or $f.VersionInfo.FileVersion -ne $Version.ToString()){
    throw 'Check EXE name, size and file version'
 }
 $entry=[ordered]@{type=$Type;host='release';name=$f.Name;size=$f.Length;sha256=(Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant()}
 if($Type -eq 'patch'){
    if(!$BaseHashes -or @($BaseHashes|Where-Object {$_ -notmatch '^[0-9a-f]{64}$'}).Count){throw 'Specify the SHA-256 hashes of the original launcher EXEs'}
    $entry.bases=@($BaseHashes)
 }
 $entry
}
if($Patch){$packages+=New-LauncherAsset $Patch 'patch'}
if($Full){$packages+=New-LauncherAsset $Full 'full'}
if(!$packages.Count){throw 'Supply a patch or compatible full updater'}
$plan=[ordered]@{project='a2754657068/GTA6lmb-Launcher';version=$Version.ToString();notes=$Notes;packages=$packages}
$utf8=New-Object System.Text.UTF8Encoding($false)
$body=$utf8.GetBytes(($plan|ConvertTo-Json -Depth 6 -Compress))
$csp=New-Object System.Security.Cryptography.CspParameters(24)
$csp.KeyContainerName='KaJn.GTA6lmb.Release.v1'
$csp.Flags=[System.Security.Cryptography.CspProviderFlags]::UseExistingKey
$rsa=New-Object System.Security.Cryptography.RSACryptoServiceProvider($csp)
try {
 $source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\LauncherUpdate.cs'))
 if(!$source.Contains($rsa.ToXmlString($false))){throw 'Wrong signing key'}
 $sig=$rsa.SignData($body,[Security.Cryptography.CryptoConfig]::MapNameToOID('SHA256'))
 $envJson=[ordered]@{body=[Convert]::ToBase64String($body);signature=[Convert]::ToBase64String($sig)}
 $dest=[IO.Path]::GetFullPath($Output)
 [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))|Out-Null
 [IO.File]::WriteAllText($dest,($envJson|ConvertTo-Json -Compress),$utf8)
 $plan|ConvertTo-Json -Depth 6
}finally{$rsa.Dispose()}
