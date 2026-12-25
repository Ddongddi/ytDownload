$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$version = (Get-Content -Raw version.txt).Trim()
$installer = 'dist\ytDownload-Setup.exe'
$key = New-Object System.Security.Cryptography.CspParameters(24)
$key.KeyContainerName = 'Ddongddi.ytDownload.Release.v1'
$key.Flags = [System.Security.Cryptography.CspProviderFlags]::UseExistingKey
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider($key)
try {
    if (!(Get-Content -Raw src\Updater.cs).Contains($rsa.ToXmlString($false))) {
        throw 'The signing key is different from the public key embedded in the app.'
    }
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $installer).Hash
    $data = [Text.Encoding]::ASCII.GetBytes("v$version`n$hash")
    $signature = $rsa.SignData($data, 'SHA256')
    [IO.File]::WriteAllBytes((Join-Path $PSScriptRoot "$installer.sig"), $signature)
}
finally { $rsa.Dispose() }
