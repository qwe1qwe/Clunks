<#
  Clunks – feste Signatur-Zertifikate erzeugen und als GitHub-Secrets hinterlegen.
  Läuft lokal auf deinem PC. Passwörter und Schlüssel verlassen den Rechner nur Richtung GitHub-Secrets
  und landen NICHT im Repository (Ordner .secrets ist in .gitignore).

  Voraussetzungen: GitHub CLI (gh) angemeldet, Unity Hub mit Android-Modul (für keytool), Repo bereits erstellt.
  Aufruf im Projektordner:   powershell -ExecutionPolicy Bypass -File tools\setup-secrets.ps1
#>
param(
    [string]$Publisher = "JulianStadler.IT",
    [string]$Country = "DE",
    [switch]$SkipUnity,
    [switch]$SkipAndroid,
    [switch]$SkipWindows
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root ".secrets"
New-Item -ItemType Directory -Force $out | Out-Null

function Plain([Security.SecureString]$s) { [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($s)) }
function SetSecret([string]$name, [string]$value) {
    $value | gh secret set $name --repo (gh repo view --json nameWithOwner -q .nameWithOwner)
    Write-Host "  Secret $name gesetzt." -ForegroundColor Green
}

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw "GitHub CLI 'gh' nicht gefunden (winget install GitHub.cli)." }
Push-Location $root
try {
    gh repo view --json nameWithOwner -q .nameWithOwner | Out-Null

    # ---------- Unity-Lizenz ----------
    if (-not $SkipUnity) {
        Write-Host "`n== Unity-Lizenz ==" -ForegroundColor Cyan
        # Neuere Unity-Hub-Versionen legen Personal-Lizenzen als XML im Benutzerprofil ab statt als .ulf
        $candidates = @(
            "C:\ProgramData\Unity\Unity_lic.ulf",
            (Join-Path $env:LOCALAPPDATA "Unity\licenses\UnityEntitlementLicense.xml")
        )
        $lic = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
        if (-not $lic) {
            Write-Host "  Keine Lizenzdatei gefunden. Gesucht in:" -ForegroundColor Yellow
            $candidates | ForEach-Object { Write-Host "    $_" }
            Write-Host "  Unity Hub > Einstellungen (Zahnrad) > Lizenzen > Hinzufügen > 'Kostenlose Personal-Lizenz holen', danach Script erneut starten." -ForegroundColor Yellow
            Write-Host "  (Mit -SkipUnity kannst du die übrigen Secrets trotzdem schon setzen.)"
            throw "Unity-Lizenz fehlt."
        }
        Write-Host "  Lizenzdatei: $lic"
        if ($lic -like "*.xml") { Write-Host "  Hinweis: XML-Lizenz (neues Format). Wird sie im Build abgelehnt, zuerst im Unity Hub 'Kostenlose Personal-Lizenz holen' ausführen, dann entsteht meist die .ulf-Datei." -ForegroundColor Yellow }
        SetSecret "UNITY_LICENSE" (Get-Content $lic -Raw)
        $mail = Read-Host "Unity-Konto E-Mail"
        SetSecret "UNITY_EMAIL" $mail
        $pw = Plain (Read-Host "Unity-Konto Passwort" -AsSecureString)
        SetSecret "UNITY_PASSWORD" $pw
    }

    # ---------- Android-Keystore (fest, 27 Jahre gültig) ----------
    if (-not $SkipAndroid) {
        Write-Host "`n== Android-Keystore ==" -ForegroundColor Cyan
        $ks = Join-Path $out "clunks.keystore"
        $keytool = Get-ChildItem "C:\Program Files\Unity\Hub\Editor\*\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($keytool) { $keytool = $keytool.FullName } else { $keytool = (Get-Command keytool -ErrorAction Stop).Source }
        $exists = Test-Path $ks
        $prompt = if ($exists) { "Passwort des VORHANDENEN Keystores" } else { "Neues Keystore-Passwort (min. 6 Zeichen, GUT MERKEN)" }
        $ksPass = Plain (Read-Host $prompt -AsSecureString)
        if ($ksPass.Length -lt 6) { throw "Passwort zu kurz." }
        if ($exists) {
            # Passwort prüfen, damit nie ein falsches Secret gesetzt wird
            & $keytool -list -keystore $ks -storepass $ksPass -alias clunks *> $null
            if ($LASTEXITCODE -ne 0) { throw "Falsches Keystore-Passwort – es wurde nichts geändert." }
            Write-Host "  Passwort korrekt."
        }
        if (-not $exists) {
            & $keytool -genkeypair -v -keystore $ks -alias clunks -keyalg RSA -keysize 4096 -validity 10000 `
                -storepass $ksPass -keypass $ksPass -dname "CN=$Publisher, O=$Publisher, C=$Country"
        } else { Write-Host "  Vorhandener Keystore wird verwendet: $ks" }
        SetSecret "ANDROID_KEYSTORE_BASE64" ([Convert]::ToBase64String([IO.File]::ReadAllBytes($ks)))
        SetSecret "ANDROID_KEYSTORE_PASS" $ksPass
        SetSecret "ANDROID_KEYALIAS_NAME" "clunks"
        SetSecret "ANDROID_KEYALIAS_PASS" $ksPass
    }

    # ---------- Windows-Code-Signing-Zertifikat (selbst signiert, 10 Jahre) ----------
    if (-not $SkipWindows) {
        Write-Host "`n== Windows-Code-Signing ==" -ForegroundColor Cyan
        $pfx = Join-Path $out "clunks-codesign.pfx"
        $cer = Join-Path $out "clunks-codesign.cer"
        $pfxExists = Test-Path $pfx
        $pfxPrompt = if ($pfxExists) { "Passwort des VORHANDENEN Windows-Zertifikats" } else { "Neues Passwort für das Windows-Zertifikat" }
        $pfxPass = Plain (Read-Host $pfxPrompt -AsSecureString)
        if ($pfxExists) {
            try { $null = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($pfx, $pfxPass) }
            catch { throw "Falsches Zertifikats-Passwort – es wurde nichts geändert." }
            Write-Host "  Passwort korrekt."
        }
        if (-not $pfxExists) {
            $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=$Publisher, O=$Publisher, C=$Country" `
                -KeyAlgorithm RSA -KeyLength 4096 -HashAlgorithm SHA256 -KeyExportPolicy Exportable `
                -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(10)
            Export-PfxCertificate -Cert $cert -FilePath $pfx -Password (ConvertTo-SecureString $pfxPass -AsPlainText -Force) | Out-Null
            Export-Certificate -Cert $cert -FilePath $cer | Out-Null
            Write-Host "  Öffentliches Zertifikat (zum Weitergeben): $cer"
        } else { Write-Host "  Vorhandenes Zertifikat wird verwendet: $pfx" }
        SetSecret "WINDOWS_PFX_BASE64" ([Convert]::ToBase64String([IO.File]::ReadAllBytes($pfx)))
        SetSecret "WINDOWS_PFX_PASSWORD" $pfxPass
    }

    Write-Host "`nFertig. Sichere den Ordner .secrets (z. B. im Passwortmanager) – ohne Keystore keine App-Updates!" -ForegroundColor Yellow
    Write-Host "Optional: GPG_PRIVATE_KEY/GPG_PASSPHRASE (signierte Prüfsummen) und Apple-Secrets – siehe README."
}
finally { Pop-Location }
