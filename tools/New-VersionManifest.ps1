# Sign a complete version manifest with the existing release key container.
# The private key never leaves the signing account and is not part of the repo.
param(
 [Parameter(Mandatory=$true)][string]$Body,
 [Parameter(Mandatory=$true)][string]$Output
)
$ErrorActionPreference='Stop'
$utf8=New-Object System.Text.UTF8Encoding($false)
$data=[IO.File]::ReadAllBytes(([IO.Path]::GetFullPath($Body)))
if($data.Length -lt 64 -or $data.Length -gt 8388608){throw 'Manifest body size is out of range'}
$csp=New-Object System.Security.Cryptography.CspParameters(24)
$csp.KeyContainerName='KaJn.GTA6lmb.Release.v1'
$csp.Flags=[System.Security.Cryptography.CspProviderFlags]::UseExistingKey
$rsa=New-Object System.Security.Cryptography.RSACryptoServiceProvider($csp)
try {
  $source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\LauncherUpdate.cs'))
  if(!$source.Contains($rsa.ToXmlString($false))){throw 'Wrong signing key'}
  $sig=$rsa.SignData($data,[Security.Cryptography.CryptoConfig]::MapNameToOID('SHA256'))
  $envJson=[ordered]@{body=[Convert]::ToBase64String($data);signature=[Convert]::ToBase64String($sig)}
  $dest=[IO.Path]::GetFullPath($Output)
  [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))|Out-Null
  [IO.File]::WriteAllText($dest,($envJson|ConvertTo-Json -Compress),$utf8)
  Write-Output ("signed manifest: " + $dest + " (" + $data.Length + " bytes)")
}finally{$rsa.Dispose()}
