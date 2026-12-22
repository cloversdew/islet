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

Islet lives in the system tray, next to the clock. Click its icon for Settings. Right-click the icon, or the island itself, to hide the island or quit.

To remove it, turn off **Start with Windows** in Settings, quit Islet and delete the file. Your settings are in `%APPDATA%\Islet` if you want those gone too.

## ✦ One app, three styles

Pick a style in Settings and Islet changes shape, not just colour.

### Midnight

The black island, with tabs for what's playing, the calendar and the weather. It is the picture at the top of this page.

### Hypr

A bar at the top-centre that opens into a dashboard of tiles: your profile, the clock, a calendar, now playing, weather, system meters and a focus timer.

<p align="center">
  <img src="docs/hypr.png" alt="The Hypr dashboard: tiles for profile, clock, calendar, now playing, weather, system and focus timer" width="820">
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

**Focus.** A countdown for 25 quiet minutes, or anything from 5 to 90. In Hypr and Eclipse.

**Your machine.** Processor and memory use in Hypr and Eclipse. Eclipse adds network speed and a volume pill: scroll on it to change the volume, click it to mute.

## ✦ Yours to colour

Every style has its own set of colours, and you can change each one with a picker or a hex code: background, tiles, text, accent, sound bars and more. Changes show on the island while you drag.

Six ready-made palettes come with it: Mocha, Nord, Gruvbox, Rosé, Tokyo and Paper. **Default** puts a style back the way it shipped.

<p align="center">
  <img src="docs/palettes.png" alt="The Eclipse player card in six different colour palettes" width="820">
</p>

## ✦ Settings

Settings has a page for each of these, listed down its left side.

| Page | What's on it |
|---|---|
| Style | Midnight, Hypr or Eclipse, each shown as a small picture in its current colours. For Eclipse, whether windows stay below the bar |
| Colors | The palettes, and every colour of the current style with a picker. Each style keeps its own set |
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
- Islet sits on your main screen only.
- A few things keep their own colours whatever palette you choose: the away and busy dots, the right-click menu and the Settings window.

## ✦ Build it yourself

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

    dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist

The result is a single `dist\Islet.exe`. Windows will not replace the file while Islet is running, so `rebuild.cmd` does the whole round for you: it closes Islet, builds and starts the new copy.

Handy when you're working on it:

| Switch | What it does |
|---|---|
| `--expanded` | Starts with the island open |
| `--tab=media`, `calendar` or `weather` | Opens Midnight on that tab |
| `--section=Player`, `Calendar`, `Weather`, `System` or `Timer` | Opens Eclipse on that section |
| `--cycle` | Flips through the Midnight tabs on a loop, for watching the motion |
| `--settings`, `--menu` | Opens Settings or the right-click menu straight away |

Set the `ISLET_SETTINGS_DIR` environment variable to a folder and Islet keeps its settings there instead, so a test copy can't touch your own. A copy started that way can run beside your real one; otherwise only one copy runs at a time.

## ✦ Where things are

Islet is a WPF app on .NET 8 with one dependency, NAudio, for listening to the sound output.

| Files | What's in them |
|---|---|
| `MainWindow.*` | The island's window: motion, the Midnight tabs, the tray, and the glue for each style |
| `DashboardView.*`, `EclipseView.*` | The Hypr dashboard and the Eclipse bar and card |
| `SettingsWindow.*`, `ColorPicker.*`, `StylePreview.cs` | The Settings window, its colour picker and the small drawings on the style cards |
| `Palette.cs`, `Paint.cs`, `DashTheme.cs` | Colour slots, the ready-made palettes and how a colour change reaches the screen |
| `MediaService.cs`, `AudioVisualizer.cs`, `VolumeLevel.cs` | What's playing, the sound bars and the volume |
| `WeatherService.cs` | The Open-Meteo lookups |
| `SystemStats.cs`, `FocusTimer.cs`, `UserProfile.cs` | Processor, memory and network readings, the timer, and your Windows name and picture |
| `AppBarSpace.cs` | Keeps the strip under the Eclipse bar clear of maximised windows |
| `TrayIcon.cs`, `AutoStart.cs`, `AppSettings.cs` | The tray icon, Start with Windows and the settings file |
| `Spring.cs` | The spring every animation runs on |

A few choices worth knowing before you change things:

- The window never takes keyboard focus and stays out of the taskbar and Alt+Tab. Clicks outside the island pass straight through.
- All motion runs on a single frame loop that stops itself once everything has settled.
- Every colour you can change is looked up by name at draw time, so a new colour shows everywhere at once without a restart.

---

<p align="center">
  Open source under the MIT licence. See <a href="LICENSE">LICENSE</a>.<br>
  An independent project, not affiliated with Apple or Microsoft.
</p>
