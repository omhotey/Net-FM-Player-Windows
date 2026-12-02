$ErrorActionPreference = 'Stop'
$base = $PSScriptRoot
$compiler = Join-Path $base 'tools\inno-643-portable\ISCC.exe'
$bootstrapper = Join-Path $base 'installer\prerequisites\MicrosoftEdgeWebview2Setup.exe'
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) { throw 'Компилятор Inno Setup не найден.' }
if (!(Test-Path -LiteralPath $bootstrapper -PathType Leaf)) { throw 'Загрузчик WebView2 не найден.' }
$signature = Get-AuthenticodeSignature -LiteralPath $bootstrapper
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation') { throw 'Недействительная подпись Microsoft у загрузчика WebView2.' }
& $compiler (Join-Path $base 'installer\NET-FM.iss')
if ($LASTEXITCODE -ne 0) { throw "Ошибка сборки установщика: $LASTEXITCODE" }
