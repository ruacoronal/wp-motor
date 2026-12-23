# Contributing

Issues and pull requests are welcome in English or Turkish.

## Set up

You need Windows 10 or 11 and nothing else. Run `.\derle.ps1` to build and `.\test.ps1` to test. The build treats warnings as errors.

## Rules of the code base

- **C# 5 only.** The compiler that ships with Windows does not know newer syntax: no `$""`, `?.`, `nameof`, `out var` or expression-bodied members.
- **No packages.** Use the .NET Framework, Win32, WinRT and OpenGL.
- APIs that older Windows versions lack must fail quietly.
- Comments and commit messages may be in Turkish or English.
- Lines stay under 150 characters, except shader code.

## Text and translations

Turkish text in the source is the key. Wrap it as `L.T("...")` and add the English text to `dil/en.json`. Tests fail if a translation is missing or unused.

## Scenes

- One `.glsl` file per scene in `sahneler`, with `@name`, `@desc`, `@tag` and `@order` lines at the top.
- Add `// @kare 30` (10 to 60) if the scene moves slowly; it then draws no more frames than that.
- `docs/ai-scene-guide.md` describes every input and rule in one page. It and `docs/yapay-zeka-rehberi.md` are built into the program, so keep both in step with the engine.
- Submit only work you wrote or whose license allows it, and name the source in a comment.
- Check it with `.\test.ps1 -Sahneler`.

## Where things are

| Path | Contents |
| --- | --- |
| `src/Engine*.cs`, `src/Scene.cs` | Rendering loop, scenes, widget compositing |
| `src/Media.cs`, `src/Ses.cs`, `src/Resim.cs` | Photo, GIF and video decoding, video sound, saving a scene as an image |
| `src/Settings.cs`, `src/Kitaplik.cs` | Settings file and backups, personal library |
| `src/Liste.cs`, `src/EngineListe.cs` | Playlists, transitions, scene rules |
| `src/EngineBosta.cs`, `src/Kisa.cs` | Idle display, global shortcuts |
| `src/Paket.cs`, `src/YapayZeka.cs` | Scene packages and the separate trial process, AI guide and reading the answer |
| `src/Duzen.cs` | Widget layouts |
| `src/Veri.cs`, `src/Soz.cs`, `src/Pil.cs`, `src/Kisayol.cs` | RSS and exchange rates, lyrics, battery levels, shortcut icons |
| `src/Bellek.cs` | Gives memory back to Windows after startup and after the window closes |
| `src/Bakim.cs`, `src/BakimSayfa.cs` | Frees up memory and cleans up files; deleting is limited to the fixed places listed there |
| `src/Kural.cs`, `src/Ekran.cs`, `src/Surum.cs` | App rules, lasting display names, version check |
| `src/Gunluk.cs`, `src/Bildirim.cs` | Error log and safe start, notices |
| `src/Host.cs`, `src/Masaustu.cs`, `src/Masa.cs` | Desktop window, clicks and typing on the desktop |
| `src/Arac.cs`, `src/Cizim.cs`, `src/CizimYeni.cs`, `src/Yazi.cs` | Widget kinds, drawing, text sizing |
| `src/Muzik.cs`, `src/Yakala.cs`, `src/Bolge.cs` | Now playing, window capture, finding the video |
| `src/Oyun*.cs`, `src/EngineOyun.cs` | Game rules, game drawing and buttons. A scene gets one or more games with `// @oyun surus`, `goktasi`, `isik`, `ucak`, `kus`, `tilki`, `kostebek` or `tilt`. Games must be original: own name, characters, art and levels |
| `src/Kayit.cs`, `kurulum/` | File types and default app, installer |
| `src/Arayuz.cs`, `src/*Sayfa.cs`, `src/Tepsi.cs`, `src/pencere.xaml` | App window, settings, tray menu |
| `src/KucukResim.cs` | Gallery thumbnails: which cards are visible, compressed store for the rest |
| `araclar/simge.ps1` | Draws the logo and the icon |
| `araclar/surum-denetle.ps1` | Checks that a release tag matches `AssemblyVersion` |
| `tests/` | Unit tests; `DayanimTestleri.cs` covers damaged files, recovery and the library, `OzellikTestleri.cs` playlists, rules, layouts, packages, frame rates and the AI guide, `ArayuzTestleri.cs` the parts of the window that work without showing it, `GuncellemeTestleri.cs` the updater without network access. `MotorTestleri.cs` runs the real engine on two hidden windows and is skipped without OpenGL 3.3, as on GitHub's build machines |

## Releases

Update `AssemblyVersion` and `CHANGELOG.md`, then push a tag such as `v1.2.0`. The workflow stops if the tag and `AssemblyVersion` differ; otherwise it builds, tests and publishes the installer and the zip. Installed copies with automatic updates pick it up within a day, so keep the asset name `WP-MOTOR-Setup-<version>.exe`: the updater looks for exactly that.
