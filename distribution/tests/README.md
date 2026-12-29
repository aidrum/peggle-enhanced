# Tracker music regression checks

From the repository root, run the managed failure/fallback tests and native rendering tests:

```sh
dotnet run --project distribution/tests/TrackerTests -c Release -- natives/libopenmpt/win-x64/libopenmpt.dll .
```

Use `natives/libopenmpt/linux-x64/libopenmpt.so` on Linux or `natives/libopenmpt/osx-x64/libopenmpt.dylib` on Intel macOS. Apple Silicon uses `osx-arm64`. The last argument is the repository root. Omitting both arguments runs only the failure/fallback tests. Add `-p:PeggleEdition=Console` or `-p:PeggleEdition=iPhone` to test the other game editions.

The test renders every Deluxe intensity section, menu and victory song, and the six intensity sections of all ten Nights modules. Each render must contain finite, non-silent samples. It also verifies invalid-module handling, pending/failed background loads, synchronous playback errors and the game's switch to streamed music without changing the saved PC Music preference.

For Android, boot an x86-64 emulator, install NDK r30 and put `adb` in PATH, then run:

```sh
ANDROID_NDK_HOME=/path/to/android-ndk-r30 bash distribution/tests/android_tracker.sh
```

This links the standalone C rendering test to the committed Android library, pushes that library and the actual music to the emulator, and checks the same 122 song/intensity positions. `ANDROID_SERIAL` selects a device when several are connected.

Run the managed/native rendering tests locally on Windows, Linux and macOS. `verify_native.py` checks both codec features in every Android ABI and in cross-compiled Apple Silicon and static iOS libraries. Actual Apple Silicon/iOS device playback still requires those devices. These checks are manual and do not run in CI.
