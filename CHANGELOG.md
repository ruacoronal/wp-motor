# Changelog

## 1.5.0

### Added
- Three wallpapers with four original games on them:
  - Bamboo Forest: flap a small bird through the gaps in the bamboo with one key or the mouse
  - Pixel Forest: a side-scrolling platformer. Run with a fox, collect acorns, stomp beetles, jump the pits. The path is made as you go
  - Highland Meadow: a mole-finding number puzzle for the mouse or the keyboard, and an undersea pinball table
- A wallpaper can hold more than one game (`// @oyun a b`); each gets its own button

### Changed
- Games can use the mouse. Only clicks on the game area are used, and only while a game is open

## 1.4.0

### Added
- Automatic updates. The program can download a new version, compare it with the SHA-256 checksum GitHub publishes, and install it while you are away from the PC. It waits while a window, a game, a film or a focus timer is open. If the installation fails, the previous version is put back and reopened, and that version is not tried again by itself
- "Install now" in the notice about a new version. The window and the paused state come back after the restart

Automatic installation is off until you turn it on, and needs a copy installed with the installer. The zip version still opens the download page.

## 1.3.2

### Fixed
- Disk cleanup: a file put in the Recycle Bin while the other files were being deleted could be lost for good without being asked about. The bin is now compared again right before it is emptied; if it has changed, it is left alone and you are asked again
- Choosing a Ctrl+Alt shortcut could corrupt memory and close the program (1.3.1 only)
- A sound scene could be turned down as too heavy when the PC was busy, because a single slow frame decided. The usual frame time decides now

### Changed
- Shortcuts chosen in 1.3.0 that have only one modifier key (such as Ctrl+F9) or that type a character on your keyboard (such as Ctrl+Alt+Q on a Turkish keyboard) are removed. The program tells you once which ones, so that you can choose new ones

## 1.3.1

### Added
- "AI" tab that walks you through having an AI make a wallpaper: write your wish, copy one ready-made prompt, paste the answer, see a preview and add it to the gallery. It replaces the guide in the editor's side panel

### Fixed
- Disk cleanup: a double click on "Clean up" in the widget could delete without a real answer. "Cancel" now sits in its place, and answers in the first second are ignored
- Disk cleanup: the question was based on a scan that could be hours old. It now scans right before asking, deletes only what it listed, and asks again if the Recycle Bin has changed
- Freeing memory skips apps that are working, the app in front with its helpers, and security and anti-cheat programs. The automatic mode also waits during games, in full screen and while locked, and runs less often when it helps little
- With scene rules on, the closed settings window stayed in memory
- Shortcuts need two modifier keys, so Ctrl+C or Alt+F4 can no longer be taken from every app. Combinations that type a character on your keyboard are refused
- A display connected while a scene rule was active could lose its own scene
- The crash notice could name the wrong scene when all displays show the same one
- A damaged scene package or layout file could show a raw error
- Received scenes are judged for the size of your largest display, not only for 1080p

## 1.3.0

### Added
- Have an AI write your wallpaper: the editor copies a ready-made guide, you add what you want and paste the answer back. The code is found in the answer, tried safely and opened; if it fails, the error is ready to copy for the AI
- Nine scenes: Sea of Sand, Sky Lanterns, Across the Street, Coral Reef, Night Train, Paper Plane, Simple Horizon, Stained Glass and Echo. Paper Plane has a new game
- Photo effects: snow, fog, rain and leaves over your own photos
- Playlists with their own order, time and transition, and seven kinds of transition
- Scene rules: pick a scene or a playlist by time of day, weather, season or open app
- Six more widgets: shortcuts, habits, battery, news headlines (RSS), exchange rates and lyrics from your own `.lrc` files
- Maintenance: free up memory held by background apps, and clean up temporary files, crash reports, browser and graphics caches and the Recycle Bin. It has its own widget and a page under Settings, asks before deleting, and can free memory automatically at 80% or 90% (off by default). The system widget has a button for memory too
- Widget layouts that you can save, switch and share as a file
- Scene packages (`.wpsahne`): share a scene as one file. Received scenes are tried in a separate process before they are added
- Idle display: the scene covers your windows when you haven't touched the PC for a while
- Global shortcuts for pause, next scene, widgets and the window
- Accent color taken from the scene

