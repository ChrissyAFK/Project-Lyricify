# Lyricify

A Windows desktop overlay for timed lyrics and Spotify's current track. Run `bin\Lyricify.exe` and select **Show overlay**. **Ctrl + Alt + L** hides and shows it while another app has focus. Minimize the main window to keep it running. Closing the main window exits Lyricify.

Use a windowed or borderless game. The overlay is a transparent, click-through WPF window. It does not inject code into a game. Exclusive fullscreen and restricted desktop surfaces may hide it.

## Try it offline

The silent demo loops every 45 seconds. Use the timeline or the previous and next line buttons to check the layout.

- **Focus** shows one line. **Stack** adds the preceding and following lines. **Player** shows title, artist and progress.
- Choose an installed font, size, weight, text color and backdrop opacity. Set timing between −5 and +5 seconds. Positive values display lines earlier. This adjustment applies to all tracks and leaves exported timestamps unchanged.
- **Placement** previews nine anchors, edge margin, monitor and text shadow. The Lyrics tab centers the sample so you can inspect it.
- **Match screen color** is off initially. While enabled and the overlay is visible, Lyricify reads 12 pixel colors from the selected display twice a second, favors saturated colors and smooths the resulting tint. No screenshot is stored or uploaded. It sees whichever apps are visible on that display. Dark or protected surfaces can yield a neutral tint.

## Connect Spotify

1. Use a Premium developer account to create a Web API app in the [Spotify dashboard](https://developer.spotify.com/dashboard). Add the exact redirect URI `http://127.0.0.1:43821/callback` and save. The signed-in account needs access to that app.
2. Select **Connect Spotify**, enter the public client ID and sign in through the system browser. Never paste the client secret. The local callback listens only during sign-in.
3. Play a track in Spotify. Lyricify requests only `user-read-currently-playing`. It reads the playback position about every three seconds, advancing a local clock between requests. Pauses, seeks or track changes may take a poll to appear. Playback stays in Spotify. **Open in Spotify** links to the active track.
4. **Import LRC** attaches a local copy to the current Spotify track ID. Returning to the track loads it automatically. A track without lyrics falls back to the player. Ads, episodes, local tracks without IDs and inactive devices may have no usable track.

The [Spotify Web API](https://developer.spotify.com/personal/documentation/web-api/reference/get-the-users-currently-playing-track) supplies playback metadata. [Spotify does not provide a public lyrics endpoint](https://community.spotify.com/forum/en/discussion/5355493/update-endpoint-for-lyrics). Use text you have permission to display. This personal desktop prototype does not download lyrics or audio. Review [Spotify's developer policy](https://developer.spotify.com/policy) and [branding requirements](https://developer.spotify.com/documentation/design) before distribution.

## Add or time lyrics

Drop a UTF-8 LRC file up to 1 MB onto the main window. The parser supports repeated timestamps, fractional seconds, blank timed lines and file offsets. Enhanced word timestamps are stripped for line display.

```text
[00:00.00]First line
[00:04.50][00:12.00]Repeated line
[00:08.00]
```

Alternatively, select **Time lyrics**. Paste plain text with one line per cue. Click **Start timing** and press **Space** at the beginning of each line. **Backspace** undoes the last mark. When disconnected, the first tap starts a silent timer. When connected, the editor uses the current track position. Only stamped lines are kept.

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
.\bin\Lyricify.exe
```

No external packages are required. The test mode opens temporary windows, renders the app's own visuals to PNG under `bin`, checks the overlay flags and uses simulated Spotify HTTP responses and temporary settings. It does not require an account or capture your desktop.
