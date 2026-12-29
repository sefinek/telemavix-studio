---
paths:
  - "Telemavix.Build/**"
  - ".github/**"
  - "CHANGELOG.md"
  - "Directory.Build.props"
  - "Telemavix.Core/Updates/**"
  - "Telemavix.Gui/Updates/**"
  - "Telemavix.Tests/Updates/**"
  - "**/AppPackage*.cs"
  - "**/ProjectFileAssociation*.cs"
---

# CI, releases, installer, Store

## CI and releases

- `build.yml` builds and tests, then (on a push or by hand, not on a pull request) starts the Gui with `--smoke-test` on Windows/Linux/macOS in the same job, so the solution is compiled once. FFmpeg comes from the `install-ffmpeg` action: Gyan's `full_build-shared` on Windows (`gyan-version` and `gyan-sha256` change together; the hash is the asset's `digest`), BtbN's `n9.1` on Linux (`btbn-build`), Homebrew on macOS. Bump them with `FFmpeg.AutoGen`'s major. Hardware decoding/encoders are not covered.
- `release.yml`: `build` (tests, packages), `verify` (runs the real win-x64 / linux-x64 / osx-arm64 package with `--smoke-test`), `publish` (the **draft** `v<Version>`, only after `verify`, the only job with `contents: write`). An unsigned osx-arm64 binary macOS refuses fails `verify` - that is the check working. Release is run by hand from `main`; the tag exists only once the draft is published.
- `CHANGELOG.md` (`## <Version>`) is the one place release notes are written: `release.yml` fails without that section (`Get-ReleaseNotes.ps1`) and puts it in the draft, `publish-winget.yml` into winget's `ReleaseNotes`.
- winget: `publish-winget.yml` runs when a release is published (or by hand with its tag), updates winget to the latest stable version, fills the templates in `Telemavix.Build/Winget`, checks them with `winget validate` and sends them with `wingetcreate submit` (pinned by SHA-256; secret `WINGET_TOKEN` in the `stores` environment, a classic token with `public_repo` and `workflow` - without `workflow` wingetcreate couldn't sync the winget-pkgs fork). Package texts are edited in the templates. `ProductCode` there is the .iss `AppGuid`. No `/UPDATE` in the installer switches (it starts the app) and no FFmpeg `PackageDependencies` (winget can't cap its major). Komac 2.17.2 couldn't read an Inno 7.1.1 installer.
- Release packages: `dotnet run --project Telemavix.Build` (`-- --help`). FFmpeg isn't bundled.
- Every package gets `THIRD-PARTY-NOTICES.txt` and `licenses/` from its own deps.json (`ThirdPartyNotices`); a new dependency whose package ships no license file needs its SPDX text in `Telemavix.Build/Licenses`, and something bundled under another license an entry in `Bundled`.
- The build's date comes from `BUILD_DATE`, written into Core's assembly metadata (a local build is stamped with the day only: a stamp changing on every build would recompile everything); the commit is the one the SDK appends to the informational version.

## Installer and updates

- `Telemavix.Build/Installer/Telemavix.iss`: `AppId` never changes; per-user install (`PrivilegesRequired=lowest`), `WizardStyle=classic dark` (keep). The Inno download in `release.yml` is pinned by SHA-256 - change URL and hash together.
- `Installer/dependencies/CodeDependencies.iss` is an unmodified copy from `DomGries/InnoDependencyInstaller` that Dependabot doesn't track. Refresh it before every release: it decides which .NET runtime the installer downloads, and an old copy installs one without the security fixes. Don't define `Dependency_Evergreen` (it skips the SHA-256 check).
- `[InstallDelete]` in the .iss removes the runtime files of the self-contained builds up to 0.6.x (`hostfxr.dll`, `coreclr.dll`, `System.*.dll` ...): a leftover `hostfxr.dll` makes the apphost look for the runtime in the app's folder, and no uninstaller knows those files after an update to 0.7.0. The package copies what it ships afterward, so don't drop the list without checking that such an install is gone.
- Must match: `AppGuid` in the .iss = `AppUpdates.InstallerGuid`; `AppUpdates.MutexName` = the .iss `AppMutexName`; `ProjectProgId` in the .iss = `ProjectFileAssociation.ProgId`, and the command line (`"exe" "%1"`). The `.ovproj` association is written by both the installer (kept across `/UPDATE`) and Settings.
- In-app update (`AppUpdates`) only for a copy installed by the setup (`CanUpdateInPlace`); the installer asset is checked against its SHA-256. A stable copy asks GitHub for `releases/latest`, a prerelease one for the whole list (`latest` never returns a prerelease, so a beta would never see the next beta). `UpdateChecks` is the one check, once at startup. Its dialog has no way to skip a version: Cancel asks again on the next start (don't add one).

## Microsoft Store

- `Telemavix.Build` packs the Windows self-contained folders into `Telemavix-<v>-store.msixupload` (x64 + arm64 bundle, unsigned - the Store signs it). It needs the Windows SDK and a version without a prerelease suffix or a fourth number, else it's skipped. It's never a release asset (unsigned, nobody can install it): `release.yml` keeps it as an unzipped artifact named like the file for 30 days (so a release run fails without it), and it's left out of `SHA256SUMS`.
- `Telemavix.Build/Store/AppxManifest.xml`: `Identity` and `PublisherDisplayName` are Partner Center's Product identity, never change them; the Store ID is in `AppPackage.StorePageUrl`. `resources.pri` indexes `Store/Assets` only.
- A `TELEMAVIX_MIN_VERSION` above the version live in the Store locks those users out until certification passes - don't set one.
