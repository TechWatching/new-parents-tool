# Little Sips for Android

Native .NET MAUI Android client for the Little Sips bottle-feed and growth
tracker. Data is stored locally in SQLite by default. Optional Supabase sync
uses the same tables, accounts, RLS policies, record IDs, timestamps, and
tombstones as the web client.

## Requirements

- .NET SDK 10.0.103 or a compatible later patch
- .NET MAUI Android workload
- Microsoft OpenJDK 21
- Android SDK API 36 and build tools
- Android emulator or physical device

```powershell
dotnet workload install maui-android
dotnet build src\LittleSips\LittleSips.csproj `
  -t:InstallAndroidDependencies `
  -f net10.0-android `
  -p:AndroidSdkDirectory=C:\android-sdk `
  -p:JavaSdkDirectory=C:\jdk `
  -p:AcceptAndroidSdkLicenses=True
```

## Cloud sync

Copy `src\LittleSips\Resources\Raw\supabase.json` to
`src\LittleSips\Resources\Raw\appsettings.local.json` and set the existing
Supabase project URL and publishable key. The local file is ignored by Git.
Never use the service-role key.

Add `littlesips://auth-callback` to the Supabase Authentication redirect allow
list. Email magic links open the Android app through its registered custom URI
scheme. The callback uses PKCE so intercepted or unsolicited links cannot
create a session. The app stores the one-time verifier and session tokens in
Android secure storage.

## Build and test

```powershell
dotnet test tests\LittleSips.Core.Tests\LittleSips.Core.Tests.csproj
dotnet build src\LittleSips\LittleSips.csproj -f net10.0-android
```

Set `JAVA_HOME` and `ANDROID_HOME` when they are not discoverable automatically.

The Appium smoke test runs when `APPIUM_SERVER_URL` and `LITTLE_SIPS_APK` are
set:

```powershell
$env:APPIUM_SERVER_URL = "http://127.0.0.1:4723/"
$env:LITTLE_SIPS_APK = "src\LittleSips\bin\Debug\net10.0-android\app.techwatching.littlesips-Signed.apk"
dotnet test tests\LittleSips.Android.UiTests\LittleSips.Android.UiTests.csproj
```

## Release

Keep the keystore outside the repository and back it up securely.

```powershell
# Google Play app bundle
dotnet publish src\LittleSips\LittleSips.csproj -f net10.0-android -c Release `
  -p:AndroidPackageFormat=aab `
  -p:AndroidKeyStore=true `
  -p:AndroidSigningKeyStore=C:\secure\little-sips.keystore `
  -p:AndroidSigningKeyAlias=little-sips `
  -p:AndroidSigningKeyPass=env:ANDROID_KEY_PASSWORD `
  -p:AndroidSigningStorePass=env:ANDROID_KEYSTORE_PASSWORD

# Sideloadable APK
dotnet publish src\LittleSips\LittleSips.csproj -f net10.0-android -c Release `
  -p:AndroidPackageFormat=apk `
  -p:AndroidKeyStore=true `
  -p:AndroidSigningKeyStore=C:\secure\little-sips.keystore `
  -p:AndroidSigningKeyAlias=little-sips `
  -p:AndroidSigningKeyPass=env:ANDROID_KEY_PASSWORD `
  -p:AndroidSigningStorePass=env:ANDROID_KEYSTORE_PASSWORD
```

Use the AAB for Google Play internal testing and production. Use the signed APK
only for controlled direct distribution.
