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
- 20 built-in scenes, plus one for your own photo and one for your own video
- Automatic change on a timer or by time of day, optionally limited to your favorites
- Three small games you play right on the wallpaper: weave through traffic on Neon Road, shoot asteroids in the space scenes, collect lights in the forest and under the sea
- A built-in editor with live preview; most single-pass Shadertoy shaders can be pasted in

**Widgets**
- 15 kinds: digital and analog clock, calendar, weather, sun and moon, system, now playing, to-do, note, countdown, world clock, Windows controls, focus timer, photo and time progress
- Tick tasks, write notes, change the volume or the brightness without opening the app
- Now playing has cover, vinyl and ring looks, a sound wave, and shows the video that is playing in your browser or player
- The system widget shows load, CPU and graphics temperature, memory and network
- Click the weather for the forecast page of your location, the clock for alarms, the date for your calendar
- Automatic alignment, adjustable text size, four themes

**The app**
- Turn wallpaper and widgets on or off for each display
- English and Turkish, picked from your Windows language
- Light and dark theme, or follow Windows
- Set a photo or video as wallpaper from its right-click menu, or make WP MOTOR the default app for them
- Lives in the system tray, with quick actions on right-click
- Slows down on battery and behind full-screen windows, and can pause there completely

![Driving game on the wallpaper](docs/game-en.jpg)

| Gallery | Widgets |
| --- | --- |
| ![Gallery](docs/gallery-en.jpg) | ![Widget editor](docs/widgets-en.jpg) |

## Install

Download `WP-MOTOR-Setup-<version>.exe` from [Releases](../../releases) and run it. It installs for your user only and doesn't ask for administrator rights. Settings from an earlier version are kept.

Prefer not to install? Download the zip instead, extract it anywhere you can write to and run `WP MOTOR.exe`.

The program is not code-signed, so Windows SmartScreen may warn you the first time. If you prefer, build it yourself; it takes one command.

**Requirements:** 64-bit Windows 10 or 11, .NET Framework 4.8 (included in current Windows versions) and a graphics card with OpenGL 3.3. Live video in the Now playing widget needs Windows 10 version 1903 or later.

To uninstall, use Windows Settings > Apps. For the zip version, turn off "Start with Windows" and the right-click menu in Settings, exit from the tray icon and delete the folder.

To open photos and videos with WP MOTOR by default, press "Choose in Windows" under Settings > General. Windows doesn't let programs make this choice for you.

## Build

```powershell
.\derle.ps1            # builds WP MOTOR.exe
.\test.ps1             # unit tests
.\test.ps1 -Sahneler   # also renders every scene on your GPU
.\paketle.ps1          # makes the installer and the zip
```

If PowerShell refuses to run scripts, use `powershell -ExecutionPolicy Bypass -File derle.ps1`.

## Play

Scenes with a game show a button at the bottom center of the display; on Neon Road you can also click the car. Use WASD or the arrow keys, Space to fire, P to pause and Esc to quit. Your widgets stay visible. The game pauses when you switch to another window. You can hide the buttons under Settings > General.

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

## Good to know

- **Protected video** (Netflix and similar) can't be captured; Windows returns a black picture, so the cover is shown instead. The same goes for minimized windows.
- **Browser videos** can only be shown while their tab is in front, because browsers don't draw hidden tabs. Click the cover in the Now playing widget to bring the tab forward, or use picture-in-picture.
- **Temperatures** come from sensors that Windows can read without administrator rights. The CPU value is the mainboard's thermal zone, so it can differ from tools that read the CPU directly. If your PC doesn't report one, it isn't shown.
- **Weather** needs a location. Choose a city, or allow Windows location.

## Privacy

There is no telemetry and no account. Weather requests go to Open-Meteo with your location rounded to about 1 km. See [PRIVACY.md](PRIVACY.md).

## Contributing

Bug reports, scenes and translations are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

[MIT](LICENSE). Third-party material is listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
