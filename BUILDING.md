# Building Peggle Enhanced

The native game comes in three editions:

- **HD**: Peggle Classic HD 2.0.6 (iPad, 1024x768). The default.
- **iPhone**: Peggle Classic 1.7.2 (iPhone 5, 1136x640 with the 960x640 art).
- **Console**: the XBLA/PS3 presentation with a PC-scale board and PC Nights pegs/bricks. It uses the same Peggle Enhanced gameplay and profiles, including Peggle, Nights, Nights DLC, Dual Shot, Web Demo, Extreme, WoW and custom levels. The separate Nights menus/mural, WoW and Extreme menu themes/loaders, and Peggle Party are deferred.

Pick one with `-p:PeggleEdition=HD`, `-p:PeggleEdition=iPhone` or `-p:PeggleEdition=Console` (or the edition argument of the scripts below). The editions can be installed side by side.

Build scripts live in `distribution/<platform>/` (`windows`, `android`, `ios`, `macos`, `linux`). In each folder, `build` builds iPhone, `build_hd` builds HD, and `build_console` builds Console. Windows uses `.bat`; the other platforms use `.sh` (Android also has `.bat` launchers). Run shell scripts with `bash`; they work from any directory. Only Windows has `build_debug.bat`, `build_hd_debug.bat` and `build_console_debug.bat`. All other edition scripts build Release. Shared version, native-library and release helpers stay at the distribution root.

## Downloads (GitHub Releases)

The `Build` workflow (`.github/workflows/build.yml`) builds every native platform for all three editions and publishes the packages in one GitHub release:

- Every push to `main`, and every manual run (Actions → **Build** → **Run workflow**), publishes a **pre-release** tagged and titled `<version>-prerelease+<n>`, e.g. `1.1-prerelease+17`, once every platform is built. Its notes are generated from the commits.
- Pushing a version tag (e.g. `1.2`, without a `v`, like the existing releases) publishes a full release. Set `<Version>` in `Directory.Build.props` to match before tagging: a tag build's app version is exactly `<Version>`. Each platform's files are added as soon as that platform is built, so Windows, Linux and Android are up before iOS and macOS. If the release doesn't exist yet, it's created with the tag as its title and marked as the latest release. If it already exists (e.g. you published it with your own notes, which creates the tag), only files are added: its title and notes stay as they are, apart from an invisible `<!-- peggle-build ... -->` line added to the end of the notes if it isn't there, which lists the release in the AltStore / SideStore source.
- If the tagged commit already has a pre-release (from its `main` build), the full release reuses that pre-release's files instead of building them again, which is much faster. If that `main` build is still running, the tag's run waits for it. The files only differ by the build number: their version is the pre-release's `<version>.<n>`.
- Automatic builds are never marked as the latest release. The latest release stays the last tagged one: it's what the in-game update checker compares its version with, and what the README's download links serve. The AltStore / SideStore source lists every build, pre-releases included.
- Pull requests only build; their files are under the run's **Artifacts** (kept for 14 days, each wrapped in a zip). Pushes to other branches don't start a build by themselves (macOS runners are scarce), so test a branch through its pull request or a manual run.

| Platform | Files |
|---|---|
| Windows | `PeggleHD-windows-x64.zip`, `Peggle-windows-x64.zip`, `PeggleConsole-windows-x64.zip` |
| macOS | `PeggleHD-macOS-osx-x64.zip` (Intel), `PeggleHD-macOS-osx-arm64.zip` (Apple Silicon), same for `Peggle` and `PeggleConsole` |
| Linux | `PeggleHD-x86_64.AppImage`, `PeggleHD-linux-x64.tar.gz`, same for `Peggle` and `PeggleConsole` |
| Android | `PeggleHD-android.apk`, `Peggle-android.apk`, `PeggleConsole-android.apk` |
| iOS / iPadOS | `PeggleHD-unsigned.ipa`, `Peggle-unsigned.ipa`, `PeggleConsole-unsigned.ipa` |

Console archives use the `PeggleConsole` prefix. The desktop executable inside is `Peggle.exe` on Windows and `Peggle` on Linux and macOS.

Tracker music needs MP3 and Vorbis sample decoders inside libopenmpt. The committed Android libraries include bundled minimp3 and stb_vorbis decoders; Linux, macOS and iOS builds use the same bundled decoders through `distribution/build_libopenmpt.sh`. Windows keeps the official library. To rebuild Android's libraries, set `ANDROID_NDK_HOME` to NDK r30 and run the helper for `android-arm`, `android-arm64` and `android-x64` (on Windows, use an MSYS2 shell with GNU make). Recipe stamps invalidate older builds. A missing decoder or failed tracker load switches to streamed music for the current session without changing the saved PC Music preference. See [tracker regression checks](distribution/tests/README.md).

Each automatic build's version is `<version>.<n>`: the `<Version>` in `Directory.Build.props` plus the build number `<n>` (the workflow's run number), e.g. `1.1.17` for build 17. A version tag's build is exactly `<Version>`. It's the iOS `CFBundleShortVersionString`, the Android `versionName` and the macOS app version, and `<n>` alone is the Android `versionCode` and iOS `CFBundleVersion`. So every build installs as an update, and AltStore / SideStore offer it as one.

