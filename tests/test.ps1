param([Parameter(Mandatory=$true)][string]$Package,[Parameter(Mandatory=$true)][string]$Runtime)
$lmb=(Resolve-Path -LiteralPath $Runtime -ErrorAction Stop).Path
$zip=(Resolve-Path -LiteralPath $Package).Path
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
foreach($asset in 'KaJn/original/data','KaJn/verification/release.json','KaJn/input','KaJn/language','fg-switch','Mousse/profiles.pack','bin/launch.ps1','game-dir.txt'){
    if(!(Test-Path -LiteralPath (Join-Path $lmb $asset))){throw "Missing integration fixture: $asset"}
}
$d=Join-Path ([IO.Path]::GetTempPath()) ('test-'+[guid]::NewGuid().ToString('N').Substring(0,6))
New-Item -ItemType Directory -Path $d | Out-Null
Write-Host $d
New-Item -ItemType File -Path "$d/test-only.marker"|Out-Null
foreach($f in 'bin','fg-switch','Mousse','game-dir.txt','BUILD.txt','larp-launcher.exe'){
 Copy-Item -LiteralPath "$lmb/$f" -Destination $d -Recurse
}
foreach($f in 'options.ini','bindings.ini','data'){
 Copy-Item -LiteralPath "$lmb/KaJn/original/$f" -Destination $d -Recurse
}
New-Item -ItemType Directory -Path "$d/KaJn" | Out-Null
Copy-Item "$lmb/KaJn/language" -Destination "$d/KaJn" -Recurse
Copy-Item "$lmb/KaJn/input" -Destination "$d/KaJn" -Recurse
Copy-Item "$lmb/KaJn/verification/release.json" "$d/upstream.json"
Set-Location -LiteralPath (Join-Path $PSScriptRoot '..\src')
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /target:exe /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /resource:catalog.tsv,catalog /resource:options.tsv,options /resource:VB.bindings,vb "/out:$d\test.exe" /r:System.Management.dll Config.cs Neural.cs LauncherUpdate.cs Graphics.cs Input.cs Library.cs Update.cs ..\tests\Tests.cs
if($LASTEXITCODE){throw 'compile'}
Set-Location $d
& "$d\test.exe" $zip *>test.log
Get-Content test.log; if($LASTEXITCODE){throw "Test failed"}
