# Rebuild on Windows using .NET Framework 4.8 and WiX 3.14.1.
# Use -CheckOnly for offline tests: no WiX, installation or browser access.
[CmdletBinding(DefaultParameterSetName='Package')]
param(
    [Parameter(Mandatory=$true, ParameterSetName='Package')][string]$WixBin,
    [Parameter(Mandatory=$true, ParameterSetName='Check')][switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
if (-not $CheckOnly) {
    $WixBin = (Resolve-Path -LiteralPath $WixBin).Path
}
Push-Location $PSScriptRoot
try {

    $framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
    $csc = Join-Path $framework 'csc.exe'
    $references = @(
        'Accessibility.dll', 'System.Xaml.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll',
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
    $executable = Get-Item Pip.exe
    $version = [Reflection.AssemblyName]::GetAssemblyName($executable.FullName).Version.ToString(3)
    $installer = [xml](Get-Content -Raw -LiteralPath 'source\Windows\Setup.wxs')
    $mac = Get-Content -Raw -LiteralPath 'source\Mac\Info.plist'
    $macVersion = [regex]::Match($mac, '<key>CFBundleShortVersionString</key>\s*<string>([^<]+)</string>').Groups[1].Value
    if ($installer.Wix.Product.Version -ne $version -or $version -ne $macVersion -or
        $executable.VersionInfo.FileVersion -ne "$version.0" -or
        $executable.VersionInfo.ProductVersion.Split('-')[0] -ne $version) {
        throw 'App, Windows package and Mac version numbers must match.'
    }
    Write-Output "Checking Pip Desktop $($executable.VersionInfo.ProductVersion)"

    & $csc /nologo /codepage:65001 /target:exe /out:WindowsChecks.exe /main:PipDesktop.Tests $references $embedded $code source\Tests\WindowsChecks.cs
    if ($LASTEXITCODE -ne 0) {throw 'Test compilation failed'}
    & .\WindowsChecks.exe
    if ($LASTEXITCODE -ne 0) {throw 'Checks failed; no package created'}
    if ($CheckOnly) {return}

    New-Item -ItemType Directory -Path 'release' -Force | Out-Null

    & (Join-Path $WixBin 'candle.exe') -nologo -arch x86 -out Setup.wixobj source\Windows\Setup.wxs
    if ($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}
    $package = Join-Path 'release' ("Pip-Desktop-" + $executable.VersionInfo.ProductVersion + '.msi')
    if (Test-Path -LiteralPath $package) {throw 'Output already exists. Keep the original and bump the version or use a clean build folder.'}
    & (Join-Path $WixBin 'light.exe') -nologo -ext WixUIExtension -cultures:en-us -out $package Setup.wixobj
    if ($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}
} finally {
    Pop-Location
}