## Android (experimental)

Install the signed APK. If you build it yourself, use `<package>-Signed.apk` (e.g. `com.aidrum.peggle.hd-Signed.apk`), not the unsigned `<package>.apk` next to it, which Android refuses to install. Saves are kept in `Android/data/<package>/files`.

```sh
dotnet build Peggle.Android -c Release -p:PeggleEdition=HD
```

On Windows, use `distribution/android/build_hd.bat` for HD, `build.bat` for iPhone or `build_console.bat` for Console. On Linux and macOS, use the corresponding `.sh` scripts in the same folder.

The scripts give the APK the versionCode of the latest GitHub release (read with `gh`), so it installs over that release. Set `PEGGLE_RELEASE=<tag>` to match another release, or pass `-p:ApplicationVersion=<n>` to choose the number yourself. Offline, they use the last number they fetched (saved in `distribution/out/`), or the csproj's if they never fetched one. Plain `dotnet build` always uses the csproj's.

### Signing key for CI builds

Without a key of your own, each CI build is signed with a new throwaway debug key, so it won't install over the previous build. Uninstalling first deletes the saves. To sign every build with the same key, make a keystore once and add it as repository secrets. Any machine with Java works, including Termux (`pkg install openjdk-21 gh`):

```sh
keytool -genkeypair -keystore peggle.keystore -alias peggle \
  -keyalg RSA -keysize 2048 -validity 10000 -storetype PKCS12

gh auth login
gh secret set ANDROID_KEYSTORE_BASE64 -R <owner>/peggle-enhanced < <(base64 -w0 peggle.keystore)
gh secret set ANDROID_KEY_ALIAS -R <owner>/peggle-enhanced -b peggle
gh secret set ANDROID_KEYSTORE_PASSWORD -R <owner>/peggle-enhanced
```

You can also add the secrets in the browser under Settings → Secrets and variables → Actions. `ANDROID_KEY_PASSWORD` is only needed if the key's password differs from the keystore's. Keep a backup of the keystore and its password: builds signed with a different key can't be installed over the existing app.

An app signed with another key (for example an official release) has to be uninstalled before yours will install. Back up `Android/data/<package>/files` first to keep your progress.

## iOS / iPadOS (experimental)

The workflow builds unsigned `.ipa` files that need iOS 15 or later. Install one with a tool that signs apps when it installs them: Sideloadly or AltStore/SideStore (with a free Apple ID), or TrollStore.

### AltStore / SideStore source

Each `main` build also updates an AltStore / SideStore source on GitHub Pages, at `https://<owner>.github.io/peggle-enhanced/ios/`. The page has **Add to AltStore** / **Add to SideStore** buttons. Once the source is added, all editions can be installed from it, and new builds show up as updates. The source itself is `https://<owner>.github.io/peggle-enhanced/ios/apps.json`. It lists the IPAs of the last 15 releases and is generated by `distribution/altstore/make_source.py`.

To turn it on once: Settings → Pages → Source: **GitHub Actions**. Until then, the workflow's pages job only shows a warning. Saves are kept in the app's Documents folder, which you can open in the Files app (On My iPhone/iPad → Peggle).

To build it on a Mac (needs Xcode 26 or later and `dotnet workload install ios`):

```sh
bash distribution/ios/build_hd.sh
```

This builds `PeggleClassic.app` under `Peggle.iOS/bin/` and packages `distribution/out/PeggleHD-unsigned.ipa`. Use `build_console.sh` for the Console IPA.

## macOS (experimental)

`.app` bundles for Intel (`osx-x64`) and Apple Silicon (`osx-arm64`). They are only ad-hoc signed, so the first time you open one, right-click it and choose **Open**, or run `xattr -dr com.apple.quarantine "Peggle HD.app"`. Saves are kept in `~/Library/Application Support/Peggle Enhanced/`.

```sh
# rid osx-x64|osx-arm64 -> distribution/out/
bash distribution/macos/build_hd.sh osx-x64
```

The script works on any OS. On macOS it also signs the app and zips it.

## Linux (experimental)

x64 builds as an AppImage (make it executable and run it) and as a `.tar.gz` (extract it and run `PeggleHD` or `Peggle`). Saves are kept in `~/.local/share/Peggle Enhanced/`.

```sh
# .tar.gz, plus an AppImage if appimagetool is installed (or APPIMAGETOOL points to it)
bash distribution/linux/build_hd.sh
```

## Windows

The release zips are NativeAOT builds: extract one and run `PeggleHD.exe` or `Peggle.exe`. Saves are kept next to the executable. To build HD or Console yourself:

```bat
distribution\windows\build_hd.bat
distribution\windows\publish_hd.bat
distribution\windows\build_console_debug.bat
distribution\windows\publish_console.bat
```

`build_*` makes a regular build. `publish_*` makes a NativeAOT build, which needs Visual Studio with "Desktop development with C++". `build.bat` and `publish.bat` build the iPhone edition.
