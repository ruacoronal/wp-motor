<div align="center">
<img src="docs/yazi.png" width="460" alt="WP MOTOR logosu">

# WP MOTOR

Windows için ekran kartında çizilen canlı duvar kağıtları ve masaüstü widget'ları.

[English](README.md) · **Türkçe**
</div>

![Widget'lı masaüstü](docs/desktop-tr.jpg)

WP MOTOR, masaüstü simgelerinin arkasına hareketli sahneler çizer. Sahneler video değil GLSL shader'ıdır; bu yüzden fareye, müziğe ve güneşin gerçek konumuna tepki verebilir. Üstlerinde, doğrudan masaüstünde tıklayıp yazabildiğin ve sürükleyebildiğin widget'lar durur.

1 MB'ın altında tek bir küçük programdır. Windows ile gelen C# derleyicisiyle derlenir, hiçbir pakete bağlı değildir.

## Özellikler

**Sahneler**
- 20 hazır sahne; ayrıca kendi fotoğrafın ve kendi videon için birer sahne
- Belirli aralıklarla ya da günün saatine göre kendiliğinden değişme, istersen yalnızca favoriler arasında
- Doğrudan duvar kağıdında oynanan üç küçük oyun: Neon Yol'da trafikte makas atma, uzay sahnelerinde göktaşı vurma, ormanda ve deniz altında ışık toplama
- Canlı önizlemeli düzenleyici; tek geçişli Shadertoy shader'larının çoğu yapıştırılabilir

**Widget'lar**
- 15 tür: dijital ve analog saat, takvim, hava durumu, güneş ve ay, sistem, şu an çalan, yapılacaklar, not, geri sayım, dünya saati, Windows kontrolleri, odak sayacı, fotoğraf ve zaman
- İşleri işaretlemek, not yazmak, sesi ya da parlaklığı değiştirmek için uygulamayı açmak gerekmez
- "Şu an çalan" kapak, plak ve halka görünümlerine, ses dalgasına sahiptir; tarayıcında ya da oynatıcında açık olan videoyu gösterir
- Sistem widget'ı yükü, işlemci ve ekran kartı sıcaklığını, belleği ve ağı gösterir
- Havaya tıklayınca konumunun tahmin sayfası, saate tıklayınca alarm, tarihe tıklayınca takvim açılır
- Otomatik hizalama, ayarlanabilir yazı boyutu, dört tema

**Uygulama**
- Duvar kağıdını ve widget'ları ekran ekran açıp kapatma
- Windows'un diline göre seçilen Türkçe ve İngilizce
- Açık ve koyu tema, ya da Windows'u izleme
- Fotoğraf ve videoyu sağ tık menüsünden duvar kağıdı yapma, WP MOTOR'u bunlar için varsayılan uygulama seçebilme
- Sistem tepsisinde durur, sağ tıkta hızlı işlemler sunar
- Pilde ve tam ekran pencerelerin arkasında yavaşlar, istersen tamamen durur

![Duvar kağıdında sürüş oyunu](docs/game-tr.jpg)

| Galeri | Widget'lar |
| --- | --- |
| ![Galeri](docs/gallery-tr.jpg) | ![Widget düzenleme](docs/widgets-tr.jpg) |

## Kurulum

[Releases](../../releases) sayfasından `WP-MOTOR-Setup-<sürüm>.exe` dosyasını indirip çalıştır. Yalnızca senin kullanıcın için kurulur, yönetici izni istemez. Önceki sürümün ayarları korunur.

Kurmak istemezsen zip dosyasını indir, yazma iznin olan bir klasöre çıkar ve `WP MOTOR.exe` dosyasını çalıştır.

Program imzalı olmadığı için Windows SmartScreen ilk açılışta uyarabilir. İstersen kendin derle, tek komut yeterli.

**Gerekenler:** 64 bit Windows 10 ya da 11, .NET Framework 4.8 (güncel Windows sürümlerinde vardır) ve OpenGL 3.3 destekleyen bir ekran kartı. "Şu an çalan" widget'ındaki canlı video için Windows 10 sürüm 1903 ya da sonrası gerekir.

Kaldırmak için Windows Ayarları > Uygulamalar'ı kullan. Zip sürümünde Ayarlar'dan "Windows açılınca başlat"ı ve sağ tık menüsünü kapat, tepsi simgesinden çık ve klasörü sil.

Fotoğraf ve videoların WP MOTOR ile açılması için Ayarlar > Genel'de "Windows'ta seç"e bas. Windows bu seçimi programların kendi başına yapmasına izin vermez.

## Derleme

```powershell
.\derle.ps1            # WP MOTOR.exe dosyasını derler
.\test.ps1             # birim testleri
.\test.ps1 -Sahneler   # her sahneyi ekran kartında da çizer
.\paketle.ps1          # kurulum programını ve zip'i hazırlar
```

PowerShell betik çalıştırmaya izin vermezse `powershell -ExecutionPolicy Bypass -File derle.ps1` kullan.

## Oynama

Oyunu olan sahnelerde ekranın alt ortasında bir düğme durur; Neon Yol'da arabaya da tıklayabilirsin. WASD ya da ok tuşlarıyla oynanır, boşluk ateş eder, P duraklatır, Esc çıkar. Widget'ların görünür kalır. Başka bir pencereye geçince oyun duraklar. Düğmeleri Ayarlar > Genel'den gizleyebilirsin.

## Sahne yazma

`sahneler` klasörüne bir `.glsl` dosyası koy ya da düzenleyicide Yeni sahne'ye bas:

```glsl
// @name Benim sahnem
uniform float uHiz; // @slider "Hız" 0 3 1
uniform vec3 uRenk; // @color "Renk" #ff8a3c

void mainImage(out vec4 o, in vec2 p) {
  vec2 uv = p / iResolution.xy;
  o = vec4(uRenk * (.5 + .5 * sin(uv.x * 6. + iTime * uHiz)), 1.);
}
```

Açıklaması olan uniform'lar uygulamada ayar olarak görünür. `iCursor`, `iBass`, `spectrum(x)` ve `iSun` gibi ek girdiler düzenleyicinin yan panelinde yazar.

## Bilmekte yarar var

- **Korumalı video** (Netflix ve benzerleri) yakalanamaz; Windows siyah görüntü verir, bu yüzden kapak gösterilir. Simge durumuna küçültülmüş pencereler için de durum aynıdır.
- **Tarayıcıdaki video** yalnızca sekmesi öndeyken görünür, çünkü tarayıcılar arkadaki sekmeyi çizmez. "Şu an çalan" widget'ında kapağa tıklayınca o sekme öne gelir; pencere içinde pencere de işe yarar.
- **Sıcaklıklar**, Windows'un yönetici izni olmadan okuyabildiği algılayıcılardan gelir. İşlemci değeri anakartın ısı bölgesidir, işlemciyi doğrudan okuyan araçlardan farklı olabilir. Bilgisayarın bildirmiyorsa gösterilmez.
- **Hava durumu** için konum gerekir. Şehrini seç ya da Windows konumuna izin ver.

## Gizlilik

Kullanım bilgisi toplanmaz, hesap istenmez. Hava durumu için konumun yaklaşık 1 km'ye yuvarlanıp Open-Meteo'ya gönderilir. Ayrıntılar: [PRIVACY.md](PRIVACY.md).

## Katkı

Hata bildirimi, sahne ve çeviri katkılarına açığız. Bkz. [CONTRIBUTING.md](CONTRIBUTING.md).

## Lisans

[MIT](LICENSE). Üçüncü taraf içerikler [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) dosyasındadır.
