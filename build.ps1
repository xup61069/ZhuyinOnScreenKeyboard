param([switch]$Test, [switch]$Integration, [switch]$Preview, [switch]$Ime, [switch]$ExternalIme)
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework C# compiler was not found.' }
$outputDirectory = Join-Path $projectRoot 'bin'
[System.IO.Directory]::CreateDirectory($outputDirectory) | Out-Null
$sources = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' | ForEach-Object { $_.FullName })
$common = @('/nologo', '/utf8output', '/codepage:65001', '/optimize+', '/warn:4', '/warnaserror+', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Core.dll')
$executable = Join-Path $outputDirectory 'ZhuyinKeyboard.exe'
$icon = Join-Path $projectRoot 'assets\keyboard.ico'
if (-not (Test-Path -LiteralPath $icon)) { & (Join-Path $projectRoot 'tools\build-icon.ps1') }
& $compiler @common /target:winexe /platform:anycpu "/win32icon:$icon" "/win32manifest:$(Join-Path $projectRoot 'app.manifest')" "/out:$executable" @sources
if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed.' }
Copy-Item -LiteralPath (Join-Path $projectRoot 'App.config') -Destination "$executable.config" -Force
Write-Output "Built: $executable"
if ($Test -or $Integration -or $Preview) {
    $testExecutable = Join-Path $outputDirectory 'KeyboardTests.exe'
    & $compiler @common /target:exe /platform:anycpu /main:ZhuyinKeyboard.Tests.KeyboardTests "/win32icon:$icon" "/out:$testExecutable" @sources (Join-Path $projectRoot 'tests\KeyboardTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    Copy-Item -LiteralPath (Join-Path $projectRoot 'App.config') -Destination "$testExecutable.config" -Force
    $testArguments = @()
    if ($Integration) { $testArguments += '--integration' }
    if ($Preview) {
        $previewDirectory = Join-Path $projectRoot 'artifacts'
        [System.IO.Directory]::CreateDirectory($previewDirectory) | Out-Null
        $testArguments += @('--preview', (Join-Path $previewDirectory 'keyboard-preview.png'))
    }
    & $testExecutable @testArguments
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
}
if ($Ime) {
    $imeExecutable = Join-Path $outputDirectory 'ImeShiftTests.exe'
    & $compiler @common /target:exe /platform:anycpu /main:ZhuyinKeyboard.Tests.ImeShiftTests "/out:$imeExecutable" @sources (Join-Path $projectRoot 'tests\ImeShiftTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'IME test compilation failed.' }
    Copy-Item -LiteralPath (Join-Path $projectRoot 'App.config') -Destination "$imeExecutable.config" -Force
    & $imeExecutable
    if ($LASTEXITCODE -ne 0) { throw 'IME tests failed.' }
}
if ($ExternalIme) {
    $externalTest = Join-Path $outputDirectory 'ExternalImeTests.exe'
    & $compiler @common /target:exe /platform:anycpu /main:ZhuyinKeyboard.Tests.ExternalImeTests "/out:$externalTest" @sources (Join-Path $projectRoot 'tests\ExternalImeTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'External IME test compilation failed.' }
    Copy-Item -LiteralPath (Join-Path $projectRoot 'App.config') -Destination "$externalTest.config" -Force
    $keyboardProcess = Start-Process -FilePath $executable -ArgumentList '--startup' -WindowStyle Hidden -PassThru
    try {
        $keyboardProcess.WaitForInputIdle(5000) | Out-Null
        & $externalTest
        if ($LASTEXITCODE -ne 0) { throw 'External IME tests failed.' }
    } finally {
        if (-not $keyboardProcess.HasExited) {
            $keyboardProcess.Refresh()
            $keyboardProcess.CloseMainWindow() | Out-Null
            if (-not $keyboardProcess.WaitForExit(5000)) { throw 'The test keyboard did not close.' }
        }
        $keyboardProcess.Dispose()
    }
}
