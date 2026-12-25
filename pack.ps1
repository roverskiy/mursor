# Собирает установщик в папку dist. Установщик — это сама программа: по слову Setup в имени файла она предлагает установку.
New-Item -ItemType Directory -Force "$PSScriptRoot\dist" | Out-Null
& "$PSScriptRoot\build.ps1" -Out "$PSScriptRoot\dist\Mursor-Setup.exe" -Public
exit $LASTEXITCODE
