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
- 29 hazır sahne; ayrıca kendi fotoğraf, GIF ve videoların için, her öğesinin kendi adı ve ayarları olan bir kitaplık
- Bütün ekranlara yayılan tek sahne ya da her ekranda başka bir sahne
- Kendi fotoğraflarının üstüne kar, sis, yağmur ya da yaprak
- Kendi süresi ve geçişi olan çalma listeleri
- Sahneyi günün vaktine, havaya, mevsime ya da açık uygulamaya göre seçen kurallar
- Doğrudan duvar kağıdında oynanan sekiz küçük oyun: Neon Yol'da trafikte makas atma, uzay sahnelerinde göktaşı vurma, ormanda ve deniz altında ışık toplama, kâğıt uçak uçurma, bambuların arasından kuş geçirme, tilkiyle koşup zıplama, sayılardan köstebekleri bulma, tilt
- [Kendi sahneni yapay zekâya yazdırma](docs/yapay-zeka-rehberi.md): ne istediğini yaz, hazır komutu bir sohbete ver, cevabı geri yapıştır
- Bir sahneyi tek bir `.wpsahne` dosyası olarak paylaşma
- Video sesi (başta kapalı) ve oynatma hızı
- Sahneyi resim olarak kaydetme, örneğin kilit ekranı için
- Canlı önizlemeli düzenleyici; tek geçişli Shadertoy shader'larının çoğu yapıştırılabilir

**Widget'lar**
- 22 tür: dijital ve analog saat, takvim, hava durumu, güneş ve ay, sistem, şu an çalan, şarkı sözü, yapılacaklar, alışkanlıklar, not, geri sayım, dünya saati, Windows kontrolleri, kısayollar, pil, bakım, odak sayacı, fotoğraf, zaman, haber başlıkları ve döviz
- Kaydedip aralarında geçebildiğin ve paylaşabildiğin düzenler
- İşleri işaretlemek, not yazmak, sesi ya da parlaklığı değiştirmek için uygulamayı açmak gerekmez
- "Şu an çalan" kapak, plak ve halka görünümlerine, ses dalgasına sahiptir; tarayıcında ya da oynatıcında açık olan videoyu gösterir
- Sistem widget'ı yükü, işlemci ve ekran kartı sıcaklığını, belleği ve ağı gösterir
- Bakım widget'ı belleği geçici olarak boşaltır, geçici dosyaları temizler; silmeden önce sorar
- Havaya tıklayınca konumunun tahmin sayfası, saate tıklayınca alarm, tarihe tıklayınca takvim açılır
- Otomatik hizalama, ayarlanabilir yazı boyutu, dört tema

**Uygulama**
- Duvar kağıdını ve widget'ları ekran ekran açıp kapatma
- Windows'un diline göre seçilen Türkçe ve İngilizce
- Açık ve koyu tema, ya da Windows'u izleme
- Fotoğraf ve videoyu sağ tık menüsünden duvar kağıdı yapma, WP MOTOR'u bunlar için varsayılan uygulama seçebilme
- Sistem tepsisinde durur, sağ tıkta hızlı işlemler sunar
- Uygulama kuralları: seçtiğin program açıkken duraklatma, belleği boşaltma ya da video sesini kısma
- Yüksek karşıtlık temaları ve ekran okuyucularla çalışma
- Her yerde çalışan klavye kısayolları ve boştayken sahneyi pencerelerin üstünde gösterme
- Bilgisayarı yormaz: masaüstüne dokunmazken 30 kare dolayında, üstünü örten pencerelerin arkasında 15 kareyle çalışır, pilde daha da yavaşlar. İstersen oralarda tamamen durur

![Duvar kağıdında sürüş oyunu](docs/game-tr.jpg)

| Galeri | Widget'lar |
| --- | --- |
| ![Galeri](docs/gallery-tr.jpg) | ![Widget düzenleme](docs/widgets-tr.jpg) |

## Kurulum

[Releases](../../releases) sayfasından `WP-MOTOR-Setup-<sürüm>.exe` dosyasını indirip çalıştır. Yalnızca senin kullanıcın için kurulur, yönetici izni istemez. Önceki sürümün ayarları korunur.

Kurmak istemezsen zip dosyasını indir, yazma iznin olan bir klasöre çıkar ve `WP MOTOR.exe` dosyasını çalıştır.

Kurulu kopya kendini güncelleyebilir: **Ayarlar > Hakkında > Yeni sürümü kendiliğinden kur**. Zip sürümü yalnızca haber verir.

Program imzalı olmadığı için Windows SmartScreen ilk açılışta uyarabilir. İstersen kendin derle, tek komut yeterli.

