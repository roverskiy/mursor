# Собирает Mursor.exe компилятором, который встроен в Windows. Перед сборкой закройте кота.
param([string]$Out = "$PSScriptRoot\Mursor.exe", [switch]$Public)
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$src = Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object { $_.FullName }
$refs = 'System.Xaml.dll', 'System.Security.dll', 'System.Web.Extensions.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll', 'WPF\WindowsBase.dll', 'WPF\UIAutomationClient.dll', 'WPF\UIAutomationTypes.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll' | ForEach-Object { "/r:$net\$_" }
$icon = @(); if (Test-Path "$PSScriptRoot\src\app.ico") { $icon += "/win32icon:$PSScriptRoot\src\app.ico" }
# Свои записи из src\sounds-own заменяют группы с теми же именами. С ключом -Public они не берутся: права на них могут быть чужими
$own = @(); if (-not $Public -and (Test-Path "$PSScriptRoot\src\sounds-own")) { $own = @(Get-ChildItem "$PSScriptRoot\src\sounds-own\*.wav") }
$groups = $own | ForEach-Object { $_.BaseName -replace '\d+$', '' }
$res = @(Get-ChildItem "$PSScriptRoot\src\sounds\*.wav" | Where-Object { $groups -notcontains ($_.BaseName -replace '\d+$', '') }) + $own | ForEach-Object { "/resource:$($_.FullName),sound.$($_.BaseName)" }
$res += Get-ChildItem "$PSScriptRoot\src\art\*" | ForEach-Object { "/resource:$($_.FullName),art.$($_.Name)" }
[Console]::OutputEncoding = [Text.Encoding]::UTF8
& "$net\csc.exe" /nologo /utf8output /codepage:65001 /optimize /platform:x64 /target:winexe $refs $icon $res "/win32manifest:$PSScriptRoot\src\app.manifest" "/out:$Out" $src
exit $LASTEXITCODE
