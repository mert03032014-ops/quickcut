// Hızlı Video: küçük, hızlı video düzenleyici (Windows). İşi FFmpeg yapar.
// Kes (I/O), kırp (C), yavaşlat/hızlandır, yazı ekle, sesi kapat, MP4 olarak kaydet (Ctrl+S).
// ffmpeg.exe bu programın yanında ya da PATH'te olmalı.
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Threading;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class Surface : Panel { public Surface() { DoubleBuffered = true; ResizeRedraw = true; } }

class HizliVideo : Form
{
    static readonly Color BG = Ui.BG, PANEL = Ui.PANEL, ACC = Ui.ACC, TXT = Ui.TXT, DIM = Ui.DIM;
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;

    string ffmpeg, path;
    double dur, a, b, pos, fps = 30;
    int vw, vh;
    bool hasAudio, cropMode, playing, exporting;
    Rectangle? crop;
    Point? dragStart;
    Bitmap frame;
    int frameJob;
    Process player;

    readonly Surface view = new Surface(), tl = new Surface();
    readonly ToolStrip bar = Ui.Bar();
    ToolStripButton cropBtn, muteBtn, playBtn, expBtn, inBtn, outBtn;
    int speedIdx = 3, posIdx = 2, sizeIdx = 1;
    readonly ToolStripTextBox text = new ToolStripTextBox { Width = Ui.Px(190) };
    ToolStripButton colorBtn;
    Color tcolor = Color.White;
    bool muted;
    readonly Label status = new Label { Dock = DockStyle.Bottom, Height = Ui.Px(26), ForeColor = DIM, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(Ui.Px(12), 0, 0, 0) };
    readonly ProgressBar prog = new ProgressBar { Dock = DockStyle.Bottom, Height = Ui.Px(6), Visible = false };
    readonly System.Windows.Forms.Timer seekTimer = new System.Windows.Forms.Timer { Interval = 40 };
    string tlDrag;
    double pendingSeek = -1;

    HizliVideo()
    {
        Text = Ui.T("Hızlı Video"); ClientSize = Ui.StartSize(1200, 780); BackColor = BG; ForeColor = TXT;
        Font = new Font("Segoe UI", 9.5f); KeyPreview = true; AllowDrop = true; StartPosition = FormStartPosition.CenterScreen;
        Icon = Ui.AppIcon(Ui.G.Video);

        bar.Items.Add(Ui.Btn(Ui.G.Open, Ui.T("Aç"), "Ctrl+O", (s, e) => OpenDialog()));
        bar.Items.Add(Ui.Sep());
        cropBtn = Ui.Btn(Ui.G.Crop, Ui.T("Kırp"), "C", (s, e) => SetCrop(!cropMode)); bar.Items.Add(cropBtn);
        bar.Items.Add(Ui.Btn(Ui.G.Reset, Ui.T("Sıfırla"), Ui.T("Kırpmayı sıfırla"), (s, e) => { crop = null; view.Invalidate(); UpdateStatus(); }));
        bar.Items.Add(Ui.Sep());
        bar.Items.Add(Choice(Ui.G.Speed, Ui.T("Hız"), new[] { "0.25×", "0.5×", "0.75×", "1×", "1.5×", "2×", "4×" }, speedIdx, i => { speedIdx = i; tl.Invalidate(); UpdateStatus(); }));
        muteBtn = Ui.Btn(Ui.G.Volume, Ui.T("Ses"), "M", (s, e) => ToggleMute()); bar.Items.Add(muteBtn);
        bar.Items.Add(Ui.Sep());
        text.BackColor = Ui.ITEM; text.ForeColor = TXT; text.BorderStyle = BorderStyle.FixedSingle; text.Font = new Font("Segoe UI", 10f);
        text.TextChanged += (s, e) => view.Invalidate();
        bar.Items.Add(new ToolStripLabel(Ui.Glyph(Ui.G.Text, 20, DIM)) { ToolTipText = Ui.T("Videoya yazı"), ImageScaling = ToolStripItemImageScaling.None }); bar.Items.Add(text);
        colorBtn = Ui.Btn(Ui.G.Color, Ui.T("Renk"), Ui.T("Yazı rengi"), (s, e) => { using (var d = new ColorDialog { Color = tcolor, FullOpen = true }) if (d.ShowDialog(this) == DialogResult.OK) { tcolor = d.Color; colorBtn.Image = Swatch(tcolor); view.Invalidate(); } });
        colorBtn.Image = Swatch(tcolor); bar.Items.Add(colorBtn);
        bar.Items.Add(Choice('', Ui.T("Konum"), new[] { Ui.T("Üstte"), Ui.T("Ortada"), Ui.T("Altta") }, posIdx, i => { posIdx = i; view.Invalidate(); }));
        bar.Items.Add(Choice('', Ui.T("Boyut"), new[] { Ui.T("Küçük"), Ui.T("Orta"), Ui.T("Büyük") }, sizeIdx, i => { sizeIdx = i; view.Invalidate(); }));

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = Ui.Px(110), BackColor = PANEL, Padding = new Padding(Ui.Px(12), Ui.Px(4), Ui.Px(12), Ui.Px(10)) };
        var row = Ui.Bar(); row.Dock = DockStyle.Top; row.Padding = new Padding(0, Ui.Px(2), 0, Ui.Px(4));
        playBtn = Ui.Btn(Ui.G.Play, Ui.T("Oynat"), Ui.T("Boşluk"), (s, e) => TogglePlay(), false);
        inBtn = Ui.Btn(Ui.G.In, Ui.T("Başı buradan"), "I", (s, e) => SetIn(), false);
        outBtn = Ui.Btn(Ui.G.Out, Ui.T("Sonu burası"), "O", (s, e) => SetOut(), false);
        row.Items.Add(playBtn); row.Items.Add(inBtn); row.Items.Add(outBtn);
        expBtn = Ui.Btn(Ui.G.Save, Ui.T("Kaydet (MP4)"), "Ctrl+S", (s, e) => Export(), false); expBtn.Alignment = ToolStripItemAlignment.Right; expBtn.Checked = true;
        row.Items.Add(expBtn);
        tl.Dock = DockStyle.Bottom; tl.Height = Ui.Px(44); tl.BackColor = PANEL; tl.Cursor = Cursors.Hand;
        tl.Paint += PaintTimeline; tl.MouseDown += TlDown; tl.MouseMove += TlMove; tl.MouseUp += (s, e) => tlDrag = null;
        bottom.Controls.Add(tl); bottom.Controls.Add(row);

