using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Runtime.InteropServices.JavaScript.JSType;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Cursors = System.Windows.Input.Cursors;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
// Windows Forms / System.Drawing açıkken oluşan çakışmaları önlemek için takma adlar
using Point = System.Windows.Point;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using TextBox = System.Windows.Controls.TextBox;

namespace ArkaPlanSilici
{
    public partial class MainWindow : Window
    {
        class Snap { public byte[] P; public int W, H; }
        enum Tool { Wand, Eraser, Brush, Clone, Picker, Text, Stamp, Crop }

        WriteableBitmap wb;
        byte[] px;                       // BGRA
        int w, h;
        readonly List<Snap> undo = new List<Snap>(), redo = new List<Snap>();
        BitmapSource stamp;
        bool painting, selecting;
        Point lastPt, selStart;
        Int32Rect sel;
        int curX, curY;

        // klon pulu
        bool haveSrc, needOffset;
        Point cloneSrc;
        int cloneDx, cloneDy;
        byte[] cloneBuf;

        public MainWindow() { InitializeComponent(); }

        bool Ready => px != null;

        Tool Cur()
        {
            if (rbEraser.IsChecked == true) return Tool.Eraser;
            if (rbBrush.IsChecked == true) return Tool.Brush;
            if (rbClone.IsChecked == true) return Tool.Clone;
            if (rbPicker.IsChecked == true) return Tool.Picker;
            if (rbText.IsChecked == true) return Tool.Text;
            if (rbStamp.IsChecked == true) return Tool.Stamp;
            if (rbCrop.IsChecked == true) return Tool.Crop;
            return Tool.Wand;
        }

        Color GetColor() { try { return (Color)ColorConverter.ConvertFromString(tbColor.Text.Trim()); } catch { return Colors.Black; } }

