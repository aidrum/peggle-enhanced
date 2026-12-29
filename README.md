<p align="center">
  <img alt="Peggle Enhanced logo" src="./logo.png" width="350"/>
</p>

# Peggle Enhanced

By aidrum and TheAwesomeBlue

Peggle Enhanced is a Peggle iOS decompilation ported to MonoGame, available for Windows, macOS, Linux, Android and iOS. It features the complete Peggle, Peggle Nights, Peggle Extreme and Peggle World of Warcraft adventures! It includes both the original version adapted for ultrawide and the HD version for tablets.

While PC builds are offered, this project is mostly intended for Android/iOS phones and tablets. You're still recommended to play the original version of each game on PC, as this version is optimized for mobile.

## How was this made?

Using [PlantsVsZombies.NET](https://github.com/Mewnojs/PlantsVsZombies.NET) by Mewnojs and [Bejeweled Plus](https://github.com/ariidesu/BejeweledPlus) by ariidesu as a base for the mobile SexyAppFramework being ported to MonoGame, the Objective C iOS code was decompiled with Ghidra, migrated to C# and fixed/expanded from there. This is a fully native port, there are no weird emulation layers here. Additionally, many animations were ported from the original PC versions of Peggle Nights, Peggle Extreme and Peggle WoW.

While it was vibecoded, it has been tested properly and all games should be completable. Please let us know if you encounter any bugs or inconsistencies. Keep in mind that a few differences from the PC version may have been carried over from the original Peggle mobile version and are working as intended, but feel free to report them anyways if you think they're important.

## Why was this made?

This was made due to the original Android version of Peggle not working properly on modern devices, having weird audio issues or even not being installable on certain devices. This version has higher quality graphics, extra levels ported from other games and ultrawide display support (non-HD only).
Essentially, we wanted to make Peggle more accessible for modern mobile phones.

Additionally, TheAwesomeBlue simply had a strange thought for a while now: It has to be possible to decompile Peggle's iOS version using the Plants vs. Zombies Windows Phone version as a base. Turns out, he was correct!

## Download

The latest release for each platform. Newer automatic builds are on the [Releases](../../releases) page as pre-releases.

| Platform | Peggle HD | Peggle | Notes |
|---|---|---|---|
| Android | [Download](../../releases/latest/download/PeggleHD-android.apk) | ⭐[Download](../../releases/latest/download/Peggle-android.apk) | Android 6.0 or later. |
| iOS / iPadOS | [Download](../../releases/latest/download/PeggleHD-unsigned.ipa) | ⭐[Download](../../releases/latest/download/Peggle-unsigned.ipa) | iOS 15 or later. Install with AltStore, SideStore, Sideloadly or TrollStore, or add the [AltStore / SideStore source](https://aidrum.github.io/peggle-enhanced/ios/) to get updates. |
| Windows (x64) | [Download](../../releases/latest/download/PeggleHD-windows-x64.zip) | [Download](../../releases/latest/download/Peggle-windows-x64.zip) | Extract, then run `PeggleHD.exe` / `Peggle.exe`. |
| macOS (Apple Silicon) | [Download](../../releases/latest/download/PeggleHD-macOS-osx-arm64.zip) | [Download](../../releases/latest/download/Peggle-macOS-osx-arm64.zip) | The first time, right-click the app and choose **Open**. |
| macOS (Intel) | [Download](../../releases/latest/download/PeggleHD-macOS-osx-x64.zip) | [Download](../../releases/latest/download/Peggle-macOS-osx-x64.zip) | The first time, right-click the app and choose **Open**. |
| Linux (x64, AppImage) | [Download](../../releases/latest/download/PeggleHD-x86_64.AppImage) | [Download](../../releases/latest/download/Peggle-x86_64.AppImage) | Make it executable, then run it. |
| Linux (x64, .tar.gz) | [Download](../../releases/latest/download/PeggleHD-linux-x64.tar.gz) | [Download](../../releases/latest/download/Peggle-linux-x64.tar.gz) | Extract, then run `PeggleHD` / `Peggle`. |


- **Peggle HD** is the iPad version (4:3), best on tablets and PCs.
- **Peggle** is the iPhone version, with widescreen and ultrawide support, best on phones.

The two editions are separate apps, so both can be installed side by side. See [BUILDING.md](BUILDING.md) for more on installing each platform, and for building the game yourself.

## Custom Level Packs

Peggle Enhanced supports Nights custom level packs! To install them, place the .pak files in the respective folder depending on your platform:

| Platform | Location |
|---|---|
| Android | ``Android/media/com.aidrum.peggle/levelpacks`` |
| iOS / iPadOS | ``Documents/levelpacks`` under On My iPhone -> Peggle (accessible from the Files app) |
| Windows (x64) | ``/levelpacks`` next to the exe |
| macOS (Apple Silicon) | ``~/Library/Application Support/Peggle Enhanced/levelpacks`` |
| Linux | ``~/.local/share/Peggle Enhanced/levelpacks`` or ``levelpacks`` next to the executable |

## FAQ

- **Will this get any more updates?**

  If we think of cool stuff to add, likely. If we have to fix bugs, definitely.

- **Will any other PopCap Games get the same treatment?**

  [Bookworm got it!](https://github.com/aidrum/bookworm-enhanced/) Any other iOS PopCap games will probably not. The reason being that there's already great ways of playing nearly all of the PopCap games that ever received an iOS port on modern devices. You can find these on the "MORE GAMES" button in-game.

- **What devices are supported?**

  Any Android device with an armv7, arm64 or x64 processor running Android 6.0 or later.

- **What devices was this tested on?**

  - Redmi Note 13 Pro 5G (Android 13): Great performance. All adventures were beaten here with no issues.
  - Huawei MediaPad T3 10 (Android 7): Great performance, briefly tested in a few levels.
  - Samsung Galaxy J2 Prime (Android 6): Great performance, relatively long initial loading time but the game itself runs well. Briefly tested in a few levels.
  - Samsung Galaxy Tab S10 FE+ (Android 16): Great performance.
  - iPhone 17 (iOS 27.0.1): Great performance.
  - Asus TUF Gaming F15: Great performance (expected).

- **Does it support controllers?**

  Yes. In a level the left stick aims (hold LB/RB, L1/R1 on PlayStation, for slow aim), LT/RT or the D-pad nudge the aim, A fires, X fast-forwards, Y zooms and Start pauses. In menus the left stick moves a pointer, A clicks and B goes back. Stick aim speed can be changed in Extra Options. Any controller your device supports should work; on iPhone, iPad and Mac that means Xbox, PlayStation, Switch Pro or MFi controllers.

- **Why do some textures look different from the original iOS version?**

  On the non-HD version, a small number of textures were modified or added to make them look better on ultrawide displays. These replacement textures were taken from the Peggle console version.

- **Dynamic music??**

  Maybe in the future, but unlikely. If it does get added, it will be a setting due to performance concerns on lower end devices.

- **Was AI used to generate graphics or music?**

  Nope. AI was purely used for the game code. Graphical edits, app icon remakes and music additions were all done manually. This readme was written by hand too.

- **Why was AI used for the code?**

  We do not have the time or resources needed to do a full analysis of the iOS code manually. We playtested it for a while, even comparing it with real hardware to ensure the game was working right/accurately. (HD: iPad 3 - Original: iPhone 4S)
