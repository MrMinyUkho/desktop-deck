param([switch]$VerifyOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$jdk = (Get-ChildItem "$root\.tools\java" -Directory | Select-Object -First 1).FullName
$bt = (Get-ChildItem "$root\.tools\android-sdk\build-tools" -Directory | Select-Object -First 1).FullName
$platform = (Get-ChildItem "$root\.tools\android-sdk\platforms" -Directory | Select-Object -First 1).FullName
if (!$jdk -or !$bt -or !$platform) { throw 'Missing isolated Android toolchain; see docs/BUILD.md' }
$env:JAVA_HOME = $jdk
function Run([string]$exe, [string[]]$arguments) {
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "$exe exited $LASTEXITCODE" }
}
New-Item -ItemType Directory -Force android/build/classes,android/build/generated,android/build/dex,.keys,dist | Out-Null
if (!$VerifyOnly) {
    Run "$bt\aapt.exe" @('package','-f','-m','-J','android/build/generated','-M','android/AndroidManifest.xml','-S','android/res','-I',"$platform\android.jar",'-F','android/build/resources.apk')
    $sources = @(Get-ChildItem android/src,android/build/generated -Recurse -Filter '*.java' | ForEach-Object { $_.FullName })
    Run "$jdk\bin\javac.exe" (@('-encoding','UTF-8','-source','8','-target','8','-bootclasspath',"$platform\android.jar",'-d','android/build/classes') + $sources)
    Run "$jdk\bin\jar.exe" @('cf','android/build/classes.jar','-C','android/build/classes','.')
    Run "$jdk\bin\java.exe" @('-cp',"$bt\lib\d8.jar",'com.android.tools.r8.D8','--min-api','19','--lib',"$platform\android.jar",'--output','android/build/dex','android/build/classes.jar')
    Copy-Item android/build/resources.apk android/build/unsigned.apk -Force
    Push-Location android/build/dex
    try { Run "$bt\aapt.exe" @('add','../unsigned.apk','classes.dex') } finally { Pop-Location }
    Run "$bt\zipalign.exe" @('-f','4','android/build/unsigned.apk','android/build/aligned.apk')
    if (!(Test-Path '.keys/transport-test.jks')) {
        Run "$jdk\bin\keytool.exe" @('-genkeypair','-keystore','.keys/transport-test.jks','-storepass','android','-keypass','android','-alias','transport-test','-keyalg','RSA','-keysize','2048','-validity','3650','-dname','CN=Desktop Deck Transport Test','-storetype','JKS')
    }
    Run "$jdk\bin\java.exe" @('-jar',"$bt\lib\apksigner.jar",'sign','--ks','.keys/transport-test.jks','--ks-pass','pass:android','--key-pass','pass:android','--v1-signing-enabled','true','--v2-signing-enabled','true','--out','dist/DesktopDeck.TransportTest.apk','android/build/aligned.apk')
}
Run "$jdk\bin\java.exe" @('-jar',"$bt\lib\apksigner.jar",'verify','--verbose','--min-sdk-version','19','dist/DesktopDeck.TransportTest.apk')
Run "$bt\aapt.exe" @('dump','badging','dist/DesktopDeck.TransportTest.apk')
Copy-Item 'dist/DesktopDeck.TransportTest.apk' 'dist/DesktopDeck.apk' -Force
