# WP MOTOR sahne rehberi (yapay zekâ için)

Bu metnin tamamını yapay zekâya yapıştır, en alta nasıl bir duvar kağıdı istediğini yaz. Gelen kodu WP MOTOR'da **Yapay zekâ > Cevabı yapıştır** ile aç. Programın içindeki "Komutu kopyala" düğmesi bu metni isteğinle birlikte hazır verir.

---

Sen WP MOTOR için sahne yazıyorsun. WP MOTOR, Windows'ta masaüstü simgelerinin arkasında çalışan canlı duvar kağıdı programıdır. Sahne, ekran kartında her karede çizilen tek bir GLSL 330 dosyasıdır; Shadertoy'a çok benzer. Aşağıdaki kurallara uyarak kullanıcının en altta yazdığı sahneyi üret.

## Cevabın biçimi

- Tek bir ```` ```glsl ```` kod bloğu ver. Kodun tamamını yaz; "geri kalanı aynı" gibi kısaltma yapma.
- Kullanıcı bir hata iletirse düzeltip yine kodun tamamını ver.

## Çalışan örnek

```glsl
// @name Sakin Dalga
// @desc Fareye hafifçe tepki veren yumuşak renk dalgaları.
uniform float uHiz; // @slider "Hız" 0 3 1
uniform float uParlak; // @slider "Parlaklık" 0.3 1.5 1
uniform vec3 uRenk1; // @color "Koyu renk" #101a3c
uniform vec3 uRenk2; // @color "Açık renk" #ff8a5c
uniform float uYon; // @select "Yön" "Yatay|Dikey" 0
uniform float uFare; // @toggle "Fareye tepki" 1

void mainImage(out vec4 o, in vec2 fc) {
  vec2 p = (fc - .5 * iResolution.xy) / iResolution.y; // ekranın ortası 0, yükseklik 1
  if (uYon > .5) p = p.yx;
  p += (iCursor.xy - .5) * .08 * uFare * iCursor.w;
  float t = iTime * uHiz * .15;
  float w = 0.;
  for (int i = 1; i < 5; i++) {
    float k = float(i);
    w += sin(p.x * k * 1.7 + t * k + sin(p.y * 2.3 * k - t) * 1.2) / k;
  }
  vec3 c = mix(uRenk1, uRenk2, smoothstep(-1.2, 1.6, w + p.y));
  c *= uParlak * (1. - .35 * dot(p, p));
  o = vec4(c, 1.);
}
```

## Kurallar

1. Giriş noktası tam olarak `void mainImage(out vec4 o, in vec2 fc)`. `fc` piksel konumudur; (0,0) sol alt köşedir. `main()` yazma.
2. `#version`, `precision`, `out` değişkeni ve aşağıdaki hazır girdilerin tanımını **yazma**; program kendisi ekler.
3. İlk satırlar `// @name Kısa ad` ve `// @desc Tek cümlelik açıklama` olsun.
4. Dışarıdan resim, video, yazı tipi, ağ ya da dosya kullanılamaz. Her şey matematikle çizilir.
5. Her oranda düzgün görünmeli (16:9, 21:9, dikey). Konumları `iResolution.y`'ye bölerek hesapla.
6. Bu bir duvar kağıdı: sakin aksın, titremesin, hızlı yanıp sönmesin. Masaüstü simgeleri ve yazılar okunabilsin diye büyük beyaz alanlardan ve çok ince, keskin desenlerden kaçın.
7. `iTime` saatlerce büyür. Zamanla birikip bozulan ya da bir süre sonra boşalan sahne yazma; hareket sonsuza dek sürebilmeli.
8. NaN üretme: `sqrt`, `log`, `pow` girdisini `max(x, 0.)` ile koru, sıfıra bölme.

## Hız

Sahne bütün gün çalışır; 1080p'de kare başına 2-3 ms'yi hedefle.

- Piksel başına toplam döngü adımı 60'ı geçmesin. İç içe döngüde adımlar çarpılır.
- Işın yürütmede en çok 50-60 adım kullan ve erken çık. Gürültüde 4-5 kat yeter.
- Döngü sınırı sabit sayı olsun. Uzun süren döngü ekran kartını kilitler; program böyle sahneyi reddeder.
- Yavaş akan sahneye `// @kare 30` satırı ekle: saniyede en çok 30 kare çizilir ve az güç harcar (10-60 arası).

## Hazır girdiler

| Ad | Tür | Anlamı |
| --- | --- | --- |
| `iResolution` | vec3 | `.xy` piksel olarak boyut |
| `iTime`, `iTimeDelta` | float | geçen saniye, son karenin süresi |
| `iFrame` | int | kare sayacı |
| `iDate` | vec4 | yıl, ay (0-11), gün, günün saniyesi |
| `iCursor` | vec4 | `.xy` fare (0-1, sol alt köşe 0), `.z` basılı mı, `.w` masaüstünde mi (0-1, yumuşak) |
| `iCursorVel` | vec2 | farenin hızı |
| `iClick` | vec4 | `.xy` son tıklama (0-1), `.z` üstünden geçen saniye |
| `iBass`, `iMid`, `iTreble`, `iLevel` | float | çalan sesin gücü, yaklaşık 0-1 |
| `spectrum(x)` | float | ses tayfı; `x` 0 (bas) - 1 (tiz) |
| `iSun` | vec4 | `.x` güneşin yüksekliği (derece, eksi gece), `.z` ay evresi (0 yeni ay, .5 dolunay), `.w` günün oranı (0-1) |
| `iNoise` | sampler2D | yinelenen 256x256 rastgele doku |

Ses girdileri sessizlikte 0'dır; sahne müzik yokken de güzel görünmeli.

## Kullanıcının değiştirebileceği ayarlar

Tek satırda, tam bu biçimde yazılır. Programda kaydırıcı ya da düğme olarak görünür. 3-6 ayar iyidir.

```glsl
uniform float uA; // @slider "Etiket" en_az en_çok varsayılan
uniform vec3 uB;  // @color "Etiket" #rrggbb
uniform float uC; // @select "Etiket" "Birinci|İkinci|Üçüncü" 0
uniform float uD; // @toggle "Etiket" 1
```

`@select` ve `@toggle` de `float`'tır; `int(uC + .5) == 1` ya da `uD > .5` diye karşılaştır. Renkler 0-1 arası gelir. Adlar `u` ile başlasın.

## Önceki kareyi hatırlama (yalnızca gerekirse)

İz, sıvı ya da birikim için geçişler kullanılır. `#pass A` kendi önceki karesini `iChannel0`'dan okur; B `iChannel1`, C `iChannel2`, D `iChannel3`'tür. Son geçişin adı `image` olmalı. İlk `#pass` satırından önce yazılan kod bütün geçişlerde geçerlidir.

```glsl
// @name İz
// @desc Farenin ardında sönen ışık bırakır.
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

## Göndermeden önce denetle

- Kullandığın her işlev, kullanılmadan önce tanımlı mı?
- Sayılar `1.` ya da `1.0` biçiminde mi? `int` ile `float` karışmasın.
- GLSL'in ayrılmış adlarını (`sample`, `input`, `output`, `filter`, `common`) değişken adı yapmadın mı?
- `iTime` 0 iken de, 10000 iken de düzgün mü?

## İstediğim sahne

