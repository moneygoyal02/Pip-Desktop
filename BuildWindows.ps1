# SPDX-License-Identifier: GPL-3.0-only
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

    $label = (Get-Content -LiteralPath 'VERSION' -Raw -Encoding UTF8).Trim()
    if ($label -cnotmatch '^[0-9]+\.[0-9]+\.[0-9]+(-preview\.[0-9]+)?$') {
        throw 'VERSION must contain a numeric version or an explicit preview number.'
    }
    $framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
    $csc = Join-Path $framework 'csc.exe'
    $references = @(
        'Accessibility.dll', 'System.Xaml.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll',
        'WPF/WindowsBase.dll', 'WPF/PresentationCore.dll', 'WPF/PresentationFramework.dll',
        'WPF/UIAutomationClient.dll', 'WPF/UIAutomationTypes.dll'
    ) | ForEach-Object { '/reference:' + (Join-Path $framework $_) }

    $embedded = @(
        '/resource:LICENSE,Pip.license',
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
        $executable.VersionInfo.ProductVersion.Split('-')[0] -ne $version -or
        $executable.VersionInfo.ProductVersion -cne $label -or
        [regex]::Match($mac, '<key>PipVersion</key>\s*<string>([^<]+)</string>').Groups[1].Value -cne $label) {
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

    # Inspect the actual installer, not just the project manifest. No install.
    $review = Join-Path $PSScriptRoot ('build\msi-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $review -Force | Out-Null
    try {
        $payload = Join-Path $review 'payload'
        $manifest = Join-Path $review 'product.wxs'
        & (Join-Path $WixBin 'dark.exe') -nologo -x $payload -o $manifest $package
        if ($LASTEXITCODE -ne 0) {throw 'Could not check installer payload.'}
        $expected = @{PipExe='Pip.exe'; PipLicense='LICENSE'; PipPrivacy='PRIVACY.md'}
        $unpacked = Join-Path $payload 'File'
        if (@(Get-ChildItem -LiteralPath $unpacked -File -Recurse).Count -ne $expected.Count) {
            throw 'Unexpected installer contents.'
        }
        foreach ($id in $expected.Keys) {
            $inputHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $expected[$id]).Hash
            $installedHash = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $unpacked $id)).Hash
            if ($inputHash -ne $installedHash) {throw "Installer mismatch: $id"}
        }
        Write-Output 'Verified embedded program, license and privacy notice.'
    } catch {
        Remove-Item -LiteralPath $package -Force -ErrorAction SilentlyContinue
        throw
    } finally {
        Remove-Item -LiteralPath $review -Recurse -Force
    }
} finally {
    Pop-Location
}