**Gerekenler:** 64 bit Windows 10 ya da 11, .NET Framework 4.8 (güncel Windows sürümlerinde vardır) ve OpenGL 3.3 destekleyen bir ekran kartı. "Şu an çalan" widget'ındaki canlı video için Windows 10 sürüm 1903 ya da sonrası gerekir.

Kaldırmak için Windows Ayarları > Uygulamalar'ı kullan. Zip sürümünde Ayarlar'dan "Windows açılınca başlat"ı ve sağ tık menüsünü kapat, tepsi simgesinden çık ve klasörü sil.

Fotoğraf ve videoların WP MOTOR ile açılması için Ayarlar > Genel'de "Windows'ta seç"e bas. Windows bu seçimi programların kendi başına yapmasına izin vermez.

**Düzgün açılmazsa:** iki başarısız açılıştan sonra ya da çizim art arda çökerse, başka bir sahne seçebilmen için duvar kağıdı ve widget'lar olmadan güvenli moda geçer. `"WP MOTOR.exe" --guvenli` ile kendin de böyle başlatabilirsin. Hatalar programın yanındaki `hata.txt` dosyasındadır.

## Derleme

```powershell
.\derle.ps1            # WP MOTOR.exe dosyasını derler
.\test.ps1             # birim testleri
.\test.ps1 -Sahneler   # her sahneyi ekran kartında da çizer
.\paketle.ps1          # kurulum programını ve zip'i hazırlar
```

PowerShell betik çalıştırmaya izin vermezse `powershell -ExecutionPolicy Bypass -File derle.ps1` kullan.

## Oynama

Oyunu olan sahnelerde ekranın alt ortasında bir düğme durur; Neon Yol'da arabaya da tıklayabilirsin. WASD ya da ok tuşlarıyla oynanır, boşluk ateş eder, kanat çırpar ya da zıplatır, P duraklatır, Esc çıkar. Köstebek bulmacası fareyle oynanır (sol tık kazar, sağ tık işaretler), kuş tıklamayla da kanat çırpar. Widget'ların görünür kalır. Başka bir pencereye geçince oyun duraklar. Düğmeleri Ayarlar > Genel'den gizleyebilirsin.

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

### Ya da yapay zekâya yazdır

1. "Yapay zekâ" sekmesinde ne görmek istediğini yaz ya da bir örnek seç.
2. "Komutu kopyala" düğmesine bas ve metni kullandığın sohbete yapıştır. İsteğin ve bütün kurallar içindedir.
3. Cevabın tamamını kopyala ve "Cevabı yapıştır" düğmesine bas. WP MOTOR kodu bulur, dener, önizlemesini gösterir ve istersen galeriye ekler.

Çalışmazsa "Hatayı kopyala" düğmesi, yapay zekâya geri göndereceğin metni verir. Rehber [docs/yapay-zeka-rehberi.md](docs/yapay-zeka-rehberi.md) dosyasında da var. WP MOTOR'un kendisi hiçbir yapay zekâya bir şey göndermez.

## Bilmekte yarar var

- **Korumalı video** (Netflix ve benzerleri) yakalanamaz; Windows siyah görüntü verir, bu yüzden kapak gösterilir. Simge durumuna küçültülmüş pencereler için de durum aynıdır.
- **Tarayıcıdaki video** yalnızca sekmesi öndeyken görünür, çünkü tarayıcılar arkadaki sekmeyi çizmez. "Şu an çalan" widget'ında kapağa tıklayınca o sekme öne gelir; pencere içinde pencere de işe yarar.
- **Sıcaklıklar**, Windows'un yönetici izni olmadan okuyabildiği algılayıcılardan gelir. İşlemci değeri anakartın ısı bölgesidir, işlemciyi doğrudan okuyan araçlardan farklı olabilir. Bilgisayarın bildirmiyorsa gösterilmez.
- **Hava durumu** için konum gerekir. Şehrini seç ya da Windows konumuna izin ver.

## Gizlilik

Kullanım bilgisi toplanmaz, hesap istenmez. Sürüm denetimi ve kendiliğinden güncelleme sen açana dek kapalıdır. Hava durumu için konumun yaklaşık 1 km'ye yuvarlanıp Open-Meteo'ya gönderilir. Haberler ve kurlar yalnızca senin seçtiğin kaynaktan alınır. Ayrıntılar: [PRIVACY.md](PRIVACY.md).

## Katkı

Hata bildirimi, sahne ve çeviri katkılarına açığız. Bkz. [CONTRIBUTING.md](CONTRIBUTING.md).

## Lisans

[MIT](LICENSE). Üçüncü taraf içerikler [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) dosyasındadır.
