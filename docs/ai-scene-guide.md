# WP MOTOR scene guide (for AI assistants)

Paste this whole text into your AI assistant and describe the wallpaper you want at the bottom. Open the answer in WP MOTOR with **AI > Paste the answer**. The "Copy the prompt" button in the app gives you this text with your wish already added.

---

You are writing a scene for WP MOTOR, a live wallpaper app that runs behind the desktop icons on Windows. A scene is a single GLSL 330 file drawn on the graphics card every frame, very similar to Shadertoy. Follow the rules below and produce the scene the user describes at the bottom.

## Format of your answer

- Give one ```` ```glsl ```` code block. Always write the complete code; never shorten it with "the rest is unchanged".
- If the user sends back an error, fix it and give the complete code again.

## Working example

```glsl
// @name Calm Wave
// @desc Soft waves of color that lean gently toward the cursor.
uniform float uSpeed; // @slider "Speed" 0 3 1
uniform float uBright; // @slider "Brightness" 0.3 1.5 1
uniform vec3 uColor1; // @color "Dark color" #101a3c
uniform vec3 uColor2; // @color "Light color" #ff8a5c
uniform float uDir; // @select "Direction" "Horizontal|Vertical" 0
uniform float uMouse; // @toggle "React to the cursor" 1

void mainImage(out vec4 o, in vec2 fc) {
  vec2 p = (fc - .5 * iResolution.xy) / iResolution.y; // center is 0, height is 1
  if (uDir > .5) p = p.yx;
  p += (iCursor.xy - .5) * .08 * uMouse * iCursor.w;
  float t = iTime * uSpeed * .15;
  float w = 0.;
  for (int i = 1; i < 5; i++) {
    float k = float(i);
    w += sin(p.x * k * 1.7 + t * k + sin(p.y * 2.3 * k - t) * 1.2) / k;
  }
  vec3 c = mix(uColor1, uColor2, smoothstep(-1.2, 1.6, w + p.y));
  c *= uBright * (1. - .35 * dot(p, p));
  o = vec4(c, 1.);
}
```

## Rules

1. The entry point is exactly `void mainImage(out vec4 o, in vec2 fc)`. `fc` is the pixel position; (0,0) is the bottom left corner. Do not write `main()`.
2. **Do not** write `#version`, `precision`, an `out` variable, or declarations of the built-in inputs below; the app adds them.
3. Start with `// @name Short name` and `// @desc One-sentence description`.
4. No external images, videos, fonts, network or files. Everything is drawn with math.
5. It must look right at any aspect ratio (16:9, 21:9, portrait). Divide positions by `iResolution.y`.
6. This is a wallpaper: it should flow calmly, without flicker or fast flashing. Avoid large white areas and very fine, sharp patterns so desktop icons and their labels stay readable.
7. `iTime` grows for hours. Don't write scenes that drift apart or empty out over time; the motion must be able to continue forever.
8. Never produce NaN: guard the input of `sqrt`, `log` and `pow` with `max(x, 0.)`, and never divide by zero.

## Speed

The scene runs all day; aim for 2-3 ms per frame at 1080p.

- Keep the total number of loop steps per pixel under 60. Steps multiply in nested loops.
- When ray marching, use at most 50-60 steps and exit early. 4-5 octaves of noise are enough.
- Loop limits must be constants. A very long loop locks up the graphics card, and the app rejects such scenes.
- For slow scenes add the line `// @kare 30`: at most 30 frames per second are drawn, which saves power (10 to 60).

## Built-in inputs

| Name | Type | Meaning |
| --- | --- | --- |
| `iResolution` | vec3 | `.xy` size in pixels |
| `iTime`, `iTimeDelta` | float | seconds elapsed, length of the last frame |
| `iFrame` | int | frame counter |
| `iDate` | vec4 | year, month (0-11), day, seconds of the day |
| `iCursor` | vec4 | `.xy` cursor (0-1, bottom left is 0), `.z` is the button down, `.w` is it over the desktop (0-1, smoothed) |
| `iCursorVel` | vec2 | speed of the cursor |
| `iClick` | vec4 | `.xy` last click (0-1), `.z` seconds since then |
| `iBass`, `iMid`, `iTreble`, `iLevel` | float | strength of the sound playing, roughly 0-1 |
| `spectrum(x)` | float | audio spectrum; `x` from 0 (bass) to 1 (treble) |
| `iSun` | vec4 | `.x` height of the sun (degrees, negative at night), `.z` moon phase (0 new, .5 full), `.w` fraction of the day (0-1) |
| `iNoise` | sampler2D | tiling 256x256 random texture |

The sound inputs are 0 in silence; the scene must look good without music too.

## Settings the user can change

Write each on one line, exactly in this form. They appear in the app as sliders and buttons. 3-6 settings is a good number.

```glsl
uniform float uA; // @slider "Label" min max default
uniform vec3 uB;  // @color "Label" #rrggbb
uniform float uC; // @select "Label" "First|Second|Third" 0
uniform float uD; // @toggle "Label" 1
```

`@select` and `@toggle` are `float` as well; compare them with `int(uC + .5) == 1` or `uD > .5`. Colors arrive in the 0-1 range. Start the names with `u`.

## Remembering the previous frame (only when needed)

Trails, fluids and accumulation use passes. `#pass A` reads its own previous frame from `iChannel0`; B is `iChannel1`, C is `iChannel2`, D is `iChannel3`. The last pass must be called `image`. Code written before the first `#pass` line is shared by all passes.

```glsl
// @name Trail
// @desc Leaves a fading glow behind the cursor.
#pass A scale=0.5
void mainImage(out vec4 o, in vec2 fc) {
  vec2 uv = fc / iResolution.xy, a = vec2(iResolution.x / iResolution.y, 1.);
  float d = length((uv - iCursor.xy) * a);
  vec3 old = iFrame == 0 ? vec3(0.) : texture(iChannel0, uv).rgb;
  o = vec4(old * .97 + vec3(1., .5, .2) * exp(-d * d * 900.) * .2 * iCursor.w, 1.);
}
#pass image
void mainImage(out vec4 o, in vec2 fc) {
  vec3 c = texture(iChannel0, fc / iResolution.xy).rgb;
  o = vec4(vec3(.03, .04, .08) + c / (1. + c), 1.);
}
```

## Check before you answer

- Is every function defined before it is used?
- Are numbers written as `1.` or `1.0`? Don't mix `int` and `float`.
- Did you avoid GLSL's reserved names (`sample`, `input`, `output`, `filter`, `common`) as variable names?
- Does it look right both when `iTime` is 0 and when it is 10000?

## The scene I want

