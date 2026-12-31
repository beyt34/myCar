<#
.SYNOPSIS
Uygulamayı test eder, derler ve http://arac.localhost sitesini yeni sürüme geçirir.
.DESCRIPTION
Her sürüm C:\Publish\myCar\versions altında kendi klasörüne çıkar; son beşi saklanır. Yeni sürüm açılmazsa site önceki sürüme döner.
Sürüm değişmeden hemen önce kayıtların yedeği Belgeler\DbBackup\myCar klasörüne alınır.
Site bir kez iis-setup.ps1 ile kurulur.
.PARAMETER Version
Derleme yapmadan, saklanan bir sürüme geçer. Sürümün adı, versions altındaki klasörün adıdır.
.EXAMPLE
./publish.ps1
.EXAMPLE
./publish.ps1 -Version 2026-12-30-211500
#>
#Requires -Version 7.4
param([string]$Version)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$url = 'http://arac.localhost'
$publish = 'C:\Publish\myCar'
$versions = "$publish\versions"
$config = "$publish\site\web.config"
# Belgeler klasörünü OneDrive eşitler.
$backups = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'DbBackup\myCar'

# IIS, web.config değişince çalışan uygulamayı kapatır ve yenisini başlatır.
function Set-SiteConfig([string]$content) {
    Set-Content "$config.new" $content -NoNewline
    Move-Item "$config.new" $config -Force
}

function New-SiteConfig([string]$folder) {
    # WebDAV kurulu bilgisayarda PUT ve DELETE isteklerini uygulamaya bırakmaz.
    # PassThrough olmazsa IIS, uygulamanın hata iletilerinin yerine kendi hata sayfasını koyar.
    @"
<?xml version="1.0" encoding="utf-8"?>
<!-- publish.ps1 üretir; elle değiştirme. -->
<configuration>
  <system.webServer>
    <modules>
      <remove name="WebDAVModule" />
    </modules>
    <handlers>
      <add name="myCar" path="*" verb="*" modules="httpPlatformHandler" resourceType="Unspecified" />
    </handlers>
    <httpPlatform processPath="$folder\MyCar.Api.exe" arguments="--urls http://127.0.0.1:%HTTP_PLATFORM_PORT%" startupTimeLimit="60"
        stdoutLogEnabled="true" stdoutLogFile="$publish\logs\app">
      <environmentVariables>
        <environmentVariable name="ASPNETCORE_CONTENTROOT" value="$folder" />
        <environmentVariable name="DataFolder" value="$publish\db" />
        <environmentVariable name="BackupFolder" value="$backups" />
        <environmentVariable name="AllowedHosts" value="arac.localhost" />
      </environmentVariables>
    </httpPlatform>
    <httpErrors existingResponse="PassThrough" />
  </system.webServer>
</configuration>
"@
}

function Wait-Version([string]$name) {
    foreach ($i in 1..60) {
        try {
            if ((Invoke-RestMethod "$url/version.txt" -TimeoutSec 5) -eq $name) {
                Invoke-RestMethod "$url/api/vehicles" -TimeoutSec 5 | Out-Null
                return $true
            }
        }
        catch { }
        Start-Sleep 1
    }
    $false
}

if (-not $Version) {
    Push-Location "$PSScriptRoot/web"
    try {
        # npm bu dosyayı kurulum bitince yazar; yoksa ya da eskiyse paketler yarım ya da güncel değildir.
        $installed = Get-Item node_modules/.package-lock.json -Force -ErrorAction Ignore
        if (-not $installed -or $installed.LastWriteTime -lt (Get-Item package-lock.json).LastWriteTime) { npm ci --no-audit --no-fund }
        npm run build
    }
    finally { Pop-Location }

    dotnet test "$PSScriptRoot/myCar.slnx" --configuration Release

    $Version = Get-Date -Format 'yyyy-MM-dd-HHmmss'
    dotnet publish "$PSScriptRoot/src/MyCar.Api" --configuration Release --output "$versions/$Version" -p:IsTransformWebConfigDisabled=true
    Set-Content "$versions/$Version/wwwroot/version.txt" $Version -NoNewline
}

$folder = (Resolve-Path "$versions/$Version").Path
New-Item -ItemType Directory -Force "$publish/site", "$publish/logs" | Out-Null
$previous = Get-Content $config -Raw -ErrorAction Ignore

New-Item -ItemType Directory -Force $backups | Out-Null
# Site IIS'in kendi kullanıcısıyla çalışır; kullanıcının klasörlerinden yalnız buna yazabilir.
icacls $backups /grant 'IIS APPPOOL\myCar:(OI)(CI)M' | Out-Null
if (Test-Path "$publish\db\mycar.db") {
    $backup = "$backups\mycar-backup-$(Get-Date -Format 'yyyy-MM-dd-HHmm').db"
    try {
        Invoke-WebRequest "$url/api/backup" -OutFile $backup -TimeoutSec 30
        Write-Host "Yedek alındı: $backup"
    }
    # Açılmayan siteyi düzeltmek için de publish edilir; bu yüzden publish durmaz.
    catch { Write-Warning "Publish öncesi yedek alınamadı: $_" }
}

Write-Host "Sürüm $Version açılıyor..."
$started = $false
try {
    Set-SiteConfig (New-SiteConfig $folder)
    $started = Wait-Version $Version
}
# Beklerken Ctrl+C'ye basılırsa da site açılmayan sürümde kalmaz.
finally { if (-not $started -and $previous) { Set-SiteConfig $previous } }

if (-not $started) {
    throw "Sürüm $Version açılmadı$(if ($previous) { ', site önceki sürüme döndü' }). Site kurulu değilse önce iis-setup.ps1 çalıştır. Uygulamanın günlüğü: $publish\logs"
}

Get-ChildItem $versions -Directory | Sort-Object Name -Descending | Select-Object -Skip 5 |
    Where-Object FullName -ne $folder | Remove-Item -Recurse -Force
Write-Host "Publish edildi: $url (sürüm $Version)"
