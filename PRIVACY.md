# Privacy

WP MOTOR has no telemetry, no account and no server of its own.

## Stays on your computer

- Settings, notes, tasks and favorites are kept in the `veri` folder next to the program, with three daily backups. The backup you export from Settings contains your notes and tasks too.
- For music-reactive scenes and the Now playing widget, the program listens to the sound going to your speakers. It never uses the microphone. Sound is analyzed in memory and never stored.
- With "Show live video" on, the Now playing widget reads the picture of the window that plays the video. In a browser, only a window whose title contains the name of the playing media, or its picture-in-picture window, is read. The picture stays in memory and is never stored or sent. You can turn this off in the widget's options.
- When you click the cover in that widget, tab titles in open browser windows are read once to find the tab that plays the media. Page contents are not read, and nothing is stored.
- While a wallpaper game is open and the desktop is in front, the program listens for the keys the game uses (WASD, arrows, Space, Enter, P, Esc). It stops when you switch to another window or quit the game. Keys are never stored. High scores are kept with your settings.
- Photos and videos in your library stay where they are; only their paths are kept. Images you save from a scene go only to the file you choose.
- App rules and scene rules compare the names of running programs with the names in your rules. The names are not stored.
- Errors are written to `hata.txt` next to the program. It can contain file paths and is never sent.
- Lyrics are read only from `.lrc` files in the folder you choose. Nothing is looked up online.
- Habits, shortcuts, playlists and layouts are kept with your settings. A layout file you share contains the kinds, places and looks of your widgets, but not what you wrote in them.
- A `.wpsahne` file contains the scene's code and settings. A received one is tried in a separate process before you add it.
- The prompt for AI chats, which holds the scene guide and the wish you typed, is only copied to your clipboard. The program doesn't contact any AI service, and it reads the clipboard only when you press "Paste the answer".
- Maintenance looks at the names and memory use of running programs, and at the sizes of the files it can clean up. To free memory it also compares how much processor time programs use within a second. It deletes only what it listed, only after you confirm, and permanently. In browsers it touches only the cache, never passwords, cookies or history. Nothing is stored or sent.
- The battery widget reads the charge levels Windows knows for your PC and Bluetooth devices.
- Global shortcuts are registered with Windows; the program doesn't watch your other keys for them.
- While the idle display covers your windows, the program receives the keys you press so that it can close. The key that closes it is not passed on to the app underneath, unless it is Ctrl, Alt, Shift or a Windows key. Keys are never stored.
- Scenes that follow the sun use your city or Windows location. The calculation happens on your computer.

## Leaves your computer

| When | Where | What |
| --- | --- | --- |
| A weather or sun widget, or a scene rule that follows the weather, has a location | api.open-meteo.com | Location rounded to about 1 km |
| An exchange rate widget has a source selected (none by default) | tcmb.gov.tr or ecb.europa.eu, whichever you picked | A request for the daily rates |
| A news widget has an address (none by default) | The address you typed | A request for the feed |
| You search for a city | geocoding-api.open-meteo.com | The text you type |
| You click the weather widget | geocoding-api.open-meteo.com, then mgm.gov.tr (Turkey) or yr.no in your browser | The city name, then your province and district, or your location rounded to about 1 km |
| You choose "IP address" as the location source and a weather widget, or a scene or schedule that follows the sun, is active | ipwho.is | Your IP address |
| You turn on the version check (off by default; at most once a day, however often the program starts, and never in safe mode) or press "Check now" | api.github.com | A request for the latest release, with the program's name |
| A new version is found and you turned on automatic installation (off by default), or you press "Install now" | github.com, which forwards to release-assets.githubusercontent.com | A request for the installer, with the program's name |

As with any web request, these services see your IP address.
