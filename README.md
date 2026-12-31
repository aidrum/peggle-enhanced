<p align="center">
  <img alt="Peggle Enhanced logo" src="./logo.png" width="350"/>
</p>

# Peggle Enhanced

By aidrum and TheAwesomeBlue

Peggle Enhanced is a Peggle iOS and Console decompilation ported to MonoGame, available for Windows, macOS, Linux, Android and iOS. It features the complete Peggle, Peggle Nights, Peggle Extreme and Peggle World of Warcraft adventures! It includes a version optimized for phones, a version for PC and a version for tablets.

As of 2.0, the game has been adapted to also be a modernized desktop Peggle experience. While the game is fully adapted for PC, you should still play the original version of the game first.

## How was this made?

Using [PlantsVsZombies.NET](https://github.com/Mewnojs/PlantsVsZombies.NET) by Mewnojs and [Bejeweled Plus](https://github.com/ariidesu/BejeweledPlus) by ariidesu as a base for the mobile SexyAppFramework being ported to MonoGame, the Objective C iOS code was decompiled with Ghidra, migrated to C# and fixed/expanded from there. This is a fully native port, there are no weird emulation layers here. Additionally, many animations were ported from the original PC versions of Peggle Nights, Peggle Extreme and Peggle WoW.

While it's vibecoded, it has been tested properly and all games should be completable. Please let us know if you encounter any bugs or inconsistencies.

## Why was this made?

This was originally made due to the original Android version of Peggle not working properly on modern devices, having weird audio issues or even not being installable on certain devices. This version has higher quality graphics, extra levels ported from other games and ultrawide display support.
Essentially, we wanted to make Peggle more accessible for modern mobile phones, which then evolved into making the ultimate Peggle version.

## Download

### Recommended versions for each platform

This table contains the best version for each platform. You can find every edition for every platform on the [Releases](../../releases) page.

| Platform | Edition | Link | Notes |
|---|---|---|---|
| **Android** | iPhone | [Download](../../releases/latest/download/Peggle-android.apk) | Android 6.0 or later. |
| **Android TV** | Console | [Download](../../releases/latest/download/PeggleConsole-android.apk) | Android 6.0 or later. Can also work for some tablets, though [HD](../../releases/latest/download/PeggleHD-android.apk) could be more comfortable there. **Not recommended for normal phones** |
| **iOS** | iPhone |[Download](../../releases/latest/download/Peggle-unsigned.ipa) | iOS 15 or later. Install with AltStore, SideStore, Sideloadly or TrollStore, or add the [AltStore / SideStore source](https://aidrum.github.io/peggle-enhanced/ios/) to get updates. |
| **iPadOS** | HD | [Download](../../releases/latest/download/PeggleHD-unsigned.ipa) | [Console edition](../../releases/download/2.0/PeggleConsole-unsigned.ipa) can also work well on iPads, especially ones that aren't 4:3.  |
| Windows (x64) | Console | [Download](../../releases/latest/download/PeggleConsole-windows-x64.zip) | Extract, then run `Peggle.exe`. |
| MacOS (Apple Silicon) | Console | [Download](../../releases/latest/download/PeggleConsole-macOS-osx-arm64.zip) | The first time, right-click the app and choose **Open**.  |
| MacOS (Intel) | Console | [Download](../../releases/latest/download/PeggleConsole-macOS-osx-x64.zip) | The first time, right-click the app and choose **Open**.  |
| Linux (x64, AppImage) | Console | [Download](../../releases/latest/download/PeggleConsole-x86_64.AppImage) | Make it executable, then run it.  |
| Linux (x64, .tar.gz) | Console | [Download](../../releases/latest/download/PeggleHD-linux-x64.tar.gz) | Extract, then run `Peggle`. |

- **iPhone** is the iPhone version, with widescreen and ultrawide support, best on phones.

- **Console** is the console version, with widescreen and ultrawide support, best on PCs and TVs.

- **HD** is the iPad version (4:3), best on some tablets.

The three editions are separate apps, so they can all be installed side by side. See [BUILDING.md](BUILDING.md) for more on installing each platform, and for building the game yourself.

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

  Definitely. Especially for bugs, but it might get a few new features here and there. I consider the project complete now, though.

- **Will any other PopCap Games get the same treatment?**

  [Bookworm](https://github.com/aidrum/bookworm-enhanced/) and [Bejeweled 2 iOS](https://github.com/aidrum/bejeweled-2-enhanced/) got it! Any other iOS PopCap games will probably not. The reason being that there's already great ways of playing nearly all of the PopCap games that ever received an iOS port on modern devices. You can find these on the "MORE GAMES" button in-game.
  
  Keep in mind that these two are made for mobile devices, especially Bejeweled 2, which will not be a comfortable experience on desktop.


- **What devices was this tested on?**

  - Redmi Note 13 Pro 5G (Android 13): Great performance. All adventures were beaten here with no issues.
  - Huawei MediaPad T3 10 (Android 7): Great performance, briefly tested in a few levels.
  - Samsung Galaxy J2 Prime (Android 6): Great performance, relatively long initial loading time but the game itself runs well. Briefly tested in a few levels.
  - Samsung Galaxy Tab S10 FE+ (Android 16): Great performance.
  - iPhone 17 (iOS 27.0.1): Great performance.
  - Asus TUF Gaming F15: Great performance (expected).

- **Does it support controllers?**

  Yes. In a level the left stick aims (hold LB/RB, L1/R1 on PlayStation, for slow aim), LT/RT or the D-pad nudge the aim, A fires, X fast-forwards, Y opens the replay menu, Select zooms and Start pauses. Stick aim speed can be changed in Extra Options. Any controller your device supports should work, and, in console edition, be detected for glyphs automatically.

- **Why do some textures look different from the original iOS version?**

  On the iPhone version, a small number of textures were modified or added to make them look better on ultrawide displays. These replacement textures were taken from the Peggle console version.

- **Dynamic music??**

  As of 2.0, Peggle Enhanced has dynamic music from the PC version of Peggle and Peggle Nights!

- **Was AI used to generate graphics or music?**

  Nope. AI was purely used for the game code. Graphical edits, app icon remakes and music additions were all done manually. This readme was written by hand too.

- **Why was AI used for the code?**

  We do not have the time or resources needed to do a full analysis of the iOS or console code manually. We playtested it for a while, even comparing it with real hardware to ensure the game was working right/accurately. (HD: iPad 3 - Original: iPhone 4S - Console: PS3)
