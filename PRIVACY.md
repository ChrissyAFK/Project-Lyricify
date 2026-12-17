# Lyricify v0.1 data and privacy

## Lyricify Live

Live starts in a silent demo. **Start live lyrics** enables access to Windows media sessions to find Spotify desktop and follow the song title, artist, album, duration, playback state and position.

When a local lyric file is unavailable, Live sends the title and artist to [LRCLIB](https://lrclib.net/docs) over HTTPS. The service receives the request and your network address. Live checks album and duration locally. It holds up to 24 matches in memory. **Stop live lyrics** stops monitoring and discards that cache.

With **Director → Beat sync → Auto**, Live checks Windows audio session process identities and reads peak levels from Spotify's own output sessions while Director is visible and timed lyrics are playing. It estimates tempo and intensity locally. It does not open the microphone, record audio or upload levels. Select **Manual** or **Off** to stop using the meter.

## Spotify Web API edition

**Lyricify.exe** uses the system browser for Spotify authorization. The app requests `user-read-currently-playing`, receives the sign-in callback at `http://127.0.0.1:43821/callback` and contacts Spotify for tokens and current playback. It uses local lyrics and does not query LRCLIB. Enter the public client ID only. Keep your client secret private.

The app protects the saved refresh token in `spotify.dat` with Windows DPAPI for the current user. **Disconnect** removes the local token. You can also revoke access from your Spotify account.

## Both apps

**Match screen color** is optional and off by default. While the overlay is visible, this feature samples 12 pixels on the selected display about twice a second, including any other visible apps. Colors stay in memory. Lyricify saves and uploads no screenshots and has no analytics or crash reporting service.

Settings and lyrics linked to tracks are stored locally. The Web API edition also stores your public client ID. Treat the lyric files and settings as private.

| Edition | Data folder |
| --- | --- |
| Live | `%LOCALAPPDATA%\LyricifyLive` |
| Web API | `%LOCALAPPDATA%\Lyricify` |

To remove local data, disconnect the Web API edition if connected, exit the apps and back up any lyrics you want to keep before deleting the relevant folder. Files you export elsewhere remain there.
