$ErrorActionPreference = 'Stop'
$base = $PSScriptRoot
$compiler = Join-Path $base 'tools\inno-643-portable\ISCC.exe'
$dependencies = @(
  'installer\prerequisites\MicrosoftEdgeWebView2RuntimeInstallerX64.exe',
  'installer\prerequisites\NDP48-x86-x64-AllOS-ENU.exe'
)
foreach ($item in $dependencies) {
  $file = Join-Path $base $item
  if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Не найден обязательный компонент: $item" }
  $signature = Get-AuthenticodeSignature -LiteralPath $file
  if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation') { throw "Недействительная подпись Microsoft: $item" }
}
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) { throw 'Компилятор Inno Setup не найден в tools\inno-643-portable.' }
& $compiler (Join-Path $base 'installer\NET-FM-offline.iss')
if ($LASTEXITCODE -ne 0) { throw "Ошибка сборки установщика: $LASTEXITCODE" }
