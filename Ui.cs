// Ortak arayüz parçaları: keskin görüntü (yüksek DPI), Windows ikon yazı tipiyle ikonlar, koyu tema.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;

static class Ui
{
    public static readonly Color BG = Color.FromArgb(14, 14, 18), PANEL = Color.FromArgb(22, 22, 29), ITEM = Color.FromArgb(32, 32, 42),
        HOVER = Color.FromArgb(44, 44, 58), ACC = Color.FromArgb(124, 92, 255), TXT = Color.FromArgb(232, 232, 240), DIM = Color.FromArgb(138, 138, 160);

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int v);

    // Windows ekranı %125-150 büyütünce program bulanık görünmesin
    public static void InitDpi()
    {
        try { if (SetProcessDpiAwareness(2) == 0) return; } catch { }
        try { SetProcessDPIAware(); } catch { }
    }

    static float scale = 0;
    public static float S
    {
        get
        {
            if (scale == 0) using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            return scale;
        }
    }
    public static int Px(float v) { return (int)Math.Round(v * S); }
    // pencere ekrana sığsın
    public static Size StartSize(int w, int h)
    {
        var wa = Screen.PrimaryScreen.WorkingArea;
        return new Size(Math.Min(Px(w), wa.Width * 85 / 100), Math.Min(Px(h), wa.Height * 8 / 10));
    }

    static string iconFont;
    static string IconFont
    {
        get
        {
            if (iconFont != null) return iconFont;
            iconFont = "Segoe MDL2 Assets";
            using (var fc = new InstalledFontCollection())
                foreach (var f in fc.Families) if (f.Name == "Segoe Fluent Icons") { iconFont = f.Name; break; }
            return iconFont;
        }
    }

    // Windows'un kendi ikon yazı tipinden çizilmiş, her ekranda keskin ikon
    public static Bitmap Glyph(char code, float sizeDip, Color color)
    {
        int px = Px(sizeDip);
        var b = new Bitmap(px, px);
        using (var g = Graphics.FromImage(b))
        using (var f = new Font(IconFont, px * 0.78f, GraphicsUnit.Pixel))
        using (var br = new SolidBrush(color))
        {
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(code.ToString(), f, br, new RectangleF(0, 0, px, px), sf);
        }
        return b;
    }

    public static ToolStrip Bar()
    {
        var bar = new ToolStrip
        {
            BackColor = PANEL, ForeColor = TXT, GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(Px(8), Px(6), Px(8), Px(6)),
            Renderer = new Renderer(), ImageScalingSize = new Size(Px(20), Px(20)), CanOverflow = false
        };
        return bar;
    }

    public static ToolStripButton Btn(char glyph, string text, string key, EventHandler click, bool textUnder = true)
    {
        var b = new ToolStripButton(text)
        {
            ForeColor = TXT, Image = Glyph(glyph, 20, TXT), ImageScaling = ToolStripItemImageScaling.None,
            TextImageRelation = textUnder ? TextImageRelation.ImageAboveText : TextImageRelation.ImageBeforeText,
            DisplayStyle = text.Length > 0 ? ToolStripItemDisplayStyle.ImageAndText : ToolStripItemDisplayStyle.Image,
            ToolTipText = key.Length > 0 ? (text.Length > 0 ? text : "") + " (" + key + ")" : text,
            Padding = new Padding(Px(6), Px(3), Px(6), Px(3)), Margin = new Padding(Px(2), 0, Px(2), 0),
            Font = new Font("Segoe UI", 8.5f), AutoSize = true
        };
        if (textUnder && text.Length > 0) b.Width = Math.Max(b.Width, Px(56));
        b.Click += click;
        return b;
    }

    public static ToolStripSeparator Sep() { return new ToolStripSeparator { Margin = new Padding(Px(6), 0, Px(6), 0) }; }

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    public static Icon AppIcon(char glyph)
    {
        var bmp = new Bitmap(64, 64);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Round(new RectangleF(2, 2, 60, 60), 14)) using (var br = new SolidBrush(ACC)) g.FillPath(br, p);
            using (var ic = Glyph(glyph, 40f / S, Color.White)) g.DrawImage(ic, 32 - ic.Width / 2, 32 - ic.Height / 2);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    class Renderer : ToolStripProfessionalRenderer
    {
        public Renderer() : base(new Colors()) { RoundedEdges = false; }
        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var b = e.Item as ToolStripButton;
            bool on = b != null && b.Checked;
            if (!on && !e.Item.Selected) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Round(new RectangleF(0.5f, 0.5f, e.Item.Width - 1.5f, e.Item.Height - 1.5f), Px(7)))
            using (var br = new SolidBrush(on ? ACC : HOVER)) e.Graphics.FillPath(br, p);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? TXT : Color.FromArgb(85, 85, 100);
            base.OnRenderItemText(e);
        }
        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            if (e.Item.Enabled) { base.OnRenderItemImage(e); return; }
            var cm = new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.3f };
            var ia = new System.Drawing.Imaging.ImageAttributes(); ia.SetColorMatrix(cm);
            var r = e.ImageRectangle;
            e.Graphics.DrawImage(e.Image, r, 0, 0, e.Image.Width, e.Image.Height, GraphicsUnit.Pixel, ia);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int x = e.Item.Width / 2;
            using (var p = new Pen(Color.FromArgb(48, 48, 62))) e.Graphics.DrawLine(p, x, Px(6), x, e.Item.Height - Px(6));
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { if (e.ToolStrip is ToolStripDropDown) using (var p = new Pen(HOVER)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1); }
        protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected && !e.Item.Pressed) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Round(new RectangleF(0.5f, 0.5f, e.Item.Width - 1.5f, e.Item.Height - 1.5f), Px(7)))
            using (var br = new SolidBrush(HOVER)) e.Graphics.FillPath(br, p);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            using (var ic = Glyph('', 16, ACC)) e.Graphics.DrawImage(ic, e.ImageRectangle.X + (e.ImageRectangle.Width - ic.Width) / 2, e.ImageRectangle.Y + (e.ImageRectangle.Height - ic.Height) / 2);
        }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { using (var br = new SolidBrush(ITEM)) e.Graphics.FillRectangle(br, e.AffectedBounds); }
    }
    class Colors : ProfessionalColorTable
    {
        public override Color ToolStripGradientBegin { get { return PANEL; } }
        public override Color ToolStripGradientMiddle { get { return PANEL; } }
        public override Color ToolStripGradientEnd { get { return PANEL; } }
        public override Color ToolStripBorder { get { return PANEL; } }
        public override Color ToolStripDropDownBackground { get { return ITEM; } }
        public override Color MenuItemSelected { get { return HOVER; } }
        public override Color MenuItemBorder { get { return HOVER; } }
    }

    // ---- dil: Windows Türkçeyse Türkçe, değilse İngilizce ----
    // İstenirse ortam değişkeniyle zorlanabilir: QUICK_LANG=en ya da tr
    public static readonly bool TR = (Environment.GetEnvironmentVariable("QUICK_LANG") ?? System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) == "tr";
    static readonly System.Collections.Generic.Dictionary<string, string> EN = new System.Collections.Generic.Dictionary<string, string>
    {
        { "Hızlı Görsel", "QuickPic" },
        { "Hızlı Görsel: ", "QuickPic: " },
        { "Hızlı Video", "QuickCut" },
        { "Hızlı Video: ", "QuickCut: " },
        { "Aç", "Open" },
        { "Kaydet", "Save" },
        { "Renk", "Color" },
        { "Kalınlık", "Size" },
        { "Geri al", "Undo" },
        { "İleri al", "Redo" },
        { "Uzaklaş", "Zoom out" },
        { "Yakınlaş", "Zoom in" },
        { "Sığdır", "Fit" },
        { "Kalem", "Pen" },
        { "Silgi", "Eraser" },
        { "Metin", "Text" },
        { "Kırp", "Crop" },
        { "Kalacak alanı sürükle, sonra Kırp düğmesine ya da Enter'a bas", "Drag the area to keep, then click Crop or press Enter" },
        { "Yazmak istediğin yere tıkla, yaz, Enter'a bas", "Click where you want the text, type, press Enter" },
        { "Görseller|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff|Tüm dosyalar|*.*", "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff|All files|*.*" },
        { "Bu dosya açılamadı. (WebP gibi bazı türleri Windows desteklemeyebilir.)", "This file could not be opened. (Windows may not support some formats such as WebP.)" },
        { "Kaydedildi: ", "Saved: " },
        { "Bir görsel sürükle, Ctrl+V ile yapıştır ya da Ctrl+O ile aç", "Drag an image here, paste with Ctrl+V or open with Ctrl+O" },
        { "Kırpıldı (", "Cropped (" },
        { "Panodaki görsel açıldı", "Opened the image from the clipboard" },
        { "Sıfırla", "Reset" },
        { "Kırpmayı sıfırla", "Reset crop" },
        { "Hız", "Speed" },
        { "Ses", "Sound" },
        { "Sessiz", "Muted" },
        { "Videoya yazı", "Text on video" },
        { "Yazı rengi", "Text color" },
        { "Konum", "Position" },
        { "Üstte", "Top" },
        { "Ortada", "Middle" },
        { "Altta", "Bottom" },
        { "Boyut", "Size" },
        { "Küçük", "Small" },
        { "Orta", "Medium" },
        { "Büyük", "Large" },
        { "Oynat", "Play" },
        { "Durdur", "Pause" },
        { "Boşluk", "Space" },
        { "Başı buradan", "Start here" },
        { "Sonu burası", "End here" },
        { "Kaydet (MP4)", "Save (MP4)" },
        { "FFmpeg bulunamadı: ffmpeg.exe dosyasını bu programın yanına koy.", "FFmpeg not found: put ffmpeg.exe next to this program." },
        { "Bir video sürükle ya da Ctrl+O ile aç", "Drag a video here or open with Ctrl+O" },
        { "Videolar|*.mp4;*.mov;*.mkv;*.webm;*.avi;*.m4v;*.wmv;*.flv;*.ts|Tüm dosyalar|*.*", "Videos|*.mp4;*.mov;*.mkv;*.webm;*.avi;*.m4v;*.wmv;*.flv;*.ts|All files|*.*" },
        { "Bu dosya video olarak açılamadı.", "This file could not be opened as a video." },
        { "FFmpeg bulunamadı: ffmpeg.exe'yi bu programın yanına koy", "FFmpeg not found: put ffmpeg.exe next to this program" },
        { "Videoda kalacak alanı sürükle, bitince Enter ya da tekrar Kırp", "Drag the area to keep, then press Enter or Crop again" },
        { "Orijinal dosyanın üzerine yazılamaz, başka bir ad seç.", "Can't overwrite the original file, choose another name." },
        { "Kaydediliyor…", "Saving…" },
        { "Kaydediliyor… %", "Saving… %" },
        { "Kaydedilemedi", "Could not save" },
        { "Kaydedilemedi.\n\n", "Could not save.\n\n" },
        { "   |   seçili: ", "   |   selected: " },
        { "   |   kırpılmış: ", "   |   cropped: " },
        { "FFmpeg bulunamadı. ffmpeg.exe dosyasını HizliVideo.exe\'nin yanına koy.\n\nİndirme: https://www.gyan.dev/ffmpeg/builds/ (ffmpeg-release-essentials.zip → bin\ffmpeg.exe)", "FFmpeg not found. Put ffmpeg.exe next to HizliVideo.exe.\n\nDownload: https://www.gyan.dev/ffmpeg/builds/ (ffmpeg-release-essentials.zip → bin\ffmpeg.exe)" }
    };
    public static string T(string tr) { string en; return TR || !EN.TryGetValue(tr, out en) ? tr : en; }

    public static class G
    {
        // Segoe MDL2 / Fluent ikon kodları
        public const char Open = '', Save = '', Pen = '', Eraser = '', Text = '', Crop = '',
            Color = '', Undo = '', Redo = '', Play = '', Pause = '', Volume = '', Mute = '',
            In = '', Out = '', Reset = '', Photo = '', Video = '', Export = '', Speed = '';
    }
}
