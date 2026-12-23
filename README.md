<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/islet-lockup-on-dark.svg">
    <img src="docs/islet-lockup.svg" alt="Islet" width="320">
  </picture>
</p>

<h3 align="center">A little island at the top of your Windows screen</h3>

<p align="center">
  Small when you're busy. There when you look up.
</p>

<p align="center">
  <a href="https://github.com/cloversdew/islet/releases/latest/download/Islet.exe"><b>Download for Windows</b></a> ·
  <a href="https://islet.tsundere.vip">Website</a> ·
  <a href="https://islet.tsundere.vip/changelog">What's new</a> ·
  <a href="https://islet.tsundere.vip/help">Help</a>
</p>

<p align="center">
  <img src="docs/midnight.png" alt="Islet open on the Playing tab, showing a song, its cover art and the play controls" width="820">
</p>

---

## ✦ What Islet is

Islet is a quiet notch for the Windows desktop. Hover and it grows. Click and it springs open into your music, your calendar and the weather. Look away and it tucks itself back in.

It never asks for your attention. It waits until you give it.

This repository is the app itself. The website, where you can try the island in your browser first, lives at [islet.tsundere.vip](https://islet.tsundere.vip).

## ✦ Get it

1. Download [`Islet.exe`](https://github.com/cloversdew/islet/releases/latest/download/Islet.exe) from the latest release. It is one file of about 180 MB, because everything it needs is packed inside.
2. Put it anywhere you like and open it. There is nothing to install.
3. The first time, Windows may say it "protected your PC". That happens with apps from small independent makers. Choose **More info**, then **Run anyway**.

Islet lives in the system tray, next to the clock. Click its icon for Settings. Right-click the icon, or the island itself, to hide the island or quit. **Ctrl + Alt + F10** hides it and brings it back from any app; you can change or turn off that shortcut in Settings.

To remove it, turn off **Start with Windows** in Settings, quit Islet and delete the file. Your settings are in `%APPDATA%\Islet` if you want those gone too.

## ✦ One app, three styles

Pick a style in Settings and Islet changes shape, not just colour.

### Dynamic

The black island, with tabs for what's playing, the calendar and the weather. It is the picture at the top of this page.

### Hyprland

A bar at the top-centre that opens into a dashboard of tiles: your profile, the clock, a calendar, now playing, weather, system meters and a focus timer. It is named after Hyprland, the Linux window manager whose top-bar setups it borrows its look from; Islet has no connection to that project.

<p align="center">
  <img src="docs/hypr.png" alt="The Hyprland dashboard: tiles for profile, clock, calendar, now playing, weather, system and focus timer" width="820">
</p>

### Eclipse

A slim bar of pills across the whole top of the screen: now playing, the clock, network speed, weather, processor and memory, volume. Click a pill and a card drops down with the player, calendar, weather, system readouts or timer. Windows you maximise stop just below the bar, and you can turn that off.

<p align="center">
  <img src="docs/eclipse.png" alt="The Eclipse bar with its player card open, showing sound bars and play controls" width="820">
</p>

You can try all three in your browser on the [features page](https://islet.tsundere.vip/features#styles).

## ✦ What lives on the island

**Your music.** The real title, artist and cover art from whatever is playing, with play, pause and skip right there. It works with anything Windows knows is playing: Spotify, a browser tab, most players.

**Sound you can see.** Bars that move to the sound actually coming out of your PC, at any volume.

**Today.** The date at a glance, beside a month you can flip through. Weeks start on the day your region uses.

**The sky outside.** Current conditions and the days ahead, from [Open-Meteo](https://open-meteo.com). Type a city, ZIP or postal code once. No account, no key.

**Focus.** A countdown for 25 quiet minutes, or anything from 5 to 90. In Hyprland and Eclipse.

**Your machine.** Processor and memory use in Hyprland and Eclipse. Eclipse adds network speed and a volume pill: scroll on it to change the volume, click it to mute.

## ✦ Yours to colour

Every style has its own set of colours, and you can change each one with a picker or a hex code: background, tiles, text, accent, sound bars and more. Changes show on the island while you drag.

Six ready-made palettes come with it: Mocha, Nord, Gruvbox, Rosé, Tokyo and Paper. **Default** puts a style back the way it shipped.

<p align="center">
  <img src="docs/palettes.png" alt="The Eclipse player card in six different colour palettes" width="820">
</p>

## ✦ Glass

Turn on **Glass** and the island stops being a solid block: its body goes see-through and whatever is behind it shows through, softly blurred. It works in all three styles and with any palette, since it is your own colours that turn to glass.

A slider sets how much colour the glass keeps, from barely tinted to nearly solid. Text, icons and the sound bars stay fully solid, so everything is as easy to read as before.

In Hyprland the tiles turn into frosted panels of their own, each with a thin light edge, so the dashboard keeps its shape however busy the screen behind it is.

The blur is Windows' own, so it keeps up with video and moving windows at no extra cost to Islet. A thin rim along the island's edge is left unblurred, and when a fullscreen rule has the island faded the blur steps aside with it.

## ✦ Out of your way

**In games and fullscreen apps.** When a game or a fullscreen video is in front on the island's screen, Islet steps back by itself. You pick how:

| Choice | What the island does |
|---|---|
| Stay | Nothing changes |
| Fade | Turns see-through, as much as you set with a slider, and lets every click pass through it. This is the default |
| Tuck away | Slides off the top of the screen. Point at the top edge above it and it comes back down |
| Hide | Gone until you leave the game |

While it is tucked away or hidden, Islet also stops drawing the sound bars and reading the clock and processor, to leave the PC to the game.

**Where it sits.** Left, centre or right along the top edge for Dynamic and Hyprland, and on whichever screen you like. With two screens you can park it on the one you don't play on.

**One shortcut.** Ctrl + Alt + F10 hides the island or brings it back. While a game has it faded, tucked or hidden, the same shortcut calls it back at full strength, and sends it away again. This matters in shooters, where the mouse is locked to the game and can't reach the top edge.

This works with games running in a borderless or windowed-fullscreen mode. In exclusive fullscreen, Windows doesn't draw other windows over the game at all, so there is nothing to step back from. Islet is an ordinary window: it never reads from or hooks into a game.

## ✦ Settings

Settings has a page for each of these, listed down its left side.

| Page | What's on it |
|---|---|
| Style | Dynamic, Hyprland or Eclipse, each shown as a small picture in its current colours. Glass, and how much colour it keeps. For Eclipse, whether windows stay below the bar |
| Colors | The palettes, and every colour of the current style with a picker. Each style keeps its own set |
| Placement | Left, centre or right, which screen, what to do when a game or fullscreen app is open, and the keyboard shortcut |
| General | Start with Windows, open on hover instead of a click, and whether the sound bars show |
| Weather | The place the forecast is for, and °C, °F or Auto to follow your Windows region |
| About | Links to the website, the list of changes, this code, and the settings folder |

Everything is kept in one small file, `%APPDATA%\Islet\settings.json`.

## ✦ What it stands for

**Quiet.** No taskbar button, no pop-ups, no badges. It never takes the keyboard from what you're doing. The one exception is typing your weather location, and it hands the keyboard straight back.

**Alive.** Nothing snaps or blinks. Everything moves on springs, so it feels like a physical thing you can poke.

**Light.** One file and a tray icon. It only listens to your sound while something is playing.

**Yours.** What you listen to never leaves your computer. The only thing Islet sends anywhere is the weather lookup: the place you typed and its rough coordinates. No account, no sign-in, no tracking.

**Open.** Every line of code is here, so anyone can check exactly what it does.

## ✦ What it needs, and what to expect

- Windows 10 version 1809 or newer, 64-bit.
- Tested on Windows 10 with a 1920 × 1080 screen at 100% scaling. Windows 11 and other screen sizes should behave the same but have not been checked.
- Islet sits on one screen at a time: your main one unless you choose another in Settings. Screens set to different scaling from each other have not been checked.
- A few things keep their own colours whatever palette you choose: the away and busy dots, the right-click menu and the Settings window.
- Glass has been checked on Windows 10 only. It uses a blur that Windows doesn't document, so on Windows 11 it may look different or not blur at all; the see-through colours work either way.

## ✦ Build it yourself

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

    dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist

The result is a single `dist\Islet.exe`. Windows will not replace the file while Islet is running, so `rebuild.cmd` does the whole round for you: it closes Islet, builds and starts the new copy.

Handy when you're working on it:

| Switch | What it does |
|---|---|
| `--expanded` | Starts with the island open |
| `--tab=media`, `calendar` or `weather` | Opens Dynamic on that tab |
| `--section=Player`, `Calendar`, `Weather`, `System` or `Timer` | Opens Eclipse on that section |
| `--cycle` | Flips through the Dynamic tabs on a loop, for watching the motion |
| `--settings`, `--menu` | Opens Settings or the right-click menu straight away |

Set the `ISLET_SETTINGS_DIR` environment variable to a folder and Islet keeps its settings there instead, so a test copy can't touch your own. A copy started that way can run beside your real one; otherwise only one copy runs at a time.

## ✦ Where things are

Islet is a WPF app on .NET 8 with one dependency, NAudio, for listening to the sound output.

| Files | What's in them |
|---|---|
| `MainWindow.*` | The island's window: motion, the Dynamic tabs, the tray, and the glue for each style |
| `DashboardView.*`, `EclipseView.*` | The Hyprland dashboard and the Eclipse bar and card |
| `SettingsWindow.*`, `ColorPicker.*`, `StylePreview.cs` | The Settings window, its colour picker and the small drawings on the style cards |
| `Palette.cs`, `Paint.cs`, `DashTheme.cs` | Colour slots, the ready-made palettes and how a colour change reaches the screen |
| `MediaService.cs`, `AudioVisualizer.cs`, `VolumeLevel.cs` | What's playing, the sound bars and the volume |
| `WeatherService.cs` | The Open-Meteo lookups |
| `SystemStats.cs`, `FocusTimer.cs`, `UserProfile.cs` | Processor, memory and network readings, the timer, and your Windows name and picture |
| `AppBarSpace.cs` | Keeps the strip under the Eclipse bar clear of maximised windows |
| `MainWindow.Presence.cs`, `Screens.cs`, `Hotkey.cs` | Where the island sits, stepping back for fullscreen apps, and the keyboard shortcut |
| `MainWindow.Glass.cs`, `GlassBackdrop.cs` | The Glass look: where the blur goes, and the empty windows behind the island that Windows blurs |
| `TrayIcon.cs`, `AutoStart.cs`, `AppSettings.cs` | The tray icon, Start with Windows and the settings file |
| `Spring.cs` | The spring every animation runs on |

A few choices worth knowing before you change things:

- The window never takes keyboard focus and stays out of the taskbar and Alt+Tab. Clicks outside the island pass straight through.
- All motion runs on a single frame loop that stops itself once everything has settled.
- Every colour you can change is looked up by name at draw time, so a new colour shows everywhere at once without a restart.
- Windows 10 can only blur behind a whole rectangular window, and the island's own window is much bigger than the island. So Glass puts one empty window behind each solid part of the island and has Windows blur that. Keep it to one window per part: a stack of thin ones following the rounded corners was tried, and Windows left some of them showing a stale picture. The blur is the plain, light one on purpose: the heavier "acrylic" blur looks better in a still picture, but on Windows 10 it went dark whenever something moved behind the island.

---

<p align="center">
  Open source under the MIT licence. See <a href="LICENSE">LICENSE</a>.<br>
  An independent project, not affiliated with Apple or Microsoft.
</p>