### Changed
- Much lighter. In Smart mode, scenes run at around 30 fps while nobody touches the desktop and at around 60 in use, in games and in videos; before it was 60 and the full rate of the display. A completely covered display runs at 15 instead of 30. Choose another frame rate under Settings if you prefer
- Memory that was only needed for starting up or for the window is given back to Windows
- Sound is analyzed half as often, not at all in silence, and not for covered displays
- The window and the About page show the name in the lettering of the logo

## 1.2.0

### Added
- Library: every photo and video you add is its own item in the gallery, with its own name, thumbnail and settings. Add several files or a whole folder at once. The photo and the video from earlier versions are moved over
- Animated GIFs, and WebP photos on Windows versions that can decode them. An animated WebP shows only its first frame
- One scene can span all displays
- App rules: pause, stop and free memory, or mute video while an app is open or in front
- Pause for full-screen games; on by default only in new installs
- Volume (off by default) and playback speed for videos
- Rotation through your own files only
- Save any scene as an image at the display's resolution. Scenes that build up over time (ink, clouds, pulse, flock) are saved at the size they are being drawn when they are on a display
- Optional check for new versions, off by default; it only notifies
- High contrast support, screen reader names for sliders, cards and widgets, resizing widgets with + and -
- Safe mode after two failed starts, after repeated drawing crashes, or with `--guvenli`

### Fixed
- A broken scene file could stop every scene from loading
- A locked or damaged settings file could be replaced with defaults. Three daily backups are kept and restored automatically
- Drawing did not restart after an error. It now starts over on its own with increasing pauses; if it worked before and still can't come back after five tries, the program restarts itself once the settings window is closed, at most once an hour. If drawing comes back but crashes three times without running for five minutes in between, or a restart didn't help, it stops, switches to safe mode and tells you
- Scenes that follow the sun used Istanbul's position unless a weather widget was on the desktop
- "Reset settings" also cleared the language, theme and high scores, and the page did not refresh
- Now playing stopped for good after a few errors
- Photos and videos that can't be opened now say why
- Displays keep their wallpaper and widgets when Windows renumbers them
- The same video on several displays was decoded once per display
- If an update fails while files are being replaced, the previous version's files are put back, the new version's are removed, and the program is reopened if it was running
- A paused video no longer moves on or makes sound when you click a widget or type a note
- A video with a damaged part is reported once, not every time it is tried again
- A settings file held for a moment by an antivirus program is written a moment later instead of failing
- Settings carried over from a portable copy are never left half copied

### Changed
- The gallery keeps only the visible thumbnails open, so memory no longer grows with the size of the library
- Errors are written to `hata.txt`, which is limited in size

## 1.1.1

### Fixed
- Wallpaper games did not receive the keyboard

### Changed
- Widgets stay visible and usable while a game is open
- Esc quits the game right away; P pauses it

## 1.1.0

### Added
- Installer, with an uninstaller in Windows Settings; the portable zip is still available
- Photos and videos can be set as wallpaper from the right-click menu or by making WP MOTOR their default app
- Wallpaper games: driving in traffic, asteroids and collecting lights
- CPU and graphics temperature in the system widget
- Clicking the cover in Now playing brings the tab or window that plays it to the front
- New logo
- Type, tick and drag widgets directly on the desktop, with automatic alignment
- New widgets: Windows controls, focus timer, photo, time progress
- Now playing: cover, vinyl and ring looks, a large size, sound wave, colors from the cover, live video
- Clicking the weather, the clock or the date opens the forecast page, alarms or calendar
- Text size for each widget and for all widgets
- English and Turkish, chosen from the Windows language
- Light and dark theme
- Wallpaper and widgets can be turned on or off per display
- Tray menu with quick actions
- Scene change by time of day, favorites, search and filters
- Settings backup and restore
- Unit tests

### Fixed
- The volume slider stopped working while a music-reactive scene or the Now playing widget was active

### Changed
- Full-screen apps no longer freeze the wallpaper; pausing covered displays is optional and applies to each display on its own
- The app no longer takes a place on the taskbar; this can be turned back on in Settings
- Lower CPU and memory use; the window is loaded only while it is open

## 1.0.0

- First version: scenes, scene editor, clock, weather and other widgets
