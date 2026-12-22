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
- Submit only work you wrote or whose license allows it, and name the source in a comment.
- Check it with `.\test.ps1 -Sahneler`.

## Where things are

| Path | Contents |
| --- | --- |
| `src/Engine*.cs`, `src/Scene.cs` | Rendering loop, scenes, widget compositing |
| `src/Host.cs`, `src/Masaustu.cs`, `src/Masa.cs` | Desktop window, clicks and typing on the desktop |
| `src/Arac.cs`, `src/Cizim.cs`, `src/Yazi.cs` | Widget kinds, drawing, text sizing |
| `src/Muzik.cs`, `src/Yakala.cs`, `src/Bolge.cs` | Now playing, window capture, finding the video |
| `src/Oyun.cs`, `src/EngineOyun.cs`, `src/OyunPencere.cs` | Game rules, game drawing and buttons, keyboard. A scene gets a game with `// @oyun surus`, `goktasi` or `isik` |
| `src/Kayit.cs`, `kurulum/` | File types and default app, installer |
| `src/Arayuz.cs`, `src/*Sayfa.cs`, `src/Tepsi.cs`, `src/pencere.xaml` | App window, settings, tray menu |
| `araclar/simge.ps1` | Draws the logo and the icon |
| `tests/Testler.cs` | Unit tests |

## Releases

Update `AssemblyVersion` and `CHANGELOG.md`, then push a tag such as `v1.1.0`. The workflow builds, tests and publishes the zip.