        void Window_Loaded(object s, RoutedEventArgs e)
        {
            foreach (var hex in new[] { "#000000", "#FFFFFF", "#FF3B30", "#FF9500", "#FFCC00", "#34C759", "#00C7BE", "#0A84FF", "#5E5CE6", "#BF5AF2", "#FF2D55", "#8E8E93" })
            {
                var b = new Button
                {
                    Width = 26,
                    Height = 26,
                    Padding = new Thickness(0),
                    Margin = new Thickness(2),
                    ToolTip = hex,
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex))
                };
                string hh = hex;
                b.Click += (a, c) => tbColor.Text = hh;
                presets.Children.Add(b);
            }
            status.Text = (string)rbWand.Tag;
        }

        void Color_Changed(object s, TextChangedEventArgs e)
        {
            if (colorPreview == null) return;
            try { colorPreview.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(tbColor.Text.Trim())); } catch { }
        }

        void Tool_Checked(object s, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            status.Text = (string)((FrameworkElement)s).Tag;
            var t = Cur();
            img.Cursor = (t == Tool.Eraser || t == Tool.Brush || t == Tool.Clone) ? Cursors.None : Cursors.Cross;
            UpdateRings(curX, curY);
        }

        // ---------- Dosya ----------
        static BitmapImage LoadBmp(string path)
        {
            var b = new BitmapImage();
            b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(path); b.EndInit();
            return b;
        }

        static (byte[] p, int w, int h) Read(BitmapSource s)
        {
            var c = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0);
            var p = new byte[c.PixelWidth * c.PixelHeight * 4];
            c.CopyPixels(p, c.PixelWidth * 4, 0);
            return (p, c.PixelWidth, c.PixelHeight);
        }

        BitmapSource ToSource() => BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);

        const string ImgFilter = "Resimler|*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.gif";

        void Open_Click(object s, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = ImgFilter };
            if (dlg.ShowDialog() != true) return;
            var (p, nw, nh) = Read(LoadBmp(dlg.FileName));
            undo.Clear(); redo.Clear(); haveSrc = false;
            SetImage(p, nw, nh);
            FitZoom(false);
            status.Text = Path.GetFileName(dlg.FileName);
        }

        void Save_Click(object s, RoutedEventArgs e)
        {
            if (!Ready) return;
            var dlg = new SaveFileDialog { Filter = "PNG|*.png", FileName = "sonuc.png" };
            if (dlg.ShowDialog() != true) return;
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(wb));
            using (var fs = File.Create(dlg.FileName)) enc.Save(fs);
            status.Text = "Kaydedildi: " + dlg.FileName;
        }

        void SetImage(byte[] p, int nw, int nh)
        {
            px = p;
            if (wb == null || nw != w || nh != h)
            {
                w = nw; h = nh;
                wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
                img.Source = wb;
            }
            Refresh();
            ClearSel();
            info.Text = $"{w} × {h} px";
        }

        void Refresh() => wb.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0);

        // ---------- Geri al / İleri al ----------
        Snap Now() => new Snap { P = (byte[])px.Clone(), W = w, H = h };

        void Push()
        {
            undo.Add(Now()); redo.Clear();
            if (undo.Count > 30) undo.RemoveAt(0);
        }

        void Undo_Click(object s, RoutedEventArgs e)
        {
            if (!Ready || undo.Count == 0) return;
            redo.Add(Now());
            var sn = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1);
            SetImage(sn.P, sn.W, sn.H);
        }

        void Redo_Click(object s, RoutedEventArgs e)
        {
            if (!Ready || redo.Count == 0) return;
            undo.Add(Now());
            var sn = redo[redo.Count - 1]; redo.RemoveAt(redo.Count - 1);
            SetImage(sn.P, sn.W, sn.H);
        }

        void Window_KeyDown(object s, KeyEventArgs e)
        {
            if (Keyboard.FocusedElement is TextBox) return;
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            if (!ctrl)
            {
                if (e.Key == Key.OemPlus || e.Key == Key.Add) { BrushSize(4); e.Handled = true; }
                else if (e.Key == Key.OemMinus || e.Key == Key.Subtract) { BrushSize(-4); e.Handled = true; }
                else if (e.Key == Key.Enter && Cur() == Tool.Crop) { Crop_Click(null, null); e.Handled = true; }
                return;
            }
            switch (e.Key)
            {
                case Key.Z: if (shift) Redo_Click(null, null); else Undo_Click(null, null); e.Handled = true; break;
                case Key.Y: Redo_Click(null, null); e.Handled = true; break;
                case Key.S: Save_Click(null, null); e.Handled = true; break;
                case Key.O: Open_Click(null, null); e.Handled = true; break;
            }
        }

        void BrushSize(double d)
        {
            slBrush.Value = Math.Max(slBrush.Minimum, Math.Min(slBrush.Maximum, slBrush.Value + d));
            UpdateRings(curX, curY);
        }

        // ---------- Fare ----------
        void Img_Down(object s, MouseButtonEventArgs e)
        {
            if (!Ready) return;
            Keyboard.ClearFocus(); Focus();
            var p = e.GetPosition(img);
            int x = (int)Math.Floor(p.X), y = (int)Math.Floor(p.Y);
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            var t = Cur();

            if (t == Tool.Crop)
            {
                selecting = true; selStart = new Point(x, y); img.CaptureMouse(); UpdateSel(x, y);
            }
            else if (t == Tool.Wand)
            {
                Push(); FloodRemove(x, y, (int)slTol.Value, cbContig.IsChecked == true); Refresh();
            }
            else if (t == Tool.Picker)
            {
                int i = (y * w + x) * 4;
                if (px[i + 3] == 0) return;
                tbColor.Text = $"#{px[i + 2]:X2}{px[i + 1]:X2}{px[i]:X2}";
            }
            else if (t == Tool.Eraser || t == Tool.Brush || t == Tool.Clone)
            {
                if (t == Tool.Clone)
                {
                    if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0) { SetCloneSource(x, y); return; }
                    if (!haveSrc) { status.Text = "Önce Ctrl + tık (veya sağ tık) ile kopyalanacak kaynak noktayı seç."; return; }
                    if (needOffset || cbAligned.IsChecked != true)
                    {
                        cloneDx = (int)cloneSrc.X - x; cloneDy = (int)cloneSrc.Y - y; needOffset = false;
                    }
                }
                Push();
                if (t == Tool.Clone) cloneBuf = undo[undo.Count - 1].P;   // kaynak: vuruş başındaki hali
                painting = true; lastPt = new Point(x, y); img.CaptureMouse();
                Paint(lastPt, lastPt); Refresh(); UpdateRings(x, y);
            }
            else if (t == Tool.Text)
            {
                string txt = Prompt("Yazı", "Eklenecek yazı:", "");
                if (string.IsNullOrEmpty(txt)) return;
                Push();
                var col = GetColor(); double size = slFont.Value;
                var weight = cbBold.IsChecked == true ? FontWeights.Bold : FontWeights.Normal;
                Overlay(dc =>
                {
                    var ft = new FormattedText(txt, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                        new Typeface(new System.Windows.Media.FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
                        size, new SolidColorBrush(col), 1.0);
                    dc.DrawText(ft, new Point(x, y));
                });
                Refresh();
            }
            else if (t == Tool.Stamp)
            {
                if (stamp == null) { status.Text = "Önce sağ panelden '➕ Fotoğraf Seç…' ile bir fotoğraf seç."; return; }
                Push();
                double sw = stamp.PixelWidth * slStamp.Value / 100, sh = stamp.PixelHeight * slStamp.Value / 100;
                Overlay(dc => dc.DrawImage(stamp, new Rect(x - sw / 2, y - sh / 2, sw, sh)));
                Refresh();
            }
        }

        void Img_RDown(object s, MouseButtonEventArgs e)
        {
            if (!Ready || Cur() != Tool.Clone) return;
            var p = e.GetPosition(img);
            int x = (int)Math.Floor(p.X), y = (int)Math.Floor(p.Y);
            if (x >= 0 && y >= 0 && x < w && y < h) SetCloneSource(x, y);
        }

        void SetCloneSource(int x, int y)
        {
            cloneSrc = new Point(x, y); haveSrc = true; needOffset = true;
            status.Text = "Kaynak seçildi. Şimdi kopyalamak istediğin yerde sürükle.";
            UpdateRings(x, y);
        }

        void Img_Move(object s, MouseEventArgs e)
        {
            var p = e.GetPosition(img);
            curX = (int)Math.Floor(p.X); curY = (int)Math.Floor(p.Y);
            if (painting)
            {
                var cur = new Point(curX, curY);
                Paint(lastPt, cur); lastPt = cur; Refresh();
            }
            else if (selecting) UpdateSel(curX, curY);
            UpdateRings(curX, curY);
        }

        void Img_Up(object s, MouseButtonEventArgs e)
        {
            painting = false; selecting = false; img.ReleaseMouseCapture();
            if (Cur() == Tool.Crop)
            {
                if (sel.Width < 2 || sel.Height < 2) ClearSel();
                else status.Text = $"Seçim: {sel.Width}x{sel.Height}  →  ✂ Kırp (veya Enter)";
            }
        }

        void Img_Leave(object s, MouseEventArgs e)
        {
            if (painting) return;
            ringA.Visibility = ringB.Visibility = Visibility.Collapsed;
            if (!haveSrc || Cur() != Tool.Clone) srcRing.Visibility = Visibility.Collapsed;
        }

        void Scroller_Wheel(object s, MouseWheelEventArgs e)
        {
            var m = Keyboard.Modifiers;
            if ((m & ModifierKeys.Shift) != 0) { BrushSize(e.Delta > 0 ? 4 : -4); e.Handled = true; }
            else if ((m & ModifierKeys.Control) != 0) { SetZoom(zoom.ScaleX * (e.Delta > 0 ? 1.1 : 1 / 1.1)); e.Handled = true; }
        }

        // ---------- Yakınlaştırma ----------
        void SetZoom(double z)
        {
            z = Math.Max(0.02, Math.Min(16, z));
            zoom.ScaleX = zoom.ScaleY = z;
            zoomText.Text = $"{z * 100:0}%";
            UpdateRings(curX, curY);
        }

        void FitZoom(bool allowUp)
        {
            if (!Ready) return;
            scroller.UpdateLayout();
            double z = Math.Min((scroller.ActualWidth - 80) / w, (scroller.ActualHeight - 80) / h);
            SetZoom(allowUp ? z : Math.Min(z, 1));
        }

        void Fit_Click(object s, RoutedEventArgs e) => FitZoom(true);
        void Zoom100_Click(object s, RoutedEventArgs e) => SetZoom(1);

        // ---------- Fırça yuvarlağı ----------
        void Place(FrameworkElement el, double cx, double cy, double d)
        {
            el.Visibility = Visibility.Visible;
            el.Width = el.Height = d;
            Canvas.SetLeft(el, cx - d / 2); Canvas.SetTop(el, cy - d / 2);
        }

        void UpdateRings(int x, int y)
        {
            if (!IsLoaded || !Ready) return;
            var t = Cur();
            if (t != Tool.Eraser && t != Tool.Brush && t != Tool.Clone)
            {
                ringA.Visibility = ringB.Visibility = srcRing.Visibility = Visibility.Collapsed; return;
            }
            double d = Math.Max(slBrush.Value, 8 / zoom.ScaleX);
            if (x >= 0 && y >= 0 && x < w && y < h) { Place(ringA, x + 0.5, y + 0.5, d); Place(ringB, x + 0.5, y + 0.5, d); }
            if (t == Tool.Clone && haveSrc)
            {
                bool useOff = painting || (!needOffset && cbAligned.IsChecked == true);
                var m = useOff ? new Point(x + cloneDx, y + cloneDy) : cloneSrc;
                Place(srcRing, m.X + 0.5, m.Y + 0.5, d);
            }
            else srcRing.Visibility = Visibility.Collapsed;
        }

        // ---------- Boyama / silgi / klon ----------
        void Paint(Point a, Point b)
        {
            int r = Math.Max(1, (int)slBrush.Value / 2);
            var t = Cur(); var c = GetColor(); double soft = slSoft.Value;
            double dist = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            int steps = Math.Max(1, (int)(dist / Math.Max(1, r / 3.0)));
            for (int i = 0; i <= steps; i++)
            {
                double k = (double)i / steps;
                Dot((int)(a.X + (b.X - a.X) * k), (int)(a.Y + (b.Y - a.Y) * k), r, t, c, soft);
            }
        }

        void Dot(int cx, int cy, int r, Tool t, Color c, double soft)
        {
            double inner = 1 - soft / 100.0;
            for (int y = Math.Max(0, cy - r); y <= Math.Min(h - 1, cy + r); y++)
                for (int x = Math.Max(0, cx - r); x <= Math.Min(w - 1, cx + r); x++)
                {
                    int dx = x - cx, dy = y - cy, d2 = dx * dx + dy * dy;
                    if (d2 > r * r) continue;
                    double a = 1;
                    if (inner < 1) { double d = Math.Sqrt(d2) / r; if (d > inner) a = (1 - d) / (1 - inner); }
                    if (a <= 0) continue;
                    int i = (y * w + x) * 4;
                    if (t == Tool.Eraser) px[i + 3] = (byte)(px[i + 3] * (1 - a));
                    else if (t == Tool.Brush)
                    {
                        double da = px[i + 3] / 255.0, oa = a + da * (1 - a);
                        px[i] = (byte)((c.B * a + px[i] * da * (1 - a)) / oa);
                        px[i + 1] = (byte)((c.G * a + px[i + 1] * da * (1 - a)) / oa);
                        px[i + 2] = (byte)((c.R * a + px[i + 2] * da * (1 - a)) / oa);
                        px[i + 3] = (byte)(oa * 255);
                    }
                    else
                    {
                        int sx = x + cloneDx, sy = y + cloneDy;
                        if (sx < 0 || sy < 0 || sx >= w || sy >= h) continue;
                        int si = (sy * w + sx) * 4;
                        for (int k = 0; k < 4; k++) px[i + k] = (byte)(cloneBuf[si + k] * a + px[i + k] * (1 - a));
                    }
                }
        }

        // ---------- Sihirli değnek ----------
        bool Similar(int i, byte b, byte g, byte r, int tol) =>
            px[i + 3] != 0 &&
            Math.Abs(px[i] - b) <= tol && Math.Abs(px[i + 1] - g) <= tol && Math.Abs(px[i + 2] - r) <= tol;

        void FloodRemove(int sx, int sy, int tol, bool contiguous)
        {
            int si = (sy * w + sx) * 4;
            byte b = px[si], g = px[si + 1], r = px[si + 2];
            if (px[si + 3] == 0) return;
            if (!contiguous)
            {
                for (int i = 0; i < px.Length; i += 4) if (Similar(i, b, g, r, tol)) px[i + 3] = 0;
                return;
            }
            var visited = new bool[w * h];
            var stack = new Stack<int>();
            stack.Push(sy * w + sx);
            while (stack.Count > 0)
            {
                int pos = stack.Pop();
                if (visited[pos]) continue;
                visited[pos] = true;
                int i = pos * 4;
                if (!Similar(i, b, g, r, tol)) continue;
                px[i + 3] = 0;
                int x = pos % w, y = pos / w;
                if (x > 0) stack.Push(pos - 1);
                if (x < w - 1) stack.Push(pos + 1);
                if (y > 0) stack.Push(pos - w);
                if (y < h - 1) stack.Push(pos + w);
            }
        }

        void Auto_Click(object s, RoutedEventArgs e)
        {
            if (!Ready) return;
            Push(); FloodRemove(0, 0, (int)slTol.Value, cbContig.IsChecked == true); Refresh();
        }

        // ---------- Yazı / fotoğraf bindirme ----------
        void Overlay(Action<DrawingContext> draw)
        {
            var dv = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
            using (var dc = dv.RenderOpen()) draw(dc);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var src = new byte[px.Length];
            rtb.CopyPixels(src, w * 4, 0);
            for (int i = 0; i < px.Length; i += 4)
            {
                int sa = src[i + 3]; if (sa == 0) continue;
                int da = px[i + 3];
                int oa = sa + da * (255 - sa) / 255;
                for (int c = 0; c < 3; c++)
                    px[i + c] = (byte)Math.Min(255, (src[i + c] * 255 + px[i + c] * da * (255 - sa) / 255) / oa);
                px[i + 3] = (byte)oa;
            }
        }

        void AddPhoto_Click(object s, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = ImgFilter };
            if (dlg.ShowDialog() != true) return;
            stamp = LoadBmp(dlg.FileName);
            if (Ready) slStamp.Value = Math.Max(5, Math.Min(300, w * 0.5 / stamp.PixelWidth * 100));
            rbStamp.IsChecked = true;
            status.Text = "Fotoğraf hazır: yerleştirmek istediğin yere tıkla (boyutu Ölçek ile ayarla).";
        }

        // ---------- Kırpma ----------
        void UpdateSel(int x, int y)
        {
            x = Math.Max(0, Math.Min(w, x)); y = Math.Max(0, Math.Min(h, y));
            int x0 = (int)Math.Min(selStart.X, x), y0 = (int)Math.Min(selStart.Y, y);
            sel = new Int32Rect(x0, y0, (int)Math.Abs(x - selStart.X), (int)Math.Abs(y - selStart.Y));
            Canvas.SetLeft(selRect, sel.X); Canvas.SetTop(selRect, sel.Y);
            selRect.Width = sel.Width; selRect.Height = sel.Height;
            selRect.Visibility = Visibility.Visible;
        }

        void ClearSel() { sel = new Int32Rect(); selRect.Visibility = Visibility.Collapsed; }

        void Crop_Click(object s, RoutedEventArgs e)
        {
            if (!Ready) return;
            if (sel.Width < 2 || sel.Height < 2) { status.Text = "Önce 'Kırpma Seçimi' aracıyla resim üzerinde bir alan çiz."; return; }
            Push();
            var r = sel; var n = new byte[r.Width * r.Height * 4];
            for (int y = 0; y < r.Height; y++)
                Buffer.BlockCopy(px, ((r.Y + y) * w + r.X) * 4, n, y * r.Width * 4, r.Width * 4);
            haveSrc = false;
            SetImage(n, r.Width, r.Height);
            status.Text = $"Kırpıldı: {w}x{h}";
        }

        // ---------- Ayna / döndürme / boyutlandırma ----------
        void FlipH_Click(object s, RoutedEventArgs e)
        {
            if (!Ready) return; Push();
            var n = new byte[px.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                Buffer.BlockCopy(px, (y * w + x) * 4, n, (y * w + (w - 1 - x)) * 4, 4);
            haveSrc = false; SetImage(n, w, h);
        }

        void FlipV_Click(object s, RoutedEventArgs e)
        {
            if (!Ready) return; Push();
            var n = new byte[px.Length];
            for (int y = 0; y < h; y++) Buffer.BlockCopy(px, y * w * 4, n, (h - 1 - y) * w * 4, w * 4);
            haveSrc = false; SetImage(n, w, h);
        }

        void RotL_Click(object s, RoutedEventArgs e) => Rotate(false);
        void RotR_Click(object s, RoutedEventArgs e) => Rotate(true);

        void Rotate(bool cw)
        {
            if (!Ready) return; Push();
            int nw = h, nh = w; var n = new byte[px.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int nx = cw ? h - 1 - y : y, ny = cw ? x : w - 1 - x;
                Buffer.BlockCopy(px, (y * w + x) * 4, n, (ny * nw + nx) * 4, 4);
            }
            haveSrc = false; SetImage(n, nw, nh);
        }

        void Resize_Click(object s, RoutedEventArgs e)
        {
            if (!Ready) return;
            string t = Prompt("Yeniden boyutlandır", "Örnek: 800x600   veya   800 (oran korunur)   veya   %50", $"{w}x{h}");
            if (string.IsNullOrWhiteSpace(t)) return;
            try
            {
                t = t.Trim().ToLower().Replace(" ", ""); int nw, nh;
                var ci = CultureInfo.InvariantCulture;
                if (t.Contains("%")) { double f = double.Parse(t.Replace("%", ""), ci) / 100; nw = (int)(w * f); nh = (int)(h * f); }
                else if (t.Contains("x")) { var a = t.Split('x'); nw = int.Parse(a[0]); nh = int.Parse(a[1]); }
                else { nw = int.Parse(t); nh = (int)Math.Round((double)nw * h / w); }
                nw = Math.Max(1, Math.Min(16000, nw)); nh = Math.Max(1, Math.Min(16000, nh));

                Push();
                var dv = new DrawingVisual();
                RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
                using (var dc = dv.RenderOpen()) dc.DrawImage(ToSource(), new Rect(0, 0, nw, nh));
                var rtb = new RenderTargetBitmap(nw, nh, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                var (p, rw, rh) = Read(rtb);
                haveSrc = false; SetImage(p, rw, rh);
                status.Text = $"Yeni boyut: {w}x{h}";
            }
            catch { MessageBox.Show("Geçersiz boyut girdin."); }
        }

        // ---------- Küçük giriş penceresi ----------
        string Prompt(string title, string label, string def)
        {
            var tb = new TextBox { Text = def, MinWidth = 300, Margin = new Thickness(0, 6, 0, 10) };
            var ok = new Button { Content = "Tamam", IsDefault = true, Width = 80, HorizontalAlignment = HorizontalAlignment.Right };
            var win = new Window
            {
                Title = title,
                SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                Content = new StackPanel { Margin = new Thickness(14), Children = { new TextBlock { Text = label }, tb, ok } }
            };
            string result = null;
            ok.Click += (s, e) => { result = tb.Text; win.DialogResult = true; };
            win.Loaded += (s, e) => { tb.Focus(); tb.SelectAll(); };
            win.ShowDialog();
            return result;
        }
    }
}