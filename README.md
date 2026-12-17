# Lyricify

## Kinetic typography on the desktop overlay

Open **Kinetic** in either edition, choose **Director** and click **Show overlay**. Use the silent demo to try it immediately. The studio preview keeps your regular lyric style. Kinetic scenes replace the desktop captions in Focus and Stack while timed lyrics are available. Player mode and the fallback player stay unchanged. **Classic** restores the normal layout and effects.

| Treatment | What you see |
| --- | --- |
| Director | Cycles through the three treatments on successive lyric lines, skipping blank cues. |
| Impact | A single oversized word pivots into place with trailing outlines, a moving underline and a smaller phrase for context. |
| Cutout | Staggered horizontal masks assemble two balanced rows. A color wipe inverts the active word. |
| Cascade | Letters fly in from alternating directions and settle onto a moving curve. The current word lifts and changes color. |

**Movement** controls the distance and rotation. **Entrance** sets the transition length, which shortens for fast cues. **Use preset fonts** selects display fonts for each treatment. Turn it off to use your chosen family and letter case. Explicit regional font selections remain available under **Fonts**. **Use lyric backdrop** applies the opacity set in Lyrics.

Use **Lyrics** to resize the composition, **Effects** for colors and gradients, and **Placement** for the screen anchor and shadow. The kinetic renderer handles its own layout and motion. It uses the same playback clock, timestamp offsets, word markers and estimated timings as the regular captions. Longer lines are shown in shorter phrases. Blank cues clear the overlay.

The renderer builds vector outlines locally with WPF. It uses per-word pivots, staggered selectors and independent character transforms inspired by [After Effects text animators](https://helpx.adobe.com/after-effects/desktop/animating-text/text-animation/animating-text.html). No After Effects installation, game plug-in or video background is required. Run `./build.ps1 -PreviewMotion` to render a silent sample to `bin/kinetic.gif`.

## Live lyrics from Spotify desktop playback

1. Run **`bin\LyricifyLive.exe`** on Windows 10 version 1809 or later. Start a song in the Spotify desktop app.
2. Choose **Enable live lyrics** and **Start live lyrics**. No developer account or client ID is needed.
3. Select **Stack** or **Focus**, then **Show overlay**. Use **Timing** if a recording is consistently early or late.

Live follows the [Windows media timeline](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssessiontimelineproperties) for Spotify desktop. It samples playback roughly twice a second and interpolates between updates. Both editions draw active animations on Windows rendering events using the same playback timestamp for the preview and overlay. Actual frame rate depends on the display and system load. Windows must expose the playback position, song title, artist and duration. Browser playback and playback on a remote device are unsupported.

After you enable Live, it sends the title and artist to [LRCLIB](https://lrclib.net/docs) for each new song without a local match. The duration and album are checked locally. It prefers the same album and rejects results more than 2.5 seconds off. Some recordings have no timed entry or may have inaccurate timing. **Retry lyrics** repeats the search. If no match is available, the player appears and you can import or time lyrics yourself.

Up to 24 timed results stay in memory during the session. **Stop live lyrics** stops monitoring and discards this cache. Manually imported files and preferences persist separately in `%LOCALAPPDATA%\LyricifyLive`. Live does not use Spotify Web API credentials or send audio or screenshots. Only use lyrics you have permission to display.

## Typography and effects

Both editions share the controls. Try **Bungee** at 36 px with **Karaoke**, **Pop** and the first gradient. Your choices are saved separately in each edition.

**Lyrics** lists eight display fonts first, followed by the installed Windows fonts. The main display families are Anton, Black Ops One, Bungee, Caveat Brush, Cinzel Decorative, Lobster, Monoton and Rubik Glitch. **Fonts** provides seven additional Chinese and Japanese typefaces. Keep the adjacent `Fonts` folder when moving an executable. The fonts come from [Google Fonts](https://github.com/google/fonts/tree/main/ofl) with the original OFL license files. No Windows installation is needed.

### Chinese and Japanese

Open **Fonts** in either edition to preview each script. **Auto** detects the script and pairs a regional face with your main font. Use a dropdown to save a specific choice. The language buttons override automatic selection for shared Han characters, which can be ambiguous in kanji-only or multilingual lyrics. This changes the typography without converting or translating the text.

| Script | Font choices |
| --- | --- |
| 简体中文 | ZCOOL QingKe HuangYou, Ma Shan Zheng, Chocolate Classical Sans |
| 繁體中文 | Chocolate Classical Sans, Iansui |
| 日本語 | Zen Maru Gothic, Yuji Syuku, Dela Gothic One |

For untimed words, karaoke and the timing editor step through Han characters and kana groups, keeping punctuation and small kana with adjacent characters. These estimated units can differ from dictionary words. Embedded LRC markers keep phrases together. For example, `[00:00]<00:00>星明かりの<00:02>街を歩こう` displays two timed phrases. Mixed English words retain their spaces.

UTF-8 works automatically. If a legacy LRC file fails to decode, select **简体中文** for GB18030, **繁體中文** for Big5, or **日本語** for Shift-JIS before importing. You can return to Auto after loading it. Exports use UTF-8.

**Effects** changes how the current line appears in Focus and Stack.

| Word display | Behavior |
| --- | --- |
| Line | Show the whole line at once. |
| Reveal | Add one word at a time, keeping earlier words in place. |
| Karaoke | Show the line and emphasize the current word. |
| Solo | Show only the current word. Use Focus to hide adjacent lines. |

- **Glide** slides text into place. **Wave** moves a crest of emphasis along the line. **Float** keeps the words moving gently between cues. Try Reveal with Glide, Karaoke with Wave, or Line with Float. Pop, Rise, Fade, Bounce and Off are also available. Glide is the default for a new profile. Existing selections are preserved.
- Adjust **Motion strength** from 20% to 140% and **Animation time** from 100 to 800 ms. Fast cues shorten the transition to keep up with the words. The current word can grow from 100% to 160% of the 18–84 px base size.
- Pausing holds the current pose. Playback corrections up to 300 ms are smoothed over a second while playing. Larger jumps, new tracks and local timeline seeks take effect immediately.
- Solid uses the color on the Lyrics tab. Alternate cycles three colors across words. Gradient blends them horizontally, vertically or diagonally. Select a preset or click each of the three color buttons to edit it. Match screen color controls the middle color while enabled.
- Enhanced LRC word markers drive playback when supplied. For ordinary LRC, Lyricify estimates pacing from the line duration and word lengths. This can drift from the vocals. Very long cues over 180 words fall back to line display.

## Original Spotify Web API edition

`bin\Lyricify.exe` remains available for Spotify Web API playback tracking with your own lyrics. It does not contact LRCLIB. The two executables are built separately. Run one at a time so they do not compete for the global shortcut.

## Overlay controls

**Ctrl + Alt + L** hides and shows the overlay while another app has focus. Minimize the main window to keep it running. Closing the main window exits Lyricify.

Use a windowed or borderless game. The overlay is a transparent, click-through WPF window. It does not inject code into a game. Exclusive fullscreen and restricted desktop surfaces may hide it.

## Try it offline

The silent demo loops every 45 seconds. Use the timeline or the previous and next line buttons to check the layout.

- **Focus** shows one line. **Stack** adds the preceding and following lines. **Player** shows title, artist and progress.
- Choose an installed font, size, weight, text color and backdrop opacity. Set timing between −5 and +5 seconds. Positive values display lines earlier. This adjustment applies to all tracks and leaves exported timestamps unchanged.
- **Placement** previews nine anchors, edge margin, monitor and text shadow. The Lyrics tab centers the sample so you can inspect it.
- **Match screen color** is off initially. While enabled and the overlay is visible, Lyricify reads 12 pixel colors from the selected display twice a second, favors saturated colors and smooths the resulting tint. No screenshot is stored or uploaded. It sees whichever apps are visible on that display. Dark or protected surfaces can yield a neutral tint.

## Connect Spotify in the original edition

1. Use a Premium developer account to create a Web API app in the [Spotify dashboard](https://developer.spotify.com/dashboard). Add the exact redirect URI `http://127.0.0.1:43821/callback` and save. The signed-in account needs access to that app.
2. Select **Connect Spotify**, enter the public client ID and sign in through the system browser. Never paste the client secret. The local callback listens only during sign-in.
3. Play a track in Spotify. Lyricify requests only `user-read-currently-playing`. It reads the playback position about every three seconds, advancing a local clock between requests. Pauses, seeks or track changes may take a poll to appear. Playback stays in Spotify. **Open in Spotify** links to the active track.
4. **Import LRC** attaches a local copy to the current Spotify track ID. Returning to the track loads it automatically. A track without lyrics falls back to the player. Ads, episodes, local tracks without IDs and inactive devices may have no usable track.

The [Spotify Web API](https://developer.spotify.com/personal/documentation/web-api/reference/get-the-users-currently-playing-track) supplies playback metadata. [Spotify does not provide a public lyrics endpoint](https://community.spotify.com/forum/en/discussion/5355493/update-endpoint-for-lyrics). Use text you have permission to display. This personal desktop prototype does not download lyrics or audio. Review [Spotify's developer policy](https://developer.spotify.com/policy) and [branding requirements](https://developer.spotify.com/documentation/design) before distribution.

## Add or time lyrics

Drop a UTF-8 LRC file up to 1 MB onto the main window. The parser supports repeated timestamps, fractional seconds, blank timed lines, file offsets and enhanced word markers.

```text
[00:00.00]<00:00.00>First <00:00.85>line
[00:04.50][00:12.00]Repeated line
[00:08.00]
```

Alternatively, select **Time lyrics**. Paste plain text with one line per cue. Enable **Stamp each word** for word timing, or leave it off for line timing. Click **Start timing** and press **Space** at the beginning of each highlighted word or line. **Backspace** undoes the last mark. When disconnected, the first tap starts a silent timer. When connected, the editor uses the current track position. Only stamped text is kept.

Choose **Preview** or **Link to track**, then use the save icon to export an LRC. Offline imports and timing edits last until you replace them or exit, so export any edits you want to keep. Linking another file replaces the saved copy for that track. The trash icon clears the working copy. Keep the original file separately.

## Storage and troubleshooting

- Settings, public client ID and local lyric copies live under `%LOCALAPPDATA%\Lyricify`. Windows DPAPI encrypts the refresh token for the current Windows user in `spotify.dat`. Disconnect clears this token and leaves local lyrics intact. Revoke app access through your Spotify account to invalidate authorization.
- If sign-in fails, check the redirect URI, client ID, Premium status, allowed accounts and whether another program occupies port 43821. Rate limits delay the next poll.
- If the shortcut is unavailable, another program may have reserved it. Use the main window button.

## Build and test

On 64-bit Windows with .NET Framework 4.8 and PowerShell, run from this directory.

```powershell
.\build.ps1
.\build.ps1 -Test
.\build.ps1 -PreviewMotion
.\bin\Lyricify.exe
```

No external packages are required. The test mode opens temporary windows, renders the app's own visuals to PNG under `bin`, checks the rendering clock and overlay flags, and uses simulated Spotify and LRCLIB HTTP responses and temporary settings. It does not require an account or capture your desktop. The optional `-PreviewMotion` switch creates a silent `bin\motion.gif` preview using the same lyric renderer.

After building tests, the optional command `.\bin\LiveTests.exe --integration` verifies desktop media access locally and queries LRCLIB with a fixed test song. It never submits your actual track.
