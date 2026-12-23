<div align="center">
<img src="docs/yazi.png" width="460" alt="WP MOTOR logo">

# WP MOTOR

Live wallpapers and desktop widgets for Windows, drawn on your graphics card.

**English** · [Türkçe](README.tr.md)
</div>

![Desktop with widgets](docs/desktop-en.jpg)

WP MOTOR draws animated scenes behind your desktop icons. Scenes are GLSL shaders rather than video files, so they can react to your mouse, your music and the real position of the sun. On top of them sit widgets that you click, type in and drag right on the desktop.

It is one small program, under 1 MB. It builds with the C# compiler that comes with Windows and has no package dependencies.

## Features

**Scenes**
- 29 built-in scenes, plus a library for your own photos, GIFs and videos; each has its own name and settings
- One scene across all displays, or a different one on each
- Snow, fog, rain or leaves over your own photos
- Playlists with their own timing and transitions
- Rules that pick the scene by time of day, weather, season or open app
- Eight small games you play right on the wallpaper: weave through traffic on Neon Road, shoot asteroids in the space scenes, collect lights in the forest and under the sea, fly a paper plane, flap a bird through bamboo, run and jump with a fox, find the moles in a number puzzle, play pinball
- [Have an AI write your own scene](docs/ai-scene-guide.md): write what you want, give the ready-made prompt to a chat, paste the answer back
- Share a scene as a single `.wpsahne` file
- Video sound (off by default) and playback speed
- Save any scene as an image, for example for the lock screen
- A built-in editor with live preview; most single-pass Shadertoy shaders can be pasted in

**Widgets**
- 22 kinds: digital and analog clock, calendar, weather, sun and moon, system, now playing, lyrics, to-do, habits, note, countdown, world clock, Windows controls, shortcuts, battery, maintenance, focus timer, photo, time progress, news headlines and exchange rates
- Layouts you can save, switch between and share
- Tick tasks, write notes, change the volume or the brightness without opening the app
- Now playing has cover, vinyl and ring looks, a sound wave, and shows the video that is playing in your browser or player
- The system widget shows load, CPU and graphics temperature, memory and network
- The maintenance widget frees up memory for a while and cleans up temporary files; it asks before deleting anything
- Click the weather for the forecast page of your location, the clock for alarms, the date for your calendar
- Automatic alignment, adjustable text size, four themes

**The app**
- Turn wallpaper and widgets on or off for each display
- English and Turkish, picked from your Windows language
- Light and dark theme, or follow Windows
- Set a photo or video as wallpaper from its right-click menu, or make WP MOTOR the default app for them
- Lives in the system tray, with quick actions on right-click
- App rules: pause, free memory or mute video while a program you choose is open
- Works with high contrast themes and screen readers
- Global keyboard shortcuts, and an idle display that shows the scene over your windows
- Light on the PC: about 30 fps while you don't touch the desktop, 15 behind windows that cover it, less on battery. It can also pause there completely

![Driving game on the wallpaper](docs/game-en.jpg)

| Gallery | Widgets |
| --- | --- |
| ![Gallery](docs/gallery-en.jpg) | ![Widget editor](docs/widgets-en.jpg) |

## Install

Download `WP-MOTOR-Setup-<version>.exe` from [Releases](../../releases) and run it. It installs for your user only and doesn't ask for administrator rights. Settings from an earlier version are kept.

Prefer not to install? Download the zip instead, extract it anywhere you can write to and run `WP MOTOR.exe`.

An installed copy can update itself: turn on **Settings > About > Install new versions automatically**. The zip version only tells you about a new version.

The program is not code-signed, so Windows SmartScreen may warn you the first time. If you prefer, build it yourself; it takes one command.

**Requirements:** 64-bit Windows 10 or 11, .NET Framework 4.8 (included in current Windows versions) and a graphics card with OpenGL 3.3. Live video in the Now playing widget needs Windows 10 version 1903 or later.

To uninstall, use Windows Settings > Apps. For the zip version, turn off "Start with Windows" and the right-click menu in Settings, exit from the tray icon and delete the folder.

To open photos and videos with WP MOTOR by default, press "Choose in Windows" under Settings > General. Windows doesn't let programs make this choice for you.

**If it doesn't start properly:** after two failed starts, or when drawing keeps crashing, it goes into safe mode, without the wallpaper and the widgets, so you can pick another scene. You can also start it that way with `"WP MOTOR.exe" --guvenli`. Errors are in `hata.txt` next to the program.

## Build

```powershell
.\derle.ps1            # builds WP MOTOR.exe
.\test.ps1             # unit tests
.\test.ps1 -Sahneler   # also renders every scene on your GPU
.\paketle.ps1          # makes the installer and the zip
```

If PowerShell refuses to run scripts, use `powershell -ExecutionPolicy Bypass -File derle.ps1`.

## Play

Scenes with a game show a button at the bottom center of the display; on Neon Road you can also click the car. Use WASD or the arrow keys, Space to fire, flap or jump, P to pause and Esc to quit. The mole puzzle is played with the mouse (left click digs, right click flags) and the bird also flaps on a click. Your widgets stay visible. The game pauses when you switch to another window. You can hide the buttons under Settings > General.

## Write a scene

Put a `.glsl` file in `sahneler`, or press New scene in the editor:

```glsl
// @name My scene
uniform float uSpeed; // @slider "Speed" 0 3 1
uniform vec3 uTint;   // @color "Color" #ff8a3c

void mainImage(out vec4 o, in vec2 p) {
  vec2 uv = p / iResolution.xy;
  o = vec4(uTint * (.5 + .5 * sin(uv.x * 6. + iTime * uSpeed)), 1.);
}
```

Commented uniforms become controls in the app. Extra inputs such as `iCursor`, `iBass`, `spectrum(x)` and `iSun` are listed in the editor's side panel.

### Or let an AI write it

1. On the "AI" tab, write what you want to see or pick an example.
2. Press "Copy the prompt" and paste it into the AI chat you use. It holds your wish and all the rules.
3. Copy the whole answer and press "Paste the answer". WP MOTOR finds the code, tries it, shows a preview and adds it to the gallery if you like it.

If it doesn't work, "Copy the error" gives you the text to send back. The guide is also in [docs/ai-scene-guide.md](docs/ai-scene-guide.md). WP MOTOR itself sends nothing to any AI.

## Good to know

- **Protected video** (Netflix and similar) can't be captured; Windows returns a black picture, so the cover is shown instead. The same goes for minimized windows.
- **Browser videos** can only be shown while their tab is in front, because browsers don't draw hidden tabs. Click the cover in the Now playing widget to bring the tab forward, or use picture-in-picture.
- **Temperatures** come from sensors that Windows can read without administrator rights. The CPU value is the mainboard's thermal zone, so it can differ from tools that read the CPU directly. If your PC doesn't report one, it isn't shown.
- **Weather** needs a location. Choose a city, or allow Windows location.

## Privacy

There is no telemetry and no account. The version check and automatic updates are off until you turn them on. Weather requests go to Open-Meteo with your location rounded to about 1 km. News and exchange rates are fetched only from the source you pick. See [PRIVACY.md](PRIVACY.md).

## Contributing

Bug reports, scenes and translations are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

[MIT](LICENSE). Third-party material is listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
