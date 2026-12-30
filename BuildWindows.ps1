# Rebuild on Windows using .NET Framework 4.8 and WiX 3.14.1.
param([Parameter(Mandatory=$true)][string]$WixBin)
$ErrorActionPreference = 'Stop'
$WixBin = (Resolve-Path -LiteralPath $WixBin).Path
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Path 'release' -Force | Out-Null

    $framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
    $csc = Join-Path $framework 'csc.exe'
    $references = @(
        'System.Xaml.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll',
        'WPF/WindowsBase.dll', 'WPF/PresentationCore.dll', 'WPF/PresentationFramework.dll',
        'WPF/UIAutomationClient.dll', 'WPF/UIAutomationTypes.dll'
    ) | ForEach-Object { '/reference:' + (Join-Path $framework $_) }

    $embedded = @(
        '/resource:source\Shared\feeds.txt,Pip.feeds',
        '/resource:source\Shared\pip.png,Pip.sheet',
        '/resource:source\Windows\Settings.xaml,Pip.view',
        '/win32icon:source\Windows\Pip.ico'
    )
    $code = (Get-ChildItem -LiteralPath 'source/Windows' -Filter '*.cs').FullName

    & $csc /nologo /optimize+ /codepage:65001 /target:winexe /platform:anycpu /out:Pip.exe $references $embedded $code
    if ($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}
    Get-Item Pip.exe | Select-Object Length, @{Name='Version';Expression={$_.VersionInfo.ProductVersion}}

    $framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
    $csc = Join-Path $framework 'csc.exe'
    $references = @(
        'System.Xaml.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll',
        'WPF/WindowsBase.dll', 'WPF/PresentationCore.dll', 'WPF/PresentationFramework.dll',
        'WPF/UIAutomationClient.dll', 'WPF/UIAutomationTypes.dll'
    ) | ForEach-Object { '/reference:' + (Join-Path $framework $_) }

    $embedded = @(
        '/resource:source\Shared\feeds.txt,Pip.feeds',
        '/resource:source\Shared\pip.png,Pip.sheet',
        '/resource:source\Windows\Settings.xaml,Pip.view',
        '/win32icon:source\Windows\Pip.ico'
    )
    $code = (Get-ChildItem -LiteralPath 'source/Windows' -Filter '*.cs').FullName

    & $csc /nologo /codepage:65001 /target:exe /out:WindowsChecks.exe /main:PipDesktop.Tests $references $embedded $code source\Tests\WindowsChecks.cs
    if ($LASTEXITCODE -eq 0) { & .\WindowsChecks.exe }

    if ($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}

    & (Join-Path $WixBin 'candle.exe') -nologo -arch x86 -out Setup.wixobj source\Windows\Setup.wxs
    if ($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}
    & (Join-Path $WixBin 'light.exe') -nologo -ext WixUIExtension -cultures:en-us -out release\Pip-Desktop-0.4.0.msi Setup.wixobj
    if ($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}
} finally {
    Pop-Location
}
