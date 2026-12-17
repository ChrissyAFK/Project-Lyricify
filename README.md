# Lyricify

A click-through lyrics overlay for Windows games. Follow Spotify desktop, put the next line in the corner of your screen, or let Director move the camera through each phrase.

[Releases](https://github.com/ChrissyAFK/Project-Lyricify/releases) · [Quick start](#quick-start) · [User guide](docs/guide.md) · [v0.1 release notes](releases/v0.1.md)

<p align="center">
  <img src="docs/media/director.gif" width="680" alt="Director moves through timed words with changes in scale, angle and color">
  <br>
  <em>Director mode · Silent demo with a simulated 125 BPM pulse</em>
</p>

## Quick start

**Windows x64** · Windows 10 version 1809 or later, or Windows 11 · .NET Framework 4.8

1. Extract `Lyricify-v0.1-win-x64.zip` from [Releases](https://github.com/ChrissyAFK/Project-Lyricify/releases) when available, or [build from source](#build-from-source). Keep `Fonts` next to the apps.
2. Open **LyricifyLive.exe**. Try the silent demo with **Kinetic → Director → Show overlay**. The camera effects appear on the overlay itself.
3. For live lyrics, play a track in **Spotify desktop** on this PC. Click **Enable live lyrics → Start live lyrics**. Live uses the Windows playback clock. No developer account is needed.
4. Choose a position under **Placement** and play in a window or borderless fullscreen. Minimize Lyricify and use **Ctrl + Alt + L** to toggle the overlay.

When a song has no linked lyrics, Live sends its title and artist to [LRCLIB](https://lrclib.net/docs) for a timed match. Coverage varies. Use **Import LRC** to supply your own file or **Time lyrics** to tap in lines and words with the spacebar. [How data is handled](PRIVACY.md)

## Make it yours

| Control | What to try |
| --- | --- |
| **Director** | Glide between six kinetic scenes with Push, Pan or Turn. Set the camera time for a quick cut or a longer sweep. |
| **Beat sync** | Let Live estimate the pulse from Spotify's Windows output meter, tap your own tempo, or switch it off. |
| **Lyrics** | Show one line in Focus, add context in Stack, or switch to a compact player. |
| **Effects** | Reveal words as they arrive, enlarge the current word, blend three colors or match the display tint. |
| **Fonts** | Choose from 15 bundled families, including seven for Chinese and Japanese, or use installed Windows fonts. |

[![Lyricify Live with the Kinetic controls open and a timed lyric in the preview](docs/media/kinetic.png)](docs/media/kinetic.png)

[View effects and gradients](docs/media/effects.png) · [View Chinese and Japanese fonts](docs/media/fonts.png) · [Explore the controls](docs/guide.md)

<details>
<summary>See word animation in English, Chinese and Japanese</summary>

![Glide, Wave and Float effects applied to timed English, Chinese and Japanese captions](docs/media/captions.gif)

</details>

## Which app should I run?

- **LyricifyLive.exe** follows local Spotify desktop playback and supports online lyric lookup and automatic beat estimates. Windows must expose the track and its playback position.
- **Lyricify.exe** uses the Spotify Web API and your own timed lyrics. It requires a [Spotify developer client ID](docs/guide.md#connect-spotify-in-the-original-edition) for connected playback. Beat sync is manual or off.

Run one edition at a time so the shortcut stays available. Both open as desktop windows and leave playback in Spotify. Exclusive fullscreen and restricted surfaces may hide the overlay.

## Build from source

Run PowerShell from the repository root on Windows x64 with .NET Framework 4.8.

```powershell
.\build.ps1 -Test
.\bin\LyricifyLive.exe
```

Use `.\release.ps1` for a clean build, offline tests, archive verification and a SHA-256 checksum in `dist`. [Build and preview options](docs/guide.md#build-and-test)

Lyricify is an independent project. Use lyrics you have permission to display. [Third-party font notices](THIRD_PARTY_NOTICES.md)
