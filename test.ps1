# Собирает и запускает проверки поведения и разговоров
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$out = Join-Path $env:TEMP 'Kotik.Tests.exe'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
& "$net\csc.exe" /nologo /utf8output /codepage:65001 /platform:x64 "/r:$net\System.Security.dll" "/r:$net\System.Web.Extensions.dll" "/out:$out" "$PSScriptRoot\src\Cat.cs" "$PSScriptRoot\src\Lang.cs" "$PSScriptRoot\src\Mind.cs" "$PSScriptRoot\src\Motion.cs" "$PSScriptRoot\tests\Tests.cs"
if ($LASTEXITCODE -eq 0) { & $out }
exit $LASTEXITCODE
