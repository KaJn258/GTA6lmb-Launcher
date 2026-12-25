param([switch]$Preview, [switch]$Test)
$ErrorActionPreference = 'Stop'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fx 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Windows x64 and .NET Framework 4.8 are required.' }
$out = Join-Path $PSScriptRoot 'artifacts'
$exe = Join-Path $out 'GTA6lmb启动器v1.2.3.exe'
$previewPath = Join-Path $out 'KaJn\preview'
New-Item -ItemType Directory -Path $previewPath -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'docs\usage.md') -Destination (Join-Path $out 'readme.md')
$common = @('/nologo','/codepage:65001','/platform:x64','/optimize+','/r:System.Windows.Forms.dll')
$resources = @('/resource:catalog.tsv,catalog','/resource:options.tsv,options','/resource:VB.bindings,vb','/resource:history.tsv,history')
$references = @('/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:System.Web.Extensions.dll','/r:System.Management.dll')
$wpf = @("/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\WindowsBase.dll",'/r:System.Xaml.dll')
$model = @('Config.cs','Neural.cs','LauncherUpdate.cs','Graphics.cs','Input.cs','Library.cs','Update.cs','Precompile.cs','TrueKeys.cs','OptiScaler.cs','NgxUpdater.cs',
           'Manifest.cs','LocalState.cs','UpdatePlan.cs','ResourceFetcher.cs','UpdateTransaction.cs')
Push-Location -LiteralPath (Join-Path $PSScriptRoot 'src')
try {
    [string[]]$icon = if (Test-Path -LiteralPath 'icon.ico') { '/win32icon:icon.ico' } else { @() }
    & $compiler @common @icon @wpf @references @resources /target:winexe /resource:Theme.xaml,theme "/out:$exe" @model Window.cs GameSession.cs Advice.cs Actions.cs UpdateUi.cs Program.cs
    if ($LASTEXITCODE) { throw "Launcher compilation failed ($LASTEXITCODE)" }
    & $compiler @common @icon /target:winexe "/out:$out\larp-launcher.exe" Entry.cs
    if ($LASTEXITCODE) { throw "Entry compilation failed ($LASTEXITCODE)" }
    # Standalone updater: self-contained so it can replace the launcher itself.
    $updaterDir = Join-Path $out 'KaJn\bin'
    New-Item -ItemType Directory -Path $updaterDir -Force | Out-Null
    & $compiler /nologo /codepage:65001 /platform:x64 /optimize+ /target:winexe `
        /r:System.Web.Extensions.dll /r:System.Management.dll /r:System.Core.dll `
        "/out:$updaterDir\KaJn.Updater.exe" ..\updater\Updater.cs
    if ($LASTEXITCODE) { throw "Updater compilation failed ($LASTEXITCODE)" }
    Write-Output $exe
    if ($Test) {
        $testExe = Join-Path $out 'LauncherTests.exe'
        & $compiler @common @references @resources /target:exe "/out:$testExe" @model ..\tests\Smoke.cs
        if ($LASTEXITCODE) { throw "Test compilation failed ($LASTEXITCODE)" }
        & $testExe
        if ($LASTEXITCODE) { throw "Tests failed ($LASTEXITCODE)" }
        $healthExe = Join-Path $out 'HealthLauncher.exe'
        & $compiler /nologo /codepage:65001 /platform:x64 /optimize+ /target:exe "/out:$healthExe" `
            ..\tests\HealthLauncher.cs
        if ($LASTEXITCODE) { throw "Health launcher compilation failed ($LASTEXITCODE)" }
        $updateTestExe = Join-Path $out 'UpdateTests.exe'
        & $compiler @common @references @resources /r:System.Core.dll /target:exe "/out:$updateTestExe" `
            @model ..\tests\CrossVersionTests.cs
        if ($LASTEXITCODE) { throw "Update test compilation failed ($LASTEXITCODE)" }
        & $updateTestExe
        if ($LASTEXITCODE) { throw "Cross-version tests failed ($LASTEXITCODE)" }
    }
    if ($Preview) {
        # A source-only checkout has no LMB runtime metadata. Use a temporary
        # fixture only for the offline preview, never overwrite a real build.
        $meta = Join-Path $out 'BUILD.txt'
        $fixture = $false
        try {
            if (!(Test-Path -LiteralPath $meta) -and !(Test-Path -LiteralPath (Join-Path $out 'bin\BUILD.txt'))) {
                $stream = [IO.File]::Open($meta, 'CreateNew', 'Write', 'Read')
                try {
                    $fixture = $true
                    $bytes = [Text.Encoding]::ASCII.GetBytes('version=0.8.1')
                    $stream.Write($bytes,0,$bytes.Length)
                } finally { $stream.Dispose() }
            }
            $process = Start-Process -FilePath $exe -ArgumentList '--preview' -PassThru -Wait -WindowStyle Hidden
        } finally {
            if ($fixture -and [IO.File]::ReadAllText($meta) -eq 'version=0.8.1') {
                Remove-Item -LiteralPath $meta
            }
        }
        if ($process.ExitCode) { throw "Preview failed. See $out\KaJn\launcher-error.log" }
        foreach ($page in @((0..13) + 'heap')) {
            if (!(Test-Path -LiteralPath (Join-Path $previewPath "$page.png"))) { throw "Missing preview $page" }
        }
        Write-Output $previewPath
    }
} finally { Pop-Location }
