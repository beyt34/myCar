<#
.SYNOPSIS
http://arac.localhost sitesini bu bilgisayardaki IIS'te kurar ya da kaldırır.
.DESCRIPTION
Bir kez çalıştırılır, ardından uygulama publish.ps1 ile publish edilir. Yönetici yetkisi ister; yetki yoksa Windows onay penceresi çıkar.
Yeniden çalıştırmak siteyi baştan kurar. Kayıtlar ve publish edilmiş sürümler yerinde kalır.
.EXAMPLE
./iis-setup.ps1
.EXAMPLE
./iis-setup.ps1 -Remove
#>
param([switch]$Remove)
$ErrorActionPreference = 'Stop'

$name = 'myCar'
$hostName = 'arac.localhost'
$site = "C:\Publish\$name\site"
$log = "C:\Publish\$name\setup.log"
$appcmd = "$env:SystemRoot\System32\inetsrv\appcmd.exe"

$identity = New-Object Security.Principal.WindowsPrincipal ([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    # Klasör burada açılır ki sahibi yönetici değil, publish eden kullanıcı olsun.
    New-Item -ItemType Directory -Force $site | Out-Null
    $arguments = "-NoProfile -ExecutionPolicy RemoteSigned -File `"$PSCommandPath`""
    if ($Remove) { $arguments += ' -Remove' }
    $process = Start-Process powershell.exe -Verb RunAs -ArgumentList $arguments -Wait -PassThru
    if ($process.ExitCode) { throw "Tamamlanamadı. Ayrıntısı: $log" }
    Write-Host "Tamamlandı. Ayrıntısı: $log"
    return
}

function Invoke-Appcmd {
    & $appcmd @args | Out-Host
    if ($LASTEXITCODE) { throw "IIS ayarı yapılamadı: appcmd $args" }
}

New-Item -ItemType Directory -Force $site | Out-Null
Start-Transcript -Path $log -Force | Out-Null
try {
    if (-not (Test-Path $appcmd)) { throw 'Bu bilgisayarda IIS kurulu değil.' }

    if (& $appcmd list site /name:$name) { Invoke-Appcmd delete site $name }
    if (& $appcmd list apppool /name:$name) { Invoke-Appcmd delete apppool $name }
    if ($Remove) {
        Write-Host 'Site kaldırıldı. Kayıtlar ve publish edilmiş sürümler yerinde duruyor.'
        return
    }

    if (-not (& $appcmd list module /name:httpPlatformHandler)) {
        throw 'Microsoft HttpPlatformHandler modülü kurulu değil: https://www.iis.net/downloads/microsoft/httpplatformhandler'
    }

    # Boşta kalınca ya da belirli aralıklarla kapanmaz.
    Invoke-Appcmd add apppool /name:$name /managedRuntimeVersion: /enable32BitAppOnWin64:false /startMode:AlwaysRunning `
        /processModel.idleTimeout:00:00:00 /recycling.periodicRestart.time:00:00:00
    # Tarayıcı .localhost adreslerini kendisi bu bilgisayara çevirir; hosts dosyasına kayıt gerekmez.
    Invoke-Appcmd add site /name:$name /physicalPath:$site "/bindings:http/127.0.0.1:80:$hostName,http/[::1]:80:$hostName"
    # preloadEnabled: IIS açılınca uygulamayı ilk isteği beklemeden başlatır.
    Invoke-Appcmd set app "$name/" /applicationPool:$name /preloadEnabled:true
    # web.config'teki bu iki bölüme yalnız bu site için izin verir.
    foreach ($section in 'handlers', 'modules') {
        Invoke-Appcmd unlock config $name "/section:system.webServer/$section" /commit:apphost
    }
    Write-Host "Site hazır: http://$hostName"
}
catch {
    Write-Host "HATA: $_"
    exit 1
}
finally {
    Stop-Transcript | Out-Null
}
