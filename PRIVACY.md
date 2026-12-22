# Privacy

WP MOTOR has no telemetry, no account and no server of its own.

## Stays on your computer

- Settings, notes, tasks and favorites are kept in the `veri` folder next to the program. The backup you export from Settings contains your notes and tasks too.
- For music-reactive scenes and the Now playing widget, the program listens to the sound going to your speakers. It never uses the microphone. Sound is analyzed in memory and never stored.
- With "Show live video" on, the Now playing widget reads the picture of the window that plays the video. In a browser, only a window whose title contains the name of the playing media, or its picture-in-picture window, is read. The picture stays in memory and is never stored or sent. You can turn this off in the widget's options.
- When you click the cover in that widget, tab titles in open browser windows are read once to find the tab that plays the media. Page contents are not read, and nothing is stored.
- While a wallpaper game is open and the desktop is in front, the program listens for the keys the game uses (WASD, arrows, Space, Enter, P, Esc). It stops when you switch to another window or quit the game. Keys are never stored. High scores are kept with your settings.

## Leaves your computer

| When | Where | What |
| --- | --- | --- |
| A weather or sun widget has a location | api.open-meteo.com | Location rounded to about 1 km |
| You search for a city | geocoding-api.open-meteo.com | The text you type |
| You click the weather widget | geocoding-api.open-meteo.com, then mgm.gov.tr (Turkey) or yr.no in your browser | The city name, then your province and district, or your location rounded to about 1 km |
| You choose "IP address" as the location source | ipwho.is | Your IP address |

As with any web request, these services see your IP address.