        view.Dock = DockStyle.Fill; view.BackColor = Color.Black;
        view.Paint += PaintView; view.MouseDown += ViewDown; view.MouseMove += ViewMove; view.MouseUp += (s, e) => dragStart = null;

        status.BackColor = PANEL;
        Controls.Add(view); Controls.Add(prog); Controls.Add(bottom); Controls.Add(status); Controls.Add(bar);

        seekTimer.Tick += (s, e) => { if (pendingSeek >= 0) { double t = pendingSeek; pendingSeek = -1; LoadFrame(t); } };
        seekTimer.Start();
        DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (s, e) => { var f = (string[])e.Data.GetData(DataFormats.FileDrop); if (f != null && f.Length > 0) OpenFile(f[0]); };
        FormClosing += (s, e) => StopPlayer();

        ffmpeg = FindFfmpeg();
        SetEnabled(false);
        Say(ffmpeg == null ? Ui.T("FFmpeg bulunamadı: ffmpeg.exe dosyasını bu programın yanına koy.") : Ui.T("Bir video sürükle ya da Ctrl+O ile aç"));
    }

    // ---------- yardımcılar ----------
    // ikonlu açılır seçim düğmesi (ikon üstte, seçili değer altta)
    ToolStripDropDownButton Choice(char glyph, string name, string[] opts, int sel, Action<int> changed)
    {
        var b = new ToolStripDropDownButton(opts[sel])
        {
            ForeColor = TXT, Image = Ui.Glyph(glyph, 20, TXT), ImageScaling = ToolStripItemImageScaling.None, TextImageRelation = TextImageRelation.ImageAboveText,
            ToolTipText = name, ShowDropDownArrow = false, Padding = new Padding(Ui.Px(6), Ui.Px(3), Ui.Px(6), Ui.Px(3)), Font = new Font("Segoe UI", 8.5f)
        };
        b.DropDown.BackColor = Ui.ITEM; b.DropDown.ForeColor = TXT;
        for (int i = 0; i < opts.Length; i++)
        {
            int k = i;
            var it = new ToolStripMenuItem(opts[i]) { ForeColor = TXT, Checked = i == sel, Font = new Font("Segoe UI", 10f) };
            it.Click += (s, e) => { foreach (ToolStripMenuItem m in b.DropDownItems) m.Checked = m == it; b.Text = opts[k]; changed(k); };
            b.DropDownItems.Add(it);
        }
        if (b.Width < Ui.Px(56)) { b.AutoSize = false; b.Width = Ui.Px(56); b.Height = Ui.Px(48); }
        return b;
    }
    static Bitmap Swatch(Color c)
    {
        int s = Ui.Px(20); var b = new Bitmap(s, s);
        using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var br = new SolidBrush(c)) g.FillEllipse(br, 1, 1, s - 3, s - 3);
            using (var p = new Pen(Color.FromArgb(160, 160, 175), Ui.Px(1.5f))) g.DrawEllipse(p, 1, 1, s - 3, s - 3);
        }
        return b;
    }
    void Say(string s) { status.Text = s; }
    static string Fmt(double s) { s = Math.Max(0, s); return (int)(s / 60) + ":" + (s % 60).ToString("00.0", IC); }
    double Speed() { return new[] { 0.25, 0.5, 0.75, 1, 1.5, 2, 4 }[speedIdx]; }
    void SetEnabled(bool on) { cropBtn.Enabled = playBtn.Enabled = expBtn.Enabled = inBtn.Enabled = outBtn.Enabled = on; }
    void UpdateStatus()
    {
        if (dur <= 0) return;
        string s = Fmt(pos) + Ui.T("   |   seçili: ") + Fmt(b - a);
        if (Speed() != 1) s += " → " + Fmt((b - a) / Speed());
        if (crop.HasValue) s += Ui.T("   |   kırpılmış: ") + crop.Value.Width + "×" + crop.Value.Height;
        Say(s);
    }

    static string FindFfmpeg()
    {
        string here = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
        if (File.Exists(here)) return here;
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            try { string p = Path.Combine(d.Trim(), "ffmpeg.exe"); if (File.Exists(p)) return p; } catch { }
        }
        return null;
    }
    static string Q(string p) { return "\"" + p + "\""; }

    Process Run(string args, bool binaryOut)
    {
        var psi = new ProcessStartInfo(ffmpeg, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        if (!binaryOut) psi.StandardErrorEncoding = Encoding.UTF8;
        return Process.Start(psi);
    }

    // ---------- açma ----------
    void OpenDialog()
    {
        using (var d = new OpenFileDialog { Filter = Ui.T("Videolar|*.mp4;*.mov;*.mkv;*.webm;*.avi;*.m4v;*.wmv;*.flv;*.ts|Tüm dosyalar|*.*") })
            if (d.ShowDialog(this) == DialogResult.OK) OpenFile(d.FileName);
    }
    void OpenFile(string p)
    {
        if (ffmpeg == null) { MessageBox.Show(this, Ui.T("FFmpeg bulunamadı. ffmpeg.exe dosyasını QuickCut.exe'nin yanına koy.\n\nİndirme: https://www.gyan.dev/ffmpeg/builds/ (ffmpeg-release-essentials.zip → bin\\ffmpeg.exe)"),Ui.T("Hızlı Video")); return; }
        if (exporting) return;
        StopPlayer();
        string info;
        using (var pr = Run("-hide_banner -i " + Q(p), false)) { info = pr.StandardError.ReadToEnd(); pr.WaitForExit(); }
        var md = Regex.Match(info, @"Duration: (\d+):(\d+):(\d+(?:\.\d+)?)");
        var mv = Regex.Match(info, @"Stream #[^\n]*Video:[^\n]*?, (\d{2,5})x(\d{2,5})");
        if (!md.Success || !mv.Success) { MessageBox.Show(this, Ui.T("Bu dosya video olarak açılamadı."), Ui.T("Hızlı Video")); return; }
        dur = int.Parse(md.Groups[1].Value) * 3600 + int.Parse(md.Groups[2].Value) * 60 + double.Parse(md.Groups[3].Value, IC);
        vw = int.Parse(mv.Groups[1].Value); vh = int.Parse(mv.Groups[2].Value);
        // telefon videoları döndürülmüş olabilir
        var rot = Regex.Match(info, @"rotation of (-?\d+(?:\.\d+)?)|rotate\s*:\s*(-?\d+)");
        if (rot.Success) { double r = Math.Abs(double.Parse(rot.Groups[1].Success ? rot.Groups[1].Value : rot.Groups[2].Value, IC)); if (Math.Abs(r - 90) < 1 || Math.Abs(r - 270) < 1) { int t = vw; vw = vh; vh = t; } }
        var mf = Regex.Match(info, @"(\d+(?:\.\d+)?) fps");
        fps = mf.Success ? Math.Min(60, Math.Max(10, double.Parse(mf.Groups[1].Value, IC))) : 30;
        hasAudio = Regex.IsMatch(info, @"Stream #[^\n]*Audio:");
        path = p; a = 0; b = dur; pos = 0; crop = null; SetCrop(false);
        Text = Ui.T("Hızlı Video: ") + Path.GetFileName(p);
        SetEnabled(true); LoadFrame(0); tl.Invalidate(); UpdateStatus();
    }

    // ---------- önizleme karesi (FFmpeg'den tek kare) ----------
    void LoadFrame(double t)
    {
        if (path == null) return;
        pos = Math.Max(0, Math.Min(dur - 0.02, t));
        int job = ++frameJob; string p = path; double at = pos;
        Size target = PreviewSize();
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                using (var pr = Run("-hide_banner -loglevel error -ss " + at.ToString("0.###", IC) + " -i " + Q(p) + " -frames:v 1 -vf scale=" + target.Width + ":" + target.Height + " -f image2pipe -vcodec bmp -", true))
                {
                    var ms = new MemoryStream(); pr.StandardOutput.BaseStream.CopyTo(ms); pr.WaitForExit();
                    if (ms.Length == 0 || job != frameJob) return;
                    var bmp = new Bitmap(ms);
                    BeginInvoke(new Action(() => { if (job != frameJob) { bmp.Dispose(); return; } var old = frame; frame = bmp; if (old != null) old.Dispose(); view.Invalidate(); }));
                }
            }
            catch { }
        });
        tl.Invalidate(); UpdateStatus();
    }
    Size PreviewSize()
    {
        // önizleme ekran boyutunda, en fazla 1280 genişlik (hızlı olsun)
        double s = Math.Min(1, Math.Min(1920.0 / vw, Math.Max(200, view.ClientSize.Height) * 1.0 / vh));
        return new Size(Math.Max(2, (int)(vw * s) / 2 * 2), Math.Max(2, (int)(vh * s) / 2 * 2));
    }

    // ---------- oynatma (ses yok, sadece önizleme) ----------
    void TogglePlay() { if (playing) StopPlayer(); else Play(); }
    void Play()
    {
        if (path == null || exporting) return;
        if (pos >= b - 0.05 || pos < a) pos = a;
        Size sz = PreviewSize(); double sp = Speed(), start = pos, end = b, rate = fps;
        playing = true; playBtn.Text = Ui.T("Durdur"); playBtn.Image = Ui.Glyph(Ui.G.Pause, 20, TXT);
        string p = path;
        var pr = Run("-hide_banner -loglevel error -ss " + start.ToString("0.###", IC) + " -i " + Q(p) + " -t " + (end - start).ToString("0.###", IC) +
                     " -an -vf scale=" + sz.Width + ":" + sz.Height + " -f rawvideo -pix_fmt bgr24 -", true);
        player = pr;
        var th = new Thread(() =>
        {
            int stride = sz.Width * 3, len = stride * sz.Height; var buf = new byte[len];
            var sw = Stopwatch.StartNew(); int n = 0;
            try
            {
                var st = pr.StandardOutput.BaseStream;
                while (playing && player == pr)
                {
                    int got = 0;
                    while (got < len) { int r = st.Read(buf, got, len - got); if (r <= 0) break; got += r; }
                    if (got < len) break;
                    var bmp = new Bitmap(sz.Width, sz.Height, PixelFormat.Format24bppRgb);
                    var d = bmp.LockBits(new Rectangle(0, 0, sz.Width, sz.Height), ImageLockMode.WriteOnly, bmp.PixelFormat);
                    for (int y = 0; y < sz.Height; y++) Marshal.Copy(buf, y * stride, d.Scan0 + y * d.Stride, stride);
                    bmp.UnlockBits(d);
                    n++;
                    double t = start + n / rate;
                    int wait = (int)(n / rate / sp * 1000 - sw.ElapsedMilliseconds);
                    if (wait > 0) Thread.Sleep(wait);
                    if (!playing || player != pr) { bmp.Dispose(); break; }
                    BeginInvoke(new Action(() => { var old = frame; frame = bmp; pos = t; if (old != null) old.Dispose(); view.Invalidate(); tl.Invalidate(); UpdateStatus(); }));
                }
            }
            catch { }
            BeginInvoke(new Action(() => { if (player == pr) { StopPlayer(); } }));
        }) { IsBackground = true };
        th.Start();
    }
    void StopPlayer()
    {
        playing = false; playBtn.Text = Ui.T("Oynat"); playBtn.Image = Ui.Glyph(Ui.G.Play, 20, TXT);
        var pr = player; player = null;
        if (pr != null) { try { if (!pr.HasExited) pr.Kill(); } catch { } pr.Dispose(); }
    }

    // ---------- görüntü alanı ----------
    RectangleF Fit(int w, int h)
    {
        float s = Math.Min((view.ClientSize.Width - 20f) / w, (view.ClientSize.Height - 20f) / h);
        return new RectangleF((view.ClientSize.Width - w * s) / 2, (view.ClientSize.Height - h * s) / 2, w * s, h * s);
    }
    void PaintView(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        if (path == null || frame == null)
        {
            TextRenderer.DrawText(g, ffmpeg == null ? Ui.T("FFmpeg bulunamadı: ffmpeg.exe'yi bu programın yanına koy") : Ui.T("Bir video sürükle ya da Ctrl+O ile aç"), new Font("Segoe UI", 14), view.ClientRectangle, DIM, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        g.InterpolationMode = InterpolationMode.Bilinear;
        float fx = 1f * frame.Width / vw, fy = 1f * frame.Height / vh;
        if (cropMode || !crop.HasValue)
        {
            var r = Fit(vw, vh);
            g.DrawImage(frame, r);
            if (cropMode && crop.HasValue)
            {
                var c = crop.Value; float s = r.Width / vw;
                var cr = new RectangleF(r.X + c.X * s, r.Y + c.Y * s, c.Width * s, c.Height * s);
                using (var dim = new Region(r)) { dim.Exclude(cr); using (var br = new SolidBrush(Color.FromArgb(160, 0, 0, 0))) g.FillRegion(br, dim); }
                using (var p = new Pen(Color.White, 2) { DashStyle = DashStyle.Dash }) g.DrawRectangle(p, cr.X, cr.Y, cr.Width, cr.Height);
            }
            if (!cropMode) DrawText(g, r, vh);
        }
        else
        {
            var c = crop.Value; var r = Fit(c.Width, c.Height);
            g.DrawImage(frame, r, new RectangleF(c.X * fx, c.Y * fy, c.Width * fx, c.Height * fy), GraphicsUnit.Pixel);
            DrawText(g, r, c.Height);
        }
    }
    float TextFrac() { return new[] { 0.05f, 0.08f, 0.12f }[sizeIdx]; }
    // önizlemedeki yazı, kaydedilen videodakinin aynısı olsun
    void DrawText(Graphics g, RectangleF r, int outH)
    {
        string t = text.Text.Trim(); if (t.Length == 0) return;
        float fs = r.Height * TextFrac();
        using (var gp = new GraphicsPath())
        {
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            float y = posIdx == 0 ? r.Y + fs * 1.1f : posIdx == 1 ? r.Y + r.Height / 2 : r.Bottom - fs * 1.1f;
            gp.AddString(t, new FontFamily("Segoe UI"), (int)FontStyle.Bold, fs, new PointF(r.X + r.Width / 2, y), fmt);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(Color.FromArgb(220, 0, 0, 0), fs / 7) { LineJoin = LineJoin.Round }) g.DrawPath(p, gp);
            using (var br = new SolidBrush(tcolor)) g.FillPath(br, gp);
        }
    }

    // ---------- kırpma ----------
    void SetCrop(bool on)
    {
        if (path == null && on) return;
        cropMode = on; cropBtn.Checked = on;
        if (on) { StopPlayer(); Say(Ui.T("Videoda kalacak alanı sürükle, bitince Enter ya da tekrar Kırp")); }
        if (crop.HasValue && (crop.Value.Width < 16 || crop.Value.Height < 16)) crop = null;
        view.Invalidate(); if (!on) UpdateStatus();
    }
    Point ToVideo(Point p) { var r = Fit(vw, vh); float s = vw / r.Width; return new Point((int)Math.Max(0, Math.Min(vw, (p.X - r.X) * s)), (int)Math.Max(0, Math.Min(vh, (p.Y - r.Y) * s))); }
    void ViewDown(object s, MouseEventArgs e) { if (path == null) return; if (!cropMode) { TogglePlay(); return; } dragStart = ToVideo(e.Location); }
    void ViewMove(object s, MouseEventArgs e)
    {
        if (!cropMode || !dragStart.HasValue) return;
        var p = ToVideo(e.Location); var q = dragStart.Value;
        int x = Math.Min(p.X, q.X), y = Math.Min(p.Y, q.Y);
        crop = new Rectangle(x, y, Math.Abs(p.X - q.X) / 2 * 2, Math.Abs(p.Y - q.Y) / 2 * 2); // kodlayıcı çift sayı ister
        view.Invalidate();
    }

    // ---------- zaman çizgisi ----------
    float TX(double t) { return 8 + (float)(t / dur) * (tl.ClientSize.Width - 16); }
    double TT(int x) { return Math.Max(0, Math.Min(dur, (x - 8.0) / (tl.ClientSize.Width - 16) * dur)); }
    void PaintTimeline(object s, PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var br = new SolidBrush(Color.FromArgb(34, 34, 44))) g.FillRectangle(br, 8, 4, tl.ClientSize.Width - 16, tl.ClientSize.Height - 8);
        if (dur <= 0) return;
        float xa = TX(a), xb = TX(b), xp = TX(pos);
        using (var br = new SolidBrush(Color.FromArgb(90, ACC))) g.FillRectangle(br, xa, 4, xb - xa, tl.ClientSize.Height - 8);
        using (var br = new SolidBrush(ACC)) { g.FillRectangle(br, xa - 3, 2, 6, tl.ClientSize.Height - 4); g.FillRectangle(br, xb - 3, 2, 6, tl.ClientSize.Height - 4); }
        g.FillRectangle(Brushes.White, xa - 1, 10, 2, tl.ClientSize.Height - 20); g.FillRectangle(Brushes.White, xb - 1, 10, 2, tl.ClientSize.Height - 20);
        using (var br = new SolidBrush(Color.FromArgb(255, 59, 92))) g.FillRectangle(br, xp - 1, 0, 2, tl.ClientSize.Height);
    }
    void TlDown(object s, MouseEventArgs e)
    {
        if (dur <= 0 || exporting) return;
        StopPlayer();
        if (Math.Abs(e.X - TX(a)) < 8) tlDrag = "in"; else if (Math.Abs(e.X - TX(b)) < 8) tlDrag = "out"; else tlDrag = "seek";
        TlMove(s, e);
    }
    void TlMove(object s, MouseEventArgs e)
    {
        if (dur <= 0) return;
        tl.Cursor = Math.Abs(e.X - TX(a)) < 8 || Math.Abs(e.X - TX(b)) < 8 ? Cursors.SizeWE : Cursors.Hand;
        if (tlDrag == null) return;
        double t = TT(e.X);
        if (tlDrag == "in") a = Math.Min(t, b - 0.1);
        else if (tlDrag == "out") b = Math.Max(t, a + 0.1);
        pos = tlDrag == "in" ? a : tlDrag == "out" ? b : t;
        pendingSeek = pos; tl.Invalidate(); UpdateStatus();
    }
    void SetIn() { if (dur <= 0) return; a = Math.Min(pos, b - 0.1); tl.Invalidate(); UpdateStatus(); }
    void SetOut() { if (dur <= 0) return; b = Math.Max(pos, a + 0.1); tl.Invalidate(); UpdateStatus(); }
    void ToggleMute() { muted = !muted; muteBtn.Text = muted ? Ui.T("Sessiz") : Ui.T("Ses"); muteBtn.Image = Ui.Glyph(muted ? Ui.G.Mute : Ui.G.Volume, 20, TXT); muteBtn.Checked = muted; }

    // ---------- kaydetme ----------
    static string Atempo(double sp)
    {
        // atempo 0.5–2 arası çalışır; dışındaysa zincirle
        var parts = new System.Collections.Generic.List<string>();
        while (sp < 0.5) { parts.Add("atempo=0.5"); sp /= 0.5; }
        while (sp > 2) { parts.Add("atempo=2"); sp /= 2; }
        parts.Add("atempo=" + sp.ToString("0.####", IC));
        return string.Join(",", parts);
    }

    void Export()
    {
        if (path == null || exporting) return;
        StopPlayer(); if (cropMode) SetCrop(false);
        string outPath;
        using (var d = new SaveFileDialog { Filter = "MP4 video|*.mp4", FileName = Path.GetFileNameWithoutExtension(path) + "-duzenlendi" })
        { if (d.ShowDialog(this) != DialogResult.OK) return; outPath = d.FileName; }
        if (string.Equals(Path.GetFullPath(outPath), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)) { MessageBox.Show(this, Ui.T("Orijinal dosyanın üzerine yazılamaz, başka bir ad seç."), Ui.T("Hızlı Video")); return; }

        double sp = Speed();
        string args = BuildArgs(outPath);

        exporting = true; SetEnabled(false); prog.Visible = true; prog.Value = 0; Say(Ui.T("Kaydediliyor…"));
        double total = (b - a) / sp;
        var pr = Run(args, false);
        var err = new StringBuilder();
        pr.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (err) { err.AppendLine(e.Data); if (err.Length > 8000) err.Remove(0, 4000); } };
        pr.BeginErrorReadLine();
        var th = new Thread(() =>
        {
            string line;
            while ((line = pr.StandardOutput.ReadLine()) != null)
            {
                if (!line.StartsWith("out_time_us=") && !line.StartsWith("out_time_ms=")) continue;
                long us; if (!long.TryParse(line.Substring(line.IndexOf('=') + 1), out us)) continue;
                int pct = (int)Math.Max(0, Math.Min(100, us / 1e6 / total * 100));
                BeginInvoke(new Action(() => { prog.Value = pct; Say(Ui.T("Kaydediliyor… %") + pct); }));
            }
            pr.WaitForExit();
            int code = pr.ExitCode;
            BeginInvoke(new Action(() =>
            {
                exporting = false; SetEnabled(true); prog.Visible = false;
                if (code == 0 && File.Exists(outPath)) { Say(Ui.T("Kaydedildi: ") + outPath); }
                else { Say(Ui.T("Kaydedilemedi")); MessageBox.Show(this, Ui.T("Kaydedilemedi.\n\n") + err.ToString().Trim().Split('\n').Reverse().Take(6).Reverse().Aggregate("", (x, y) => x + y + "\n"), Ui.T("Hızlı Video")); }
            }));
        }) { IsBackground = true };
        th.Start();
    }

    // Başlangıç noktasında (±1 kare) anahtar kare var mı? Sadece anahtar kareleri okur, hızlıdır.
    bool StartsOnKeyframe(double at)
    {
        if (at < 0.02) return true;
        double from = Math.Max(0, at - 12), tol = 0.6 / fps;
        try
        {
            using (var pr = Run("-hide_banner -skip_frame nokey -ss " + from.ToString("0.###", IC) + " -t " + (at - from + 0.5).ToString("0.###", IC) +
                                " -i " + Q(path) + " -map 0:v:0 -vf showinfo -f null -", false))
            {
                string log = pr.StandardError.ReadToEnd(); pr.WaitForExit();
                foreach (Match m in Regex.Matches(log, @"pts_time:\s*(-?\d+(?:\.\d+)?)"))
                    if (Math.Abs(from + double.Parse(m.Groups[1].Value, IC) - at) <= tol) return true;
            }
        }
        catch { }
        return false;
    }

    // FFmpeg komutu (test edilebilsin diye ayrı)
    string BuildArgs(string outPath)
    {
        double sp = Speed(); string t = text.Text.Trim();
        // kopyalayarak kesme sadece başlangıç bir anahtar kareye denk geliyorsa tam olur; değilse yeniden kodla
        bool simple = sp == 1 && !crop.HasValue && t.Length == 0 && StartsOnKeyframe(a);
        string args;
        string ss = a.ToString("0.###", IC), len = (b - a).ToString("0.###", IC);
        // -t girişten önce: hız değişince çıktı kırpılmasın / sonrası karışmasın
        if (simple)
        {
            // sadece kesme: yeniden kodlamadan, saniyeler içinde
            args = "-y -hide_banner -ss " + ss + " -t " + len + " -i " + Q(path) + " -map 0:v:0 " + (muted || !hasAudio ? "-an " : "-map 0:a:0? ") + "-c copy -avoid_negative_ts make_zero -movflags +faststart -progress pipe:1 -nostats " + Q(outPath);
        }
        else
        {
            var vf = new System.Collections.Generic.List<string>();
            int oh = vh;
            if (crop.HasValue) { var c = crop.Value; vf.Add("crop=" + c.Width + ":" + c.Height + ":" + c.X + ":" + c.Y); oh = c.Height; }
            if (t.Length > 0)
            {
                int fs = Math.Max(8, (int)(oh * TextFrac()));
                string y = posIdx == 0 ? (fs * 1.1).ToString("0", IC) + "-th/2" : posIdx == 1 ? "(h-th)/2" : "h-" + (fs * 1.1).ToString("0", IC) + "-th/2";
                string font = File.Exists(@"C:\Windows\Fonts\segoeuib.ttf") ? @"C\:/Windows/Fonts/segoeuib.ttf" : @"C\:/Windows/Fonts/arialbd.ttf";
                string tf = Path.Combine(Path.GetTempPath(), "hizlivideo-yazi.txt");
                File.WriteAllText(tf, t, new UTF8Encoding(false));
                vf.Add("drawtext=fontfile='" + font + "':textfile='" + tf.Replace("\\", "/").Replace(":", "\\:") + "':expansion=none:fontsize=" + fs + ":fontcolor=0x" + tcolor.R.ToString("X2") + tcolor.G.ToString("X2") + tcolor.B.ToString("X2") +
                       ":borderw=" + Math.Max(1, fs / 14) + ":bordercolor=black@0.85:x=(w-tw)/2:y=" + y);
            }
            if (sp != 1) vf.Add("setpts=PTS/" + sp.ToString("0.####", IC));
            vf.Add("format=yuv420p");
            string af = !muted && hasAudio && sp != 1 ? " -af " + Q(Atempo(sp)) : "";
            args = "-y -hide_banner -ss " + ss + " -t " + len + " -i " + Q(path) + " -vf " + Q(string.Join(",", vf)) + af +
                   " -c:v libx264 -preset veryfast -crf 20 " + (muted || !hasAudio ? "-an" : "-c:a aac -b:a 160k") + " -movflags +faststart -progress pipe:1 -nostats " + Q(outPath);
        }
        return args;
    }

    // ---------- kısayollar ----------
    protected override bool ProcessCmdKey(ref Message msg, Keys k)
    {
        if (text.Focused) { if (k == Keys.Enter || k == Keys.Escape) { view.Focus(); return true; } return base.ProcessCmdKey(ref msg, k); }
        switch (k)
        {
            case Keys.Control | Keys.O: OpenDialog(); return true;
            case Keys.Control | Keys.S: Export(); return true;
            case Keys.Space: TogglePlay(); return true;
            case Keys.I: SetIn(); return true;
            case Keys.O: SetOut(); return true;
            case Keys.C: SetCrop(!cropMode); return true;
            case Keys.M: ToggleMute(); return true;
            case Keys.Enter: if (cropMode) SetCrop(false); return true;
            case Keys.Left: case Keys.Right: case Keys.Shift | Keys.Left: case Keys.Shift | Keys.Right:
                if (dur <= 0) return true;
                StopPlayer();
                double step = (k & Keys.Shift) != 0 ? 1 : 1 / fps;
                pendingSeek = Math.Max(0, Math.Min(dur, pos + ((k & Keys.KeyCode) == Keys.Right ? step : -step))); pos = pendingSeek; tl.Invalidate(); UpdateStatus();
                return true;
        }
        return base.ProcessCmdKey(ref msg, k);
    }

    [STAThread]
    static void Main(string[] args)
    {
        Ui.InitDpi();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var f = new HizliVideo();
        if (args.Length > 0 && File.Exists(args[0])) f.Shown += (s, e) => f.OpenFile(args[0]);
        Application.Run(f);
    }
}
