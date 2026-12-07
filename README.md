# QuickCut

**A tiny, fast video editor for Windows.** Cut, crop, slow down or speed up, add text, save as MP4. A single small exe, the heavy lifting is done by [FFmpeg](https://ffmpeg.org).

> **Beta:** this is the first version, please report problems in Issues.

## Features
- **Cut:** drag the purple handles on the timeline, or press `I` (start) and `O` (end) while previewing.
- **Crop** `C`: drag the area to keep.
- **Speed:** 0.25× to 4×. Audio keeps its pitch.
- **Text:** top, middle or bottom, with color and size. The preview matches the saved video.
- **Mute** `M`, play/pause with `Space`, step frame by frame with the arrow keys.
- **Save** `Ctrl+S` as MP4, with a progress bar.
- **Instant cuts:** if you only cut (no crop, text or speed change) and the start lands on a keyframe, the video is copied without re-encoding, so even an hour-long video is cut in a second or two. Otherwise it is re-encoded so the cut is frame-exact.
- English interface, Turkish when Windows is set to Turkish. Sharp on high-DPI screens, dark theme.

## Download
1. Get `QuickCut.exe` from the [Releases](../../releases) page.
2. QuickCut needs **ffmpeg.exe** next to it: download `ffmpeg-release-essentials.zip` from [gyan.dev](https://www.gyan.dev/ffmpeg/builds/), open it, and copy `bin\ffmpeg.exe` into the same folder as `QuickCut.exe`. (If FFmpeg is already on your PATH, this step is not needed.)
3. Double-click `QuickCut.exe`.

Windows may show an "unknown publisher" warning because the exe is not signed: click **More info → Run anyway**.

## Build it yourself
```powershell
& "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -nologo -codepage:65001 -target:winexe -out:QuickCut.exe -r:System.Windows.Forms.dll -r:System.Drawing.dll HizliVideo.cs Ui.cs
```

---

## Türkçe

**Windows için küçük ve hızlı video düzenleyici.** Kes, kırp, yavaşlat ya da hızlandır, yazı ekle, MP4 olarak kaydet. Asıl işi [FFmpeg](https://ffmpeg.org) yapar. Windows Türkçeyse arayüz Türkçe açılır.

> **Beta:** İlk sürüm. Sorun görürsen Issues'a yaz.

- **Kes:** Zaman çizgisindeki mor tutamakları sürükle ya da `I` (başlangıç) ve `O` (bitiş) tuşlarına bas.
- **Kırp** `C`, **hız** 0.25×–4× (ses incelmez), **yazı** (üst/orta/alt, renk, boyut), **sessiz** `M`, **oynat** `Boşluk`.
- **Kaydet** `Ctrl+S` ile MP4. Sadece kestiysen ve başlangıç bir anahtar kareye denk geliyorsa video yeniden işlenmez, saniyeler içinde biter; değilse kesim tam olsun diye yeniden işlenir.

**Kurulum:** [Releases](../../releases) sayfasından `QuickCut.exe`yi indir. [gyan.dev](https://www.gyan.dev/ffmpeg/builds/) adresinden `ffmpeg-release-essentials.zip`i indir, içindeki `bin\ffmpeg.exe`yi `QuickCut.exe` ile aynı klasöre koy ve çift tıkla.

## License / Lisans
MIT. FFmpeg is a separate program with its own license (LGPL/GPL) and is not included in this repository.
