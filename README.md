# Islet

A small notch that sits at the top-centre of the Windows desktop and expands on demand. Hover and it grows; click and it opens into now playing, a calendar and the weather.

## What it does

- **Now playing.** Reads the active system media session, so it works with anything Windows itself knows about: Spotify, browser tabs, most players. Title, artist, cover art, transport controls and a progress bar that extrapolates between position reports.
- **Visualizer.** Four bands driven by WASAPI loopback on the default output device. Each band is normalised against its own recent peak, so it stays lively at any volume. Capture only runs while something is playing.
- **Calendar.** Today at a glance, next to a month grid that respects the regional first day of the week.
- **Weather.** Current conditions and a four-day forecast from Open-Meteo. No account, no API key.

## Design notes

- The window never takes keyboard focus (`WS_EX_NOACTIVATE`) and stays out of the taskbar and Alt+Tab. Clicks outside the notch pass straight through. The one exception is typing a location, after which focus is handed back to the previous app.
- All motion is spring-driven and runs on a single frame loop that stops itself once everything has settled.
- The only network traffic is the weather lookup: the place you type and its rough coordinates. Nothing about what you listen to leaves the machine.
- Settings are one JSON file at `%APPDATA%\Islet\settings.json`.

## Requirements

Windows 10 version 1809 or newer, 64-bit. Tested on Windows 10 only; Windows 11 should behave the same but is unverified.

## Building

Requires the .NET 8 SDK.

    dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist

The result is a single `dist\Islet.exe` with the runtime bundled, which is why it is large.

## Licence

MIT. See `LICENSE`.

Islet is an independent project and is not affiliated with Apple or Microsoft.
