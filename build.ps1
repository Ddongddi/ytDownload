param([string]$Compiler, [string]$AppOutput = 'build\ytDownload.exe')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$build = New-Item -ItemType Directory -Force -Path build
$version = (Get-Content -Raw version.txt).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a major.minor.patch version.' }
Set-Content -LiteralPath build\Version.cs -Encoding ASCII -Value "[assembly: System.Reflection.AssemblyVersion(""$version"")]"
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!$Compiler) {
    $Compiler = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
        "$env:ProgramFiles\Inno Setup 7\ISCC.exe"
        (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
    ) | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
}
if (!$Compiler) { throw 'Install Inno Setup or pass -Compiler with the path to ISCC.exe.' }
$files = (Get-ChildItem src -Filter *.cs).FullName
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warnaserror+ /win32manifest:app.manifest "/out:$AppOutput" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /reference:System.Net.Http.dll $files build\Version.cs
if ($LASTEXITCODE) { throw 'C# compilation failed.' }
& $Compiler /Qp "/DAppExe=$AppOutput" "/DAppVersion=$version" setup.iss
if ($LASTEXITCODE) { throw 'Setup build failed.' }
Get-Item dist\ytDownload-Setup.exe | Select-Object FullName,Length
