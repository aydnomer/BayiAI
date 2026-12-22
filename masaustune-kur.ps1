# BayiAI'yi bu bilgisayara kurar: programı yayımlar ve masaüstüne kısayol koyar.
# Kod değiştikten sonra tekrar çalıştırılırsa kurulu programı günceller. Veritabanına dokunmaz.
# Çalıştırma:  powershell -ExecutionPolicy Bypass -File masaustune-kur.ps1
param([string]$Hedef = (Join-Path (Split-Path $PSScriptRoot -Parent) 'BayiAI-Uygulama'))
$ErrorActionPreference = 'Stop'

$exe = Join-Path $Hedef 'BayiAI.UI.exe'
if (Get-Process 'BayiAI.UI' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) {
    Write-Host 'BayiAI açık. Programı kapatıp tekrar deneyin.'; exit 1
}
if (-not (Test-Path (Join-Path $PSScriptRoot 'src\BayiAI.UI\appsettings.json'))) {
    Write-Host 'src\BayiAI.UI\appsettings.json yok. appsettings.example.json dosyasını bu adla kopyalayıp doldurun.'; exit 1
}

dotnet publish (Join-Path $PSScriptRoot 'src\BayiAI.UI\BayiAI.UI.csproj') -c Release -r win-x64 --self-contained true -o $Hedef --nologo -v q
if ($LASTEXITCODE -ne 0) { Write-Host 'Yayımlama başarısız.'; exit 1 }

$kisayol = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) 'BayiAI.lnk'))
$kisayol.TargetPath = $exe
$kisayol.WorkingDirectory = $Hedef
$kisayol.IconLocation = "$exe,0"
$kisayol.Description = 'BayiAI - Bayi Yönetimi ve Ön Muhasebe'
$kisayol.Save()
Write-Host "Kuruldu: $Hedef"
