using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Cursor = System.Windows.Input.Cursor;
using Cursors = System.Windows.Input.Cursors;
using FontFamily = System.Windows.Media.FontFamily;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Image = System.Windows.Controls.Image;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using Pen = System.Windows.Media.Pen;
// Windows Forms / System.Drawing açıkken oluşan çakışmaları önlemek için takma adlar
using Point = System.Windows.Point;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using ShapePath = System.Windows.Shapes.Path;
using Size = System.Windows.Size;
using TextBox = System.Windows.Controls.TextBox;

using CheckBox = System.Windows.Controls.CheckBox;
using Orientation = System.Windows.Controls.Orientation;
using Panel = System.Windows.Controls.Panel;
using RadioButton = System.Windows.Controls.RadioButton;

namespace ArkaPlanSilici
{
    public partial class MainWindow : Window
    {
        class Snap
        {
            public byte[] P;
            public int W, H;
            public List<FloatSnap> Floats = new List<FloatSnap>();
        }
        class FloatSnap
        {
            public bool IsText, IsShape;
            public double X, Y, Width, Height, Angle;
            public string TextValue;
            public BitmapSource Source;
            public FontFamily FontFamily;
            public double FontSize;
            public Brush Foreground;
            public FontWeight FontWeight;
            public System.Windows.FontStyle FontStyle;
            public TextAlignment TextAlignment;
            // şekil
            public string Kind;
            public bool HasFill, HasStroke;
            public Color FillColor, StrokeColor;
            public double StrokeWidth, ShapeOpacity;
        }
        sealed class FloatObject
        {
            public Border Root;
            public TextBlock Text;
            public Image Image;
            public ShapePath Shape;
            public bool IsText, IsShape;
            public double X, Y, Width, Height, Angle;
            public string TextValue;
            public BitmapSource Source;
            public RotateTransform Rotation;
            // şekil özellikleri
            public string Kind = "rect";
            public bool HasFill = true, HasStroke = true;
            public Color FillColor = Colors.Red, StrokeColor = Colors.White;
            public double StrokeWidth = 4, ShapeOpacity = 1;
        }

        // =====================================================================
        //  Ortak pencere yardımcıları (koyu tema)
        // =====================================================================
        static readonly Color DlgBg = Color.FromRgb(34, 35, 39);
        static ControlTemplate btnTpl;

        static ControlTemplate BtnTemplate()
        {
            if (btnTpl == null)
            {
                btnTpl = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                    "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                    "<Border x:Name='bd' Background='{TemplateBinding Background}' CornerRadius='7' Padding='{TemplateBinding Padding}'>" +
                    "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                    "<ControlTemplate.Triggers>" +
                    "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Opacity' Value='0.85'/></Trigger>" +
                    "<Trigger Property='IsEnabled' Value='False'><Setter TargetName='bd' Property='Opacity' Value='0.4'/></Trigger>" +
                    "</ControlTemplate.Triggers></ControlTemplate>");
            }
            return btnTpl;
        }

        static Button MkBtn(string text, bool accent = false)
        {
            return new Button
            {
                Content = text,
                Template = BtnTemplate(),
                Foreground = Brushes.White,
                Background = new SolidColorBrush(accent ? Color.FromRgb(10, 132, 255) : Color.FromRgb(58, 58, 64)),
                Padding = new Thickness(14, 7, 14, 7),
                Margin = new Thickness(3),
                Cursor = Cursors.Hand
            };
        }

        static TextBox MkTb(double width, string text = "")
        {
            return new TextBox
            {
                Text = text,
                Width = width > 0 ? width : double.NaN,
                Background = new SolidColorBrush(Color.FromRgb(24, 25, 28)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(85, 88, 95)),
                CaretBrush = Brushes.White,
                Padding = new Thickness(6, 4, 6, 4),
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        static TextBlock DlgLabel(string text, double top = 0)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(175, 185, 200)),
                Margin = new Thickness(0, top, 0, 6)
            };
        }

        static (byte[] p, int w, int h) Downscale(byte[] pixels, int pw, int ph, int maxSide)
        {
            if (Math.Max(pw, ph) <= maxSide) return ((byte[])pixels.Clone(), pw, ph);
            double s = (double)maxSide / Math.Max(pw, ph);
            var src = BitmapSource.Create(pw, ph, 96, 96, PixelFormats.Bgra32, null, pixels, pw * 4);
            var tb = new TransformedBitmap(src, new ScaleTransform(s, s));
            return Read(tb);
        }

        static void RgbToHsl(Color c, double prevH, out double hue, out double sat, out double lig)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
            lig = (mx + mn) / 2;
            double d = mx - mn;
            if (d < 1e-9) { hue = prevH; sat = 0; return; }
            double den = 1 - Math.Abs(2 * lig - 1);
            sat = den < 1e-9 ? 0 : d / den;
            if (mx == r) hue = 60 * (((g - b) / d) % 6);
            else if (mx == g) hue = 60 * ((b - r) / d + 2);
            else hue = 60 * ((r - g) / d + 4);
            if (hue < 0) hue += 360;
        }

        // =====================================================================
        //  Windows tarzı renk seçici
        // =====================================================================
        sealed class ColorPickerWindow : Window
        {
            static readonly string[] BasicColors =
            {
                "FF8080","FFFF80","80FF80","00FF80","80FFFF","0080FF","FF80C0","FF80FF",
                "FF0000","FFFF00","80FF00","00FF40","00FFFF","0080C0","8080C0","FF00FF",
                "804040","FF8040","00FF00","008080","004080","8080FF","800040","FF0080",
                "800000","FF8000","008000","008040","0000FF","0000A0","800080","8000FF",
                "400000","804000","004000","004040","000080","000040","400040","400080",
                "000000","808000","808040","808080","408080","C0C0C0","400040","FFFFFF"
            };
            static readonly Color?[] CustomColors = new Color?[16];
            static int customNext;
            const int SW = 232, SH = 232, LW = 24;

            double H, S, L;          // H: 0-360, S/L: 0-1
            bool updating, draggingSpec, draggingLum;
            public Color Result { get; private set; }

            readonly Border preview, lumBar;
            readonly TextBox tbH, tbS, tbL, tbR, tbG, tbB, tbHex;
            readonly Canvas specCanvas, lumCanvas;
            readonly System.Windows.Shapes.Ellipse cross, crossOuter;
            readonly System.Windows.Shapes.Polygon lumMark;
            readonly Border[] customSlots = new Border[16];

            public static Color? Pick(Window owner, Color initial)
            {
                var dlg = new ColorPickerWindow(initial) { Owner = owner };
                return dlg.ShowDialog() == true ? (Color?)dlg.Result : null;
            }

            static Border Swatch(Color c)
            {
                return new Border
                {
                    Width = 26,
                    Height = 26,
                    Margin = new Thickness(2),
                    CornerRadius = new CornerRadius(4),
                    Background = new SolidColorBrush(c),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(95, 100, 110)),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand
                };
            }

            public ColorPickerWindow(Color initial)
            {
                Title = "Renk";
                SizeToContent = SizeToContent.WidthAndHeight;
                ResizeMode = ResizeMode.NoResize;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
                ShowInTaskbar = false;
                Background = new SolidColorBrush(DlgBg);
                Foreground = Brushes.White;

                var grid = new Grid { Margin = new Thickness(20) };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                // ---------- sol: temel + özel renkler ----------
                var left = new StackPanel { Width = 256, Margin = new Thickness(0, 0, 24, 0) };
                left.Children.Add(DlgLabel("Temel renkler:"));
                var basic = new UniformGrid { Columns = 8 };
                foreach (var hx in BasicColors)
                {
                    Color bc = (Color)ColorConverter.ConvertFromString("#" + hx);
                    var sw = Swatch(bc);
                    sw.ToolTip = "#" + hx;
                    sw.MouseLeftButtonDown += (s, e) => SetRgb(bc, null);
                    basic.Children.Add(sw);
                }
                left.Children.Add(basic);

                left.Children.Add(DlgLabel("Özel renkler:", 18));
                var custom = new UniformGrid { Columns = 8 };
                for (int i = 0; i < 16; i++)
                {
                    int idx = i;
                    var slot = Swatch(Color.FromRgb(43, 43, 48));
                    customSlots[i] = slot;
                    slot.MouseLeftButtonDown += (s, e) =>
                    {
                        if (CustomColors[idx].HasValue) SetRgb(CustomColors[idx].Value, null);
                    };
                    custom.Children.Add(slot);
                }
                left.Children.Add(custom);

                var btnRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 26, 0, 0) };
                var ok = MkBtn("Tamam", true); ok.MinWidth = 96; ok.IsDefault = true;
                ok.Click += (s, e) => DialogResult = true;
                var cancel = MkBtn("İptal"); cancel.MinWidth = 96; cancel.IsCancel = true;
                btnRow.Children.Add(ok); btnRow.Children.Add(cancel);
                left.Children.Add(btnRow);
                grid.Children.Add(left);

                // ---------- sağ: spektrum + parlaklık + alanlar ----------
                var right = new StackPanel();
                Grid.SetColumn(right, 1);

                var wbm = new WriteableBitmap(SW, SH, 96, 96, PixelFormats.Bgr32, null);
                var buf = new byte[SW * SH * 4];
                for (int y = 0; y < SH; y++)
                    for (int x = 0; x < SW; x++)
                    {
                        var c = FromHsl(x * 360.0 / (SW - 1), 1 - y / (double)(SH - 1), 0.5);
                        int i = (y * SW + x) * 4;
                        buf[i] = c.B; buf[i + 1] = c.G; buf[i + 2] = c.R; buf[i + 3] = 255;
                    }
                wbm.WritePixels(new Int32Rect(0, 0, SW, SH), buf, SW * 4, 0);

                specCanvas = new Canvas { Width = SW, Height = SH, Cursor = Cursors.Cross, ClipToBounds = true };
                specCanvas.Children.Add(new Image { Source = wbm, Width = SW, Height = SH, Stretch = Stretch.None });
                crossOuter = new System.Windows.Shapes.Ellipse { Width = 15, Height = 15, Stroke = Brushes.Black, StrokeThickness = 1.5, IsHitTestVisible = false };
                cross = new System.Windows.Shapes.Ellipse { Width = 11, Height = 11, Stroke = Brushes.White, StrokeThickness = 2, IsHitTestVisible = false };
                specCanvas.Children.Add(crossOuter);
                specCanvas.Children.Add(cross);
                specCanvas.MouseLeftButtonDown += (s, e) => { draggingSpec = true; specCanvas.CaptureMouse(); SpecAt(e.GetPosition(specCanvas)); };
                specCanvas.MouseMove += (s, e) => { if (draggingSpec) SpecAt(e.GetPosition(specCanvas)); };
                specCanvas.MouseLeftButtonUp += (s, e) => { draggingSpec = false; specCanvas.ReleaseMouseCapture(); };

                lumBar = new Border
                {
                    Width = LW,
                    Height = SH,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(95, 100, 110)),
                    BorderThickness = new Thickness(1)
                };
                lumMark = new System.Windows.Shapes.Polygon
                {
                    Points = new PointCollection { new Point(0, 6), new Point(11, 0), new Point(11, 12) },
                    Fill = Brushes.White,
                    Stroke = Brushes.Black,
                    StrokeThickness = 1,
                    IsHitTestVisible = false
                };
                lumCanvas = new Canvas { Width = LW + 18, Height = SH, Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(12, 0, 0, 0) };
                Canvas.SetLeft(lumBar, 0); Canvas.SetTop(lumBar, 0);
                Canvas.SetLeft(lumMark, LW + 4);
                lumCanvas.Children.Add(lumBar);
                lumCanvas.Children.Add(lumMark);
                lumCanvas.MouseLeftButtonDown += (s, e) => { draggingLum = true; lumCanvas.CaptureMouse(); LumAt(e.GetPosition(lumCanvas)); };
                lumCanvas.MouseMove += (s, e) => { if (draggingLum) LumAt(e.GetPosition(lumCanvas)); };
                lumCanvas.MouseLeftButtonUp += (s, e) => { draggingLum = false; lumCanvas.ReleaseMouseCapture(); };

                var topRow = new StackPanel { Orientation = Orientation.Horizontal };
                topRow.Children.Add(new Border
                {
                    BorderBrush = new SolidColorBrush(Color.FromRgb(95, 100, 110)),
                    BorderThickness = new Thickness(1),
                    Child = specCanvas
                });
                topRow.Children.Add(lumCanvas);
                right.Children.Add(topRow);

                // alanlar
                preview = new Border
                {
                    Width = 84,
                    Height = 78,
                    Margin = new Thickness(0, 3, 14, 3),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(95, 100, 110)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4)
                };
                tbH = MkTb(54); tbS = MkTb(54); tbL = MkTb(54);
                tbR = MkTb(54); tbG = MkTb(54); tbB = MkTb(54);
                tbHex = MkTb(100);
                foreach (var t in new[] { tbH, tbS, tbL, tbR, tbG, tbB, tbHex })
                {
                    t.Margin = new Thickness(0, 3, 0, 3);
                    t.TextChanged += FieldChanged;
                }

                var fields = new Grid { Margin = new Thickness(0, 18, 0, 0) };
                for (int c = 0; c < 5; c++) fields.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                for (int r = 0; r < 4; r++) fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                Action<UIElement, int, int> put = (el, r, c) => { Grid.SetRow(el, r); Grid.SetColumn(el, c); fields.Children.Add(el); };
                Func<string, TextBlock> lbl = t => new TextBlock { Text = t, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), Foreground = new SolidColorBrush(Color.FromRgb(200, 205, 215)) };

                Grid.SetRowSpan(preview, 3);
                put(preview, 0, 0);
                put(lbl("Ton:"), 0, 1); put(tbH, 0, 2);
                put(lbl("Doygun:"), 1, 1); put(tbS, 1, 2);
                put(lbl("Parlak:"), 2, 1); put(tbL, 2, 2);
                var lr = lbl("Kırmızı:"); lr.Margin = new Thickness(14, 0, 6, 0);
                var lg = lbl("Yeşil:"); lg.Margin = new Thickness(14, 0, 6, 0);
                var lb = lbl("Mavi:"); lb.Margin = new Thickness(14, 0, 6, 0);
                put(lr, 0, 3); put(tbR, 0, 4);
                put(lg, 1, 3); put(tbG, 1, 4);
                put(lb, 2, 3); put(tbB, 2, 4);
                put(lbl("Hex:"), 3, 1); put(tbHex, 3, 2);
                Grid.SetColumnSpan(tbHex, 2);
                tbHex.HorizontalAlignment = HorizontalAlignment.Left;
                right.Children.Add(fields);

                var add = MkBtn("Özel Renklere Ekle");
                add.Margin = new Thickness(0, 14, 0, 0);
                add.Click += (s, e) => { CustomColors[customNext % 16] = Result; customNext++; RefreshCustom(); };
                right.Children.Add(add);

                grid.Children.Add(right);
                Content = grid;

                RefreshCustom();
                SetRgb(initial, null);
            }

            void RefreshCustom()
            {
                for (int i = 0; i < 16; i++)
                    customSlots[i].Background = new SolidColorBrush(CustomColors[i] ?? Color.FromRgb(43, 43, 48));
            }

            void SpecAt(Point p)
            {
                H = Math.Max(0, Math.Min(SW - 1, p.X)) / (SW - 1) * 360.0;
                S = 1 - Math.Max(0, Math.Min(SH - 1, p.Y)) / (SH - 1);
                Sync(null, null);
            }

            void LumAt(Point p)
            {
                L = 1 - Math.Max(0, Math.Min(SH, p.Y)) / SH;
                Sync(null, null);
            }

            void SetRgb(Color c, TextBox skip)
            {
                double hh, ss, ll;
                RgbToHsl(c, H, out hh, out ss, out ll);
                H = hh; S = ss; L = ll;
                Sync(skip, c);
            }

            void Sync(TextBox skip, Color? exact)
            {
                Color c = exact ?? FromHsl(H, S, L);
                updating = true;
                try
                {
                    Result = c;
                    preview.Background = new SolidColorBrush(c);
                    Action<TextBox, string> set = (tb, v) => { if (tb != skip) tb.Text = v; };
                    var inv = CultureInfo.InvariantCulture;
                    set(tbH, Math.Round(H / 360.0 * 240).ToString("0", inv));
                    set(tbS, Math.Round(S * 240).ToString("0", inv));
                    set(tbL, Math.Round(L * 240).ToString("0", inv));
                    set(tbR, c.R.ToString(inv));
                    set(tbG, c.G.ToString(inv));
                    set(tbB, c.B.ToString(inv));
                    set(tbHex, Hex(c));

                    Canvas.SetLeft(crossOuter, H / 360.0 * (SW - 1) - 7.5);
                    Canvas.SetTop(crossOuter, (1 - S) * (SH - 1) - 7.5);
                    Canvas.SetLeft(cross, H / 360.0 * (SW - 1) - 5.5);
                    Canvas.SetTop(cross, (1 - S) * (SH - 1) - 5.5);
                    Canvas.SetTop(lumMark, (1 - L) * SH - 6);

                    var br = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                    br.GradientStops.Add(new GradientStop(Colors.White, 0));
                    br.GradientStops.Add(new GradientStop(FromHsl(H, S, 0.5), 0.5));
                    br.GradientStops.Add(new GradientStop(Colors.Black, 1));
                    lumBar.Background = br;
                }
                finally { updating = false; }
            }

            void FieldChanged(object sender, TextChangedEventArgs e)
            {
                if (updating) return;
                var tb = (TextBox)sender;
                if (tb == tbHex)
                {
                    Color hc;
                    if (TryColor(tb.Text, out hc)) SetRgb(Color.FromRgb(hc.R, hc.G, hc.B), tb);
                    return;
                }
                int v;
                if (!int.TryParse(tb.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return;
                if (tb == tbR || tb == tbG || tb == tbB)
                {
                    byte bv = (byte)Math.Max(0, Math.Min(255, v));
                    byte r = Result.R, g = Result.G, b = Result.B;
                    if (tb == tbR) r = bv; else if (tb == tbG) g = bv; else b = bv;
                    SetRgb(Color.FromRgb(r, g, b), tb);
                }
                else
                {
                    v = Math.Max(0, Math.Min(240, v));
                    if (tb == tbH) H = v / 240.0 * 360.0;
                    else if (tb == tbS) S = v / 240.0;
                    else L = v / 240.0;
                    Sync(tb, null);
                }
            }
        }

        // =====================================================================
        //  Yeni görsel penceresi
        // =====================================================================
        sealed class NewImageWindow : Window
        {
            static readonly (string Name, int W, int H)[] Presets =
            {
                ("HD 1280×720", 1280, 720), ("Full HD 1920×1080", 1920, 1080), ("4K 3840×2160", 3840, 2160),
                ("Kare 1080×1080", 1080, 1080), ("Story 1080×1920", 1080, 1920), ("Simge 512×512", 512, 512),
                ("Küçük 800×600", 800, 600), ("A4 dikey 2480×3508", 2480, 3508), ("A4 yatay 3508×2480", 3508, 2480)
            };
            static readonly (string Name, int A, int B)[] Ratios =
            {
                ("16:9", 16, 9), ("9:16", 9, 16), ("4:3", 4, 3), ("3:4", 3, 4), ("1:1", 1, 1),
                ("3:2", 3, 2), ("2:3", 2, 3), ("4:5", 4, 5), ("5:4", 5, 4), ("21:9", 21, 9)
            };
            static int lastW = 1280, lastH = 720, lastBg = 1;
            static Color lastCustom = Color.FromRgb(30, 144, 255);

            public int ImgW, ImgH;
            public Color Fill;

            readonly TextBox tbW, tbH;
            readonly RadioButton rbT, rbWhite, rbBlack, rbCustom;
            readonly CheckBox cbLock;
            readonly Border customSw;
            readonly TextBlock mp;
            Color custom = lastCustom;
            bool busy;
            double lockRatio = 16.0 / 9.0;

            public NewImageWindow()
            {
                Title = "Yeni Görsel";
                SizeToContent = SizeToContent.WidthAndHeight;
                ResizeMode = ResizeMode.NoResize;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
                ShowInTaskbar = false;
                Background = new SolidColorBrush(DlgBg);
                Foreground = Brushes.White;

                var outer = new StackPanel { Margin = new Thickness(22), Width = 500 };
                var inv = CultureInfo.InvariantCulture;

                outer.Children.Add(DlgLabel("BOYUT (piksel)"));
                tbW = MkTb(90, lastW.ToString(inv));
                tbH = MkTb(90, lastH.ToString(inv));
                mp = new TextBlock { Foreground = Br(142, 142, 147), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
                var swap = MkBtn("⇄"); swap.ToolTip = "Genişlik ve yüksekliği değiştir"; swap.Padding = new Thickness(10, 5, 10, 5);
                swap.Click += (s, e) =>
                {
                    int a, b;
                    if (TryDims(out a, out b)) SetDims(b, a);
                };
                var sizeRow = new StackPanel { Orientation = Orientation.Horizontal };
                sizeRow.Children.Add(tbW);
                sizeRow.Children.Add(new TextBlock { Text = "×", Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 16 });
                sizeRow.Children.Add(tbH);
                sizeRow.Children.Add(swap);
                sizeRow.Children.Add(mp);
                outer.Children.Add(sizeRow);

                cbLock = new CheckBox { Content = "Oranı kilitle (biri değişince diğeri de değişir)", Foreground = Brushes.White, Margin = new Thickness(0, 10, 0, 0), Cursor = Cursors.Hand };
                Skin(cbLock, Application_MainWindow());
                cbLock.Checked += (s, e) =>
                {
                    int a, b;
                    if (TryDims(out a, out b)) lockRatio = (double)a / b;
                };
                outer.Children.Add(cbLock);

                tbW.TextChanged += (s, e) =>
                {
                    int a;
                    if (!busy && cbLock.IsChecked == true && lockRatio > 0 && int.TryParse(tbW.Text, out a) && a > 0)
                    {
                        busy = true;
                        tbH.Text = Math.Max(1, (int)Math.Round(a / lockRatio)).ToString(inv);
                        busy = false;
                    }
                    UpdateMp();
                };
                tbH.TextChanged += (s, e) =>
                {
                    int b;
                    if (!busy && cbLock.IsChecked == true && lockRatio > 0 && int.TryParse(tbH.Text, out b) && b > 0)
                    {
                        busy = true;
                        tbW.Text = Math.Max(1, (int)Math.Round(b * lockRatio)).ToString(inv);
                        busy = false;
                    }
                    UpdateMp();
                };

                outer.Children.Add(DlgLabel("EN-BOY ORANI", 18));
                var ratioChips = new WrapPanel { Margin = new Thickness(-3, 0, 0, 0) };
                foreach (var rt in Ratios)
                {
                    var r = rt;
                    var b = MkBtn(r.Name); b.Padding = new Thickness(12, 5, 12, 5); b.FontSize = 12; b.MinWidth = 52;
                    b.Click += (s, e) => ApplyRatio(r.A, r.B);
                    ratioChips.Children.Add(b);
                }
                outer.Children.Add(ratioChips);

                outer.Children.Add(DlgLabel("HAZIR ÖLÇÜLER", 18));
                var chips = new WrapPanel { Margin = new Thickness(-3, 0, 0, 0) };
                foreach (var pr in Presets)
                {
                    var p = pr;
                    var b = MkBtn(p.Name); b.Padding = new Thickness(10, 5, 10, 5); b.FontSize = 12;
                    b.Click += (s, e) => SetDims(p.W, p.H);
                    chips.Children.Add(b);
                }
                outer.Children.Add(chips);

                outer.Children.Add(DlgLabel("ARKA PLAN", 18));
                rbT = new RadioButton { Content = "Şeffaf", GroupName = "newbg", Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
                rbWhite = new RadioButton { Content = "Beyaz", GroupName = "newbg", Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
                rbBlack = new RadioButton { Content = "Siyah", GroupName = "newbg", Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
                rbCustom = new RadioButton { Content = "Özel renk", GroupName = "newbg", Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
                customSw = new Border
                {
                    Width = 28,
                    Height = 28,
                    CornerRadius = new CornerRadius(6),
                    BorderBrush = Br(136, 136, 136),
                    BorderThickness = new Thickness(1),
                    Background = new SolidColorBrush(custom),
                    Cursor = Cursors.Hand,
                    ToolTip = "Renk paletini aç"
                };
                customSw.MouseLeftButtonDown += (s, e) =>
                {
                    var r = ColorPickerWindow.Pick(this, custom);
                    if (r.HasValue)
                    {
                        custom = Color.FromRgb(r.Value.R, r.Value.G, r.Value.B);
                        customSw.Background = new SolidColorBrush(custom);
                        rbCustom.IsChecked = true;
                    }
                };
                var bgRow = new StackPanel { Orientation = Orientation.Horizontal };
                bgRow.Children.Add(rbT); bgRow.Children.Add(rbWhite); bgRow.Children.Add(rbBlack);
                bgRow.Children.Add(rbCustom); bgRow.Children.Add(customSw);
                outer.Children.Add(bgRow);
                (lastBg == 0 ? rbT : lastBg == 1 ? rbWhite : lastBg == 2 ? rbBlack : rbCustom).IsChecked = true;

                var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 26, 0, 0) };
                var cancel = MkBtn("İptal"); cancel.MinWidth = 90; cancel.IsCancel = true;
                var ok = MkBtn("Oluştur", true); ok.MinWidth = 100; ok.IsDefault = true;
                ok.Click += (s, e) => Confirm();
                buttons.Children.Add(cancel); buttons.Children.Add(ok);
                outer.Children.Add(buttons);

                Content = outer;
                UpdateMp();
                Loaded += (s, e) => { tbW.Focus(); tbW.SelectAll(); };
            }

            static Window Application_MainWindow()
            {
                return System.Windows.Application.Current != null ? System.Windows.Application.Current.MainWindow : null;
            }

            bool TryDims(out int a, out int b)
            {
                a = 0; b = 0;
                return int.TryParse(tbW.Text, out a) && int.TryParse(tbH.Text, out b) && a > 0 && b > 0;
            }

            void SetDims(int a, int b)
            {
                var inv = CultureInfo.InvariantCulture;
                busy = true;
                tbW.Text = a.ToString(inv);
                tbH.Text = b.ToString(inv);
                busy = false;
                if (cbLock.IsChecked == true && b > 0) lockRatio = (double)a / b;
                UpdateMp();
            }

            // Mevcut en uzun kenarı koruyarak seçilen orana geçer (1920×1080 → 9:16 = 1080×1920).
            void ApplyRatio(int ra, int rb)
            {
                int a, b;
                int lng = TryDims(out a, out b) ? Math.Max(a, b) : 1920;
                lng = Math.Min(lng, 10000);
                int nw, nh;
                if (ra >= rb) { nw = lng; nh = Math.Max(1, (int)Math.Round(lng * (double)rb / ra)); }
                else { nh = lng; nw = Math.Max(1, (int)Math.Round(lng * (double)ra / rb)); }
                SetDims(nw, nh);
            }

            static int Gcd(int a, int b) { while (b != 0) { int t = a % b; a = b; b = t; } return a; }

            void UpdateMp()
            {
                int a, b;
                if (TryDims(out a, out b))
                {
                    int g = Gcd(a, b), ra = a / g, rb = b / g;
                    string ratio = (ra <= 32 && rb <= 32) ? ra + ":" + rb : ((double)a / b).ToString("0.00", CultureInfo.InvariantCulture) + ":1";
                    mp.Text = ((double)a * b / 1e6).ToString("0.0") + " MP  •  " + ratio;
                }
                else mp.Text = "";
            }

            void Confirm()
            {
                int a, b;
                if (!int.TryParse(tbW.Text, out a) || !int.TryParse(tbH.Text, out b) ||
                    a < 1 || b < 1 || a > 10000 || b > 10000 || (long)a * b > 64000000L)
                {
                    MessageBox.Show(this, "Boyutlar 1 ile 10000 piksel arasında olmalı (en fazla 64 megapiksel).",
                        "Yeni görsel", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                ImgW = a; ImgH = b;
                if (rbT.IsChecked == true) { Fill = Color.FromArgb(0, 0, 0, 0); lastBg = 0; }
                else if (rbWhite.IsChecked == true) { Fill = Colors.White; lastBg = 1; }
                else if (rbBlack.IsChecked == true) { Fill = Colors.Black; lastBg = 2; }
                else { Fill = custom; lastBg = 3; lastCustom = custom; }
                lastW = a; lastH = b;
                DialogResult = true;
            }
        }

        // =====================================================================
        //  Film efektleri
        // =====================================================================
        sealed class FilmPreset
        {
            public string Name;
            public double Sat = 1, Con = 1, Bri = 0, Fade = 0, Vig = 0;
            public double GR = 1, GG = 1, GB = 1;      // kanal kazancı
            public double SR, SG, SB;                  // gölge tonu
            public double HR, HG, HB;                  // açık ton tonu
        }

        static class FilmFx
        {
            static FilmPreset F(string n, double sat = 1, double con = 1, double bri = 0, double fade = 0, double vig = 0,
                double gr = 1, double gg = 1, double gb = 1,
                double sr = 0, double sg = 0, double sb = 0,
                double hr = 0, double hg = 0, double hb = 0)
            {
                return new FilmPreset
                {
                    Name = n,
                    Sat = sat,
                    Con = con,
                    Bri = bri,
                    Fade = fade,
                    Vig = vig,
                    GR = gr,
                    GG = gg,
                    GB = gb,
                    SR = sr,
                    SG = sg,
                    SB = sb,
                    HR = hr,
                    HG = hg,
                    HB = hb
                };
            }

            public static readonly FilmPreset[] Presets =
            {
                F("Sinema", sat: .9, con: 1.15, bri: -.02, fade: .03, vig: .25, gb: 1.02, sr: -.01, sg: .02, sb: .05, hr: .05, hg: .02, hb: -.03),
                F("Çapraz İşleme", sat: 1.3, con: 1.2, gr: 1.03, gb: .95, sg: .02, sb: .10, hr: .08, hg: .08, hb: -.08),
                F("Velvia", sat: 1.5, con: 1.2, bri: -.01, vig: .10, gr: 1.02, gb: 1.02),
                F("Provia", sat: 1.15, con: 1.08, gb: 1.02),
                F("Portra", sat: .9, con: .95, bri: .03, fade: .03, gr: 1.04, gb: .96, sr: .01, hr: .03, hg: .01, hb: -.02),
                F("Agfa", sat: 1.1, con: 1.1, fade: .04, vig: .15, gr: 1.05, gb: .93, sr: .02, sb: -.01, hr: .04, hg: .03, hb: -.04),
                F("Bandicoot", sat: 1.4, con: 1.15, bri: .02, vig: .20, gr: 1.08, gb: .90, sr: .03, sg: -.01, sb: -.03, hr: .06, hg: .04, hb: -.05),
                F("Kodak Gold", sat: 1.2, con: 1.05, bri: .02, gr: 1.08, gg: 1.03, gb: .88, hr: .05, hg: .04, hb: -.06),
                F("Fuji Superia", sat: 1.2, con: 1.1, gr: .97, gg: 1.04, gb: 1.03, sg: .02, sb: .03, hg: .03),
                F("Ektar", sat: 1.45, con: 1.15, gr: 1.03, gb: .98),
                F("Soğuk Mavi", sat: .9, con: 1.05, gr: .92, gb: 1.10, sg: .02, sb: .06),
                F("Gün Batımı", sat: 1.2, con: 1.08, vig: .25, gr: 1.12, gg: .98, gb: .82, hr: .07, hg: .02, hb: -.06),
                F("Retro", sat: .75, con: .92, bri: .02, fade: .08, vig: .30, gr: 1.05, gb: .90, hr: .05, hg: .03, hb: -.04),
                F("Vintage", sat: .6, con: .9, fade: .12, vig: .35, gr: 1.06, gg: 1.02, gb: .88),
                F("Noir", sat: 0, con: 1.35, bri: -.03, vig: .40),
                F("Matrix", sat: .8, con: 1.15, gr: .80, gg: 1.10, gb: .85, sr: -.02, sg: .04, sb: -.02),
                F("Turkuaz-Turuncu", sat: 1.2, con: 1.12, sr: -.05, sg: .04, sb: .08, hr: .09, hg: .03, hb: -.07),
                F("Pastel", sat: .7, con: .85, bri: .08, fade: .06, gr: 1.02, gb: 1.04),
                F("Dramatik", sat: .85, con: 1.5, bri: -.04, vig: .45),
                F("Solgun", sat: .55, con: .85, bri: .02, fade: .10),
                F("Sepya", sat: 0, con: 1.05, gr: 1.15, gg: .98, gb: .75),
                F("Gece", sat: .8, con: 1.2, bri: -.10, vig: .45, gr: .80, gg: .90, gb: 1.20),
                F("Güneşli", sat: 1.2, con: 1.05, bri: .05, gr: 1.08, gg: 1.04, gb: .92),
                F("Kış", sat: .7, con: 1.05, bri: .04, gr: .95, gb: 1.10, hb: .04, hg: .01),
                F("Orman", sat: 1.15, con: 1.08, gr: .95, gg: 1.08, gb: .95, sg: .03)
            };

            static double Cl(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
            static byte To8(double v) { return (byte)(v <= 0 ? 0 : v >= 1 ? 255 : (int)(v * 255 + 0.5)); }

            // k: 0..1 şiddet. p == null ise yalnızca (varsa) griskala uygulanır.
            public static void Apply(byte[] src, byte[] dst, int w, int h, FilmPreset p, double k, bool gray)
            {
                double cx = (w - 1) / 2.0, cy = (h - 1) / 2.0;
                double ix = cx > 0 ? 1.0 / cx : 0, iy = cy > 0 ? 1.0 / cy : 0;
                Parallel.For(0, h, y =>
                {
                    double dy = (y - cy) * iy;
                    for (int x = 0; x < w; x++)
                    {
                        int i = (y * w + x) * 4;
                        byte al = src[i + 3];
                        if (al == 0)
                        {
                            dst[i] = src[i]; dst[i + 1] = src[i + 1]; dst[i + 2] = src[i + 2]; dst[i + 3] = 0;
                            continue;
                        }
                        double r0 = src[i + 2] / 255.0, g0 = src[i + 1] / 255.0, b0 = src[i] / 255.0;
                        double r = r0, g = g0, b = b0;
                        if (p != null)
                        {
                            // kontrast + parlaklık
                            r = (r - .5) * p.Con + .5 + p.Bri;
                            g = (g - .5) * p.Con + .5 + p.Bri;
                            b = (b - .5) * p.Con + .5 + p.Bri;
                            // doygunluk
                            double l = .299 * r + .587 * g + .114 * b;
                            r = l + (r - l) * p.Sat; g = l + (g - l) * p.Sat; b = l + (b - l) * p.Sat;
                            // kanal kazancı
                            r *= p.GR; g *= p.GG; b *= p.GB;
                            // gölge / açık ton renklendirme
                            l = Cl(.299 * r + .587 * g + .114 * b);
                            double sh = 1 - l, hi = l;
                            r += p.SR * sh + p.HR * hi;
                            g += p.SG * sh + p.HG * hi;
                            b += p.SB * sh + p.HB * hi;
                            // solgunluk (kalkan siyahlar)
                            if (p.Fade > 0)
                            {
                                r = p.Fade + r * (1 - p.Fade);
                                g = p.Fade + g * (1 - p.Fade);
                                b = p.Fade + b * (1 - p.Fade);
                            }
                            // vinyet
                            if (p.Vig > 0)
                            {
                                double dx = (x - cx) * ix;
                                double f = 1 - p.Vig * ((dx * dx + dy * dy) / 2.0);
                                r *= f; g *= f; b *= f;
                            }
                            // şiddet
                            r = r0 + (Cl(r) - r0) * k;
                            g = g0 + (Cl(g) - g0) * k;
                            b = b0 + (Cl(b) - b0) * k;
                        }
                        if (gray)
                        {
                            double l2 = .299 * r + .587 * g + .114 * b;
                            r = g = b = l2;
                        }
                        dst[i] = To8(b); dst[i + 1] = To8(g); dst[i + 2] = To8(r); dst[i + 3] = al;
                    }
                });
            }
        }

        sealed class FilmEffectWindow : Window
        {
            readonly byte[] thumbSrc, prevSrc;
            readonly int tw, th, pw, ph;
            readonly Image preview;
            readonly TextBlock caption;
            readonly Border[] cells;
            readonly Image[] thumbs;
            readonly CheckBox cbGray, cbPrev;
            readonly RadioButton rbLow, rbMid, rbHigh;
            int selected;
            bool ready;

            public FilmPreset SelectedPreset { get { return FilmFx.Presets[selected]; } }
            public double StrengthValue { get { return rbLow.IsChecked == true ? 0.4 : rbHigh.IsChecked == true ? 1.0 : 0.7; } }
            public bool Gray { get { return cbGray.IsChecked == true; } }
            string StrengthName { get { return rbLow.IsChecked == true ? "Düşük" : rbHigh.IsChecked == true ? "Yüksek" : "Orta"; } }

            public FilmEffectWindow(byte[] srcPixels, int srcW, int srcH)
            {
                Title = "Film Efekti";
                Width = 1000; Height = 650; MinWidth = 820; MinHeight = 520;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
                ShowInTaskbar = false;
                Background = new SolidColorBrush(DlgBg);
                Foreground = Brushes.White;

                var t = Downscale(srcPixels, srcW, srcH, 110);
                thumbSrc = t.p; tw = t.w; th = t.h;
                var pv = Downscale(srcPixels, srcW, srcH, 640);
                prevSrc = pv.p; pw = pv.w; ph = pv.h;

                var root = new Grid { Margin = new Thickness(14) };
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(11, GridUnitType.Star) });
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10, GridUnitType.Star) });
                root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                // ---------- sol: efekt küçük resimleri ----------
                var presets = FilmFx.Presets;
                cells = new Border[presets.Length];
                thumbs = new Image[presets.Length];
                var wrap = new WrapPanel { Margin = new Thickness(6) };
                for (int i = 0; i < presets.Length; i++)
                {
                    int idx = i;
                    var img = new Image { Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    thumbs[i] = img;
                    var frame = new Border
                    {
                        Width = 92,
                        Height = 92,
                        Background = new SolidColorBrush(Color.FromRgb(21, 22, 26)),
                        CornerRadius = new CornerRadius(10),
                        Clip = new RectangleGeometry(new Rect(0, 0, 92, 92), 10, 10),
                        Child = img
                    };
                    var label = new TextBlock
                    {
                        Text = presets[i].Name,
                        Foreground = Brushes.White,
                        FontSize = 12,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        MaxWidth = 96,
                        Margin = new Thickness(0, 5, 0, 0)
                    };
                    var sp = new StackPanel();
                    sp.Children.Add(frame); sp.Children.Add(label);
                    var cell = new Border
                    {
                        Width = 108,
                        Padding = new Thickness(6),
                        Margin = new Thickness(2),
                        CornerRadius = new CornerRadius(8),
                        Background = Brushes.Transparent,
                        Cursor = Cursors.Hand,
                        Child = sp
                    };
                    cell.MouseLeftButtonDown += (s, e) => Select(idx);
                    cells[i] = cell;
                    wrap.Children.Add(cell);
                }
                var leftBox = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(42, 43, 48)),
                    CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(0, 0, 12, 0),
                    Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = wrap }
                };
                root.Children.Add(leftBox);

                // ---------- sağ: önizleme ----------
                preview = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(12, 40, 12, 12) };
                RenderOptions.SetBitmapScalingMode(preview, BitmapScalingMode.HighQuality);
                caption = new TextBlock
                {
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 14,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 12, 0, 0),
                    Effect = new DropShadowEffect { ShadowDepth = 1, BlurRadius = 4, Opacity = 0.9, Color = Colors.Black }
                };
                var pg = new Grid();
                pg.Children.Add(preview);
                pg.Children.Add(caption);
                var rightBox = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(24, 25, 28)),
                    CornerRadius = new CornerRadius(10),
                    Child = pg
                };
                Grid.SetColumn(rightBox, 1);
                root.Children.Add(rightBox);

                // ---------- alt satır ----------
                cbGray = new CheckBox { Content = "Griskala", Margin = new Thickness(6, 0, 26, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
                rbLow = new RadioButton { Content = "Düşük", GroupName = "filmStrength", Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
                rbMid = new RadioButton { Content = "Orta", GroupName = "filmStrength", IsChecked = true, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
                rbHigh = new RadioButton { Content = "Yüksek", GroupName = "filmStrength", VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
                var bottomLeft = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 12, 0) };
                bottomLeft.Children.Add(cbGray); bottomLeft.Children.Add(rbLow); bottomLeft.Children.Add(rbMid); bottomLeft.Children.Add(rbHigh);
                Grid.SetRow(bottomLeft, 1);
                root.Children.Add(bottomLeft);

                cbPrev = new CheckBox { Content = "Önizleme", IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
                var ok = MkBtn("TAMAM", true); ok.MinWidth = 100; ok.IsDefault = true;
                ok.Click += (s, e) => DialogResult = true;
                var cancel = MkBtn("İptal"); cancel.MinWidth = 90; cancel.IsCancel = true;
                var bp = new StackPanel { Orientation = Orientation.Horizontal };
                bp.Children.Add(ok); bp.Children.Add(cancel);
                var bottomRight = new DockPanel { Margin = new Thickness(0, 12, 0, 0), LastChildFill = false };
                DockPanel.SetDock(bp, Dock.Right);
                bottomRight.Children.Add(bp);
                DockPanel.SetDock(cbPrev, Dock.Left);
                bottomRight.Children.Add(cbPrev);
                Grid.SetRow(bottomRight, 1); Grid.SetColumn(bottomRight, 1);
                root.Children.Add(bottomRight);

                Content = root;

                RoutedEventHandler all = (s, e) => { if (ready) { RefreshThumbs(); RefreshPreview(); } };
                cbGray.Checked += all; cbGray.Unchecked += all;
                rbLow.Checked += all; rbMid.Checked += all; rbHigh.Checked += all;
                RoutedEventHandler prevOnly = (s, e) => { if (ready) RefreshPreview(); };
                cbPrev.Checked += prevOnly; cbPrev.Unchecked += prevOnly;

                ready = true;
                RefreshThumbs();
                Select(0);
            }

            void Select(int i)
            {
                selected = i;
                for (int k = 0; k < cells.Length; k++)
                    cells[k].Background = k == i ? new SolidColorBrush(Color.FromArgb(0x99, 10, 132, 255)) : (Brush)Brushes.Transparent;
                RefreshPreview();
            }

            void RefreshThumbs()
            {
                var dst = new byte[thumbSrc.Length];
                double k = StrengthValue; bool g = Gray;
                for (int i = 0; i < FilmFx.Presets.Length; i++)
                {
                    FilmFx.Apply(thumbSrc, dst, tw, th, FilmFx.Presets[i], k, g);
                    var bs = BitmapSource.Create(tw, th, 96, 96, PixelFormats.Bgra32, null, dst, tw * 4);
                    bs.Freeze();
                    thumbs[i].Source = bs;
                }
            }

            void RefreshPreview()
            {
                byte[] shown = prevSrc;
                bool on = cbPrev.IsChecked == true;
                if (on)
                {
                    shown = new byte[prevSrc.Length];
                    FilmFx.Apply(prevSrc, shown, pw, ph, SelectedPreset, StrengthValue, Gray);
                }
                var bs = BitmapSource.Create(pw, ph, 96, 96, PixelFormats.Bgra32, null, shown, pw * 4);
                bs.Freeze();
                preview.Source = bs;
                caption.Text = SelectedPreset.Name + " - " + StrengthName;
                caption.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        // =====================================================================
        //  Yazı düzenleme penceresi
        // =====================================================================
        sealed class TextEditWindow : Window
        {
            public string EditedText => editor.Text;
            public FontFamily EditedFont => font.SelectedItem as FontFamily ?? new FontFamily(string.IsNullOrWhiteSpace(font.Text) ? "Segoe UI" : font.Text);
            public double EditedSize => double.TryParse(sizeBox.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out double v) ? Math.Max(8, Math.Min(400, v)) : 48;
            public string EditedColor => colorBox.Text;
            public bool IsBold => bold.IsChecked == true;
            public bool IsItalic => italic.IsChecked == true;
            public TextAlignment EditedAlignment => alignment.SelectedIndex == 1 ? TextAlignment.Center : alignment.SelectedIndex == 2 ? TextAlignment.Right : TextAlignment.Left;
            public event EventHandler PreviewChanged;
            void RaisePreview() => PreviewChanged?.Invoke(this, EventArgs.Empty);
            readonly TextBox editor;
            readonly ComboBox font, alignment;
            readonly TextBox sizeBox, colorBox;
            readonly CheckBox bold, italic;
            readonly Border colorPrev;

            public TextEditWindow(FloatObject item)
            {
                Title = "Metin Düzenleyici"; Width = 620; Height = 640; MinWidth = 500; MinHeight = 560;
                WindowStartupLocation = WindowStartupLocation.CenterOwner; ResizeMode = ResizeMode.CanResize;
                Background = new SolidColorBrush(DlgBg); Foreground = Brushes.White;

                var outer = new StackPanel { Margin = new Thickness(20) };
                outer.Children.Add(DlgLabel("METİN İÇERİĞİ"));
                editor = new TextBox
                {
                    Text = item.TextValue ?? item.Text?.Text ?? "",
                    AcceptsReturn = true,
                    AcceptsTab = true,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    MinHeight = 150,
                    FontSize = 15,
                    Padding = new Thickness(10),
                    Background = new SolidColorBrush(Color.FromRgb(24, 25, 28)),
                    Foreground = Brushes.White,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(75, 78, 85)),
                    CaretBrush = Brushes.White
                };
                outer.Children.Add(editor);
                outer.Children.Add(DlgLabel("YAZI BİÇİMLENDİRME", 18));

                // yazı tipi + boyut
                var row1 = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 10) };
                sizeBox = MkTb(72, (item.Text?.FontSize ?? 48).ToString("0", CultureInfo.InvariantCulture));
                sizeBox.ToolTip = "Punto / piksel boyutu";
                DockPanel.SetDock(sizeBox, Dock.Right);
                row1.Children.Add(sizeBox);
                font = new ComboBox
                {
                    ItemsSource = Fonts.SystemFontFamilies.OrderBy(f => f.Source).ToList(),
                    SelectedItem = item.Text?.FontFamily ?? new FontFamily("Segoe UI"),
                    IsEditable = true,
                    Foreground = Brushes.Black,
                    Margin = new Thickness(0, 0, 10, 0),
                    Padding = new Thickness(5)
                };
                row1.Children.Add(font);
                outer.Children.Add(row1);

                // kalın / italik
                var row2 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
                bold = new CheckBox { Content = "Kalın", IsChecked = item.Text?.FontWeight == FontWeights.Bold, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
                italic = new CheckBox { Content = "İtalik", IsChecked = item.Text?.FontStyle == FontStyles.Italic, VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
                row2.Children.Add(bold); row2.Children.Add(italic);
                outer.Children.Add(row2);

                // renk: önizleme + hex + palet düğmesi
                outer.Children.Add(DlgLabel("YAZI RENGİ", 4));
                var row3 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
                string startHex = item.Text?.Foreground is SolidColorBrush scb ? Hex(scb.Color) : "#FFFFFF";
                colorPrev = new Border
                {
                    Width = 30,
                    Height = 30,
                    CornerRadius = new CornerRadius(6),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(136, 136, 136)),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 8, 0),
                    Cursor = Cursors.Hand,
                    ToolTip = "Renk paletini aç"
                };
                colorBox = MkTb(110, startHex);
                var paletteBtn = MkBtn("Renk paleti…");
                paletteBtn.Margin = new Thickness(8, 0, 0, 0);
                paletteBtn.Padding = new Thickness(12, 5, 12, 5);
                Action openPalette = () =>
                {
                    Color cur;
                    if (!TryColor(colorBox.Text, out cur)) cur = Colors.White;
                    var r = ColorPickerWindow.Pick(this, cur);
                    if (r.HasValue) colorBox.Text = Hex(r.Value);
                };
                colorPrev.MouseLeftButtonDown += (s, e) => openPalette();
                paletteBtn.Click += (s, e) => openPalette();
                row3.Children.Add(colorPrev); row3.Children.Add(colorBox); row3.Children.Add(paletteBtn);
                outer.Children.Add(row3);

                var quick = new WrapPanel { Margin = new Thickness(-2, 0, 0, 12) };
                foreach (var hx in QuickColors)
                {
                    var sw = new Border
                    {
                        Width = 22,
                        Height = 22,
                        Margin = new Thickness(2),
                        CornerRadius = new CornerRadius(5),
                        Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hx)),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(110, 115, 125)),
                        BorderThickness = new Thickness(1),
                        Cursor = Cursors.Hand,
                        ToolTip = hx
                    };
                    string hh = hx;
                    sw.MouseLeftButtonDown += (s, e) => colorBox.Text = hh;
                    quick.Children.Add(sw);
                }
                outer.Children.Add(quick);

                // hizalama
                outer.Children.Add(DlgLabel("HİZALAMA", 4));
                alignment = new ComboBox
                {
                    Items = { "Sola hizala", "Ortala", "Sağa hizala" },
                    SelectedIndex = item.Text?.TextAlignment == TextAlignment.Center ? 1 : item.Text?.TextAlignment == TextAlignment.Right ? 2 : 0,
                    Foreground = Brushes.Black,
                    Padding = new Thickness(5),
                    Width = 200,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 18)
                };
                outer.Children.Add(alignment);

                var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                var cancel = MkBtn("İptal"); cancel.MinWidth = 90; cancel.IsCancel = true;
                var ok = MkBtn("Uygula", true); ok.MinWidth = 100; ok.IsDefault = true;
                ok.Click += (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(EditedText)) { MessageBox.Show(this, "Metin boş olamaz.", "Yazı", MessageBoxButton.OK, MessageBoxImage.Information); return; }
                    Color tmp;
                    if (!TryColor(EditedColor, out tmp)) { MessageBox.Show(this, "Geçerli bir renk gir. Örnek: #FFFFFF", "Renk", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
                    DialogResult = true;
                };
                buttons.Children.Add(cancel); buttons.Children.Add(ok);
                outer.Children.Add(buttons);

                var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = outer };
                Content = scroll;

                Action syncPrev = () =>
                {
                    Color c;
                    if (TryColor(colorBox.Text, out c)) colorPrev.Background = new SolidColorBrush(c);
                };
                syncPrev();

                editor.TextChanged += (s, e) => RaisePreview();
                sizeBox.TextChanged += (s, e) => RaisePreview();
                colorBox.TextChanged += (s, e) => { syncPrev(); RaisePreview(); };
                font.SelectionChanged += (s, e) => RaisePreview();
                font.LostKeyboardFocus += (s, e) => RaisePreview();
                alignment.SelectionChanged += (s, e) => RaisePreview();
                bold.Checked += (s, e) => RaisePreview(); bold.Unchecked += (s, e) => RaisePreview();
                italic.Checked += (s, e) => RaisePreview(); italic.Unchecked += (s, e) => RaisePreview();
                Loaded += (s, e) => { editor.Focus(); editor.CaretIndex = editor.Text.Length; };
            }
        }

        enum Tool { Select, Wand, Eraser, Brush, Effect, Clone, Picker, Text, Shape, Stamp, Crop }
        enum Fx { Gray, Sepia, Invert, Mosaic, Jitter, Crystal, Blur, Brighten, Deepen, Darken, SmartBlur, Sharpen }

        static readonly string[] EffectNames =
        {
            "Griskala", "Eskitme", "Siyah ve Beyaz Tersi", "Mozaik", "Jitter", "Kristalize",
            "Bulanıklaştırma", "Parlaklaştır", "Derinleştir", "Koyulaştır", "Akıllı Blur (Açık Ten)", "Keskinleştir"
        };

        static readonly string[][] ShapeKinds =
        {
            new[] { "rect", "Dikdörtgen" }, new[] { "round", "Yuvarlak köşeli" }, new[] { "ellipse", "Elips / Daire" },
            new[] { "triangle", "Üçgen" }, new[] { "diamond", "Elmas" }, new[] { "pentagon", "Beşgen" },
            new[] { "hexagon", "Altıgen" }, new[] { "star", "Yıldız" }, new[] { "heart", "Kalp" },
            new[] { "cross", "Artı" }, new[] { "line", "Çizgi" }, new[] { "arrow", "Ok" }
        };

        static readonly string[] QuickColors =
        {
            "#000000", "#FFFFFF", "#FF3B30", "#FF9500", "#FFCC00", "#34C759",
            "#00C7BE", "#0A84FF", "#5E5CE6", "#BF5AF2", "#FF2D55", "#8E8E93"
        };

        static readonly string[] ImgExt = { ".png", ".jpg", ".jpeg", ".bmp", ".webp", ".gif", ".tif", ".tiff" };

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

        // düz çizgi / efekt fırçası
        Point? lastStrokeEnd;
        bool straightActive;
        Point lineStart;
        byte[] strokeBase;
        byte[] effBase, effMask;
        Fx effKind;
        double effT;
        readonly Dictionary<int, int> mosaicCache = new Dictionary<int, int>();
        float[] bilTable;

        // orta tuşla fırça boyutu
        bool sizingBrush;
        double sizeStartX, sizeStartVal;

        // şekil çizimi
        bool drawingShape;
        FloatObject shapeDraft;
        Point shapeStart;
        string curShape = "rect";
        bool suppressShapeChange;

        readonly List<FloatObject> floatObjects = new List<FloatObject>();
        FloatObject selectedFloat;
        bool draggingFloat, panning, resizingFloat, rotatingFloat;
        bool suppressAngleChange, suppressStampChange;
        Point dragStart, panStart;
        double rotateStartAngle, rotateStartMouseAngle;
        double floatStartX, floatStartY, floatStartWidth, floatStartHeight, floatStartFontSize;
        Point scrollStart, panLast;
        Border rotateHandle, resizeHandle, rightResizeHandle, bottomResizeHandle, deleteHandle;
        System.Windows.Shapes.Rectangle selFrame;
        string activeResizeHandle = "RESIZE";

        public MainWindow()
        {
            InitializeComponent();
            Loaded += (s, e) => UpdateHistoryButtons();
        }

        void UpdateHistoryButtons()
        {
            bool canUndo = Ready && undo.Count > 0;
            bool canRedo = Ready && redo.Count > 0;

            if (btnUndo != null) btnUndo.IsEnabled = canUndo;
            if (btnRedo != null) btnRedo.IsEnabled = canRedo;
            if (btnResetAll != null) btnResetAll.IsEnabled = canUndo;
        }

        bool Ready => px != null;

        static bool IsBrushTool(Tool t) => t == Tool.Eraser || t == Tool.Brush || t == Tool.Clone || t == Tool.Effect;
        static bool IsLine(string k) => k == "line" || k == "arrow";
        static double LineBoxHeight(double sw) => Math.Max(30, sw * 4 + 10);
        static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        static bool TryColor(string s, out Color c)
        {
            c = Colors.Black;
            try
            {
                var v = ColorConverter.ConvertFromString((s ?? "").Trim());
                if (v is Color cc) { c = cc; return true; }
            }
            catch { }
            return false;
        }

        Tool Cur()
        {
            if (rbSelect.IsChecked == true) return Tool.Select;
            if (rbEraser.IsChecked == true) return Tool.Eraser;
            if (rbBrush.IsChecked == true) return Tool.Brush;
            if (rbEffect.IsChecked == true) return Tool.Effect;
            if (rbClone.IsChecked == true) return Tool.Clone;
            if (rbPicker.IsChecked == true) return Tool.Picker;
            if (rbText.IsChecked == true) return Tool.Text;
            if (rbShape.IsChecked == true) return Tool.Shape;
            if (rbStamp.IsChecked == true) return Tool.Stamp;
            if (rbCrop.IsChecked == true) return Tool.Crop;
            return Tool.Wand;
        }

        Color GetColor()
        {
            Color c;
            return TryColor(tbColor.Text, out c) ? c : Colors.Black;
        }

        Color GetStrokeColor()
        {
            Color c;
            return TryColor(tbStroke.Text, out c) ? c : Colors.White;
        }

        void Window_Loaded(object s, RoutedEventArgs e)
        {
            BuildAdjustBar();   // <-- bunu ekle

            // hızlı renk paletleri (ana renk ve çerçeve rengi)
            BuildQuickPalette(presets, tbColor);
            BuildQuickPalette(strokePresets, tbStroke);

            // şekil seçici (ikonlar şekil geometrisinden üretilir)
            foreach (var k in ShapeKinds)
            {
                var icon = new ShapePath
                {
                    Data = BuildShapeGeometry(k[0], 22, 22, 2),
                    Stroke = new SolidColorBrush(Color.FromRgb(230, 230, 235)),
                    StrokeThickness = 1.7,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Width = 22,
                    Height = 22,
                    Stretch = Stretch.None
                };
                var chip = new RadioButton
                {
                    GroupName = "shapeKind",
                    Style = (Style)FindResource("ShapeChip"),
                    Content = icon,
                    ToolTip = k[1],
                    Tag = k[0],
                    IsChecked = k[0] == curShape
                };
                chip.Checked += ShapeKind_Checked;
                shapeKinds.Children.Add(chip);
            }

            cbEffect.ItemsSource = EffectNames;
            cbEffect.SelectedIndex = 0;

            status.Text = (string)rbSelect.Tag;
            floatLayer.IsHitTestVisible = true;
            gizmoLayer.IsHitTestVisible = true;
            if (canvasBgMode != null) canvasBgMode.SelectedIndex = 0;
            ApplyCanvasBackground("Kareli");
            UpdatePanels();
        }

        // ---------- Renk paleti ----------
        static Color FromHsl(double hue, double sat, double lig)
        {
            double c = (1 - Math.Abs(2 * lig - 1)) * sat;
            double hp = hue / 60.0;
            double x = c * (1 - Math.Abs(hp % 2 - 1));
            double r = 0, g = 0, b = 0;
            if (hp < 1) { r = c; g = x; }
            else if (hp < 2) { r = x; g = c; }
            else if (hp < 3) { g = c; b = x; }
            else if (hp < 4) { g = x; b = c; }
            else if (hp < 5) { r = x; b = c; }
            else { r = c; b = x; }
            double m = lig - c / 2;
            return Color.FromRgb(
                (byte)Math.Max(0, Math.Min(255, Math.Round((r + m) * 255))),
                (byte)Math.Max(0, Math.Min(255, Math.Round((g + m) * 255))),
                (byte)Math.Max(0, Math.Min(255, Math.Round((b + m) * 255))));
        }

        void BuildQuickPalette(Panel host, TextBox target)
        {
            foreach (var hex in QuickColors)
            {
                var sw = new Border
                {
                    Width = 22,
                    Height = 22,
                    Margin = new Thickness(2),
                    CornerRadius = new CornerRadius(5),
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(110, 115, 125)),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    ToolTip = hex
                };
                string h2 = hex;
                sw.MouseLeftButtonDown += (a, b) => { target.Text = h2; b.Handled = true; };
                host.Children.Add(sw);
            }
            var more = new Border
            {
                Width = 22,
                Height = 22,
                Margin = new Thickness(2),
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(Color.FromRgb(58, 58, 64)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(110, 115, 125)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = "Tüm renk paleti",
                Child = new TextBlock { Text = "⋯", Foreground = Brushes.White, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            more.MouseLeftButtonDown += (a, b) => { PickInto(target); b.Handled = true; };
            host.Children.Add(more);
        }

        // Windows tarzı renk penceresini açar; seçilen rengi kutuya yazar.
        void PickInto(TextBox target)
        {
            Color c;
            if (!TryColor(target.Text, out c)) c = Colors.Black;
            var r = ColorPickerWindow.Pick(this, c);
            if (r.HasValue) target.Text = Hex(r.Value);
        }

        void ColorPreview_Click(object sender, MouseButtonEventArgs e) { PickInto(tbColor); e.Handled = true; }
        void StrokePreview_Click(object sender, MouseButtonEventArgs e) { PickInto(tbStroke); e.Handled = true; }

        // ---------- Bağlamsal sağ panel ----------
        static void Vis(UIElement el, bool v) { if (el != null) el.Visibility = v ? Visibility.Visible : Visibility.Collapsed; }

        string CurToolTag()
        {
            foreach (var rb in new[] { rbSelect, rbWand, rbEraser, rbBrush, rbEffect, rbClone, rbPicker, rbText, rbShape, rbStamp, rbCrop })
                if (rb.IsChecked == true) return rb.Tag as string ?? "";
            return "";
        }

        void UpdateCropInfo()
        {
            if (cropInfo == null) return;
            bool has = sel.Width >= 2 && sel.Height >= 2;
            cropInfo.Text = has ? $"Seçim: {sel.Width} × {sel.Height} px" : "Seçim yok — görsel üzerinde sürükleyerek alan çiz.";
            if (btnCropApply != null) btnCropApply.IsEnabled = has;
        }

        void UpdatePanels()
        {
            if (secColor == null || rbSelect == null) return;
            var t = Cur();
            var sf = selectedFloat;
            bool selShape = sf != null && sf.IsShape;
            bool selText = sf != null && sf.IsText;
            bool selImage = sf != null && !sf.IsText && !sf.IsShape;
            bool shapeCtx = t == Tool.Shape || selShape;
            string kind = selShape ? sf.Kind : curShape;
            bool line = shapeCtx && IsLine(kind);

            Vis(secImage, t == Tool.Select && sf == null);

            Vis(secColor, t == Tool.Brush || t == Tool.Picker || t == Tool.Text || shapeCtx);
            hdrColor.Text = shapeCtx ? (line ? "ÇİZGİ / OK RENGİ" : "DOLGU RENGİ")
                          : t == Tool.Picker ? "SEÇİLEN RENK"
                          : t == Tool.Text ? "YENİ YAZI RENGİ"
                          : "FIRÇA RENGİ";

            Vis(secBrush, IsBrushTool(t));
            Vis(cbAligned, t == Tool.Clone);
            Vis(cbStraight, t != Tool.Clone);
            Vis(secEffect, t == Tool.Effect);
            Vis(secWand, t == Tool.Wand);
            Vis(secCrop, t == Tool.Crop);

            Vis(secShape, shapeCtx);
            Vis(shapeKinds, t == Tool.Shape);
            Vis(shapeFillStroke, !line);
            Vis(shapeStrokeColor, !line);
            lblStrokeW.Text = line ? "Çizgi kalınlığı" : "Çerçeve kalınlığı";

            Vis(secPhoto, t == Tool.Stamp || selImage);
            Vis(secText, selText);
            Vis(secObject, sf != null);
            Vis(secApply, floatObjects.Count > 0);
            UpdateCropInfo();

            string title;
            switch (t)
            {
                case Tool.Select: title = sf == null ? "Seçim aracı" : selText ? "Seçili yazı" : selShape ? "Seçili şekil" : "Seçili fotoğraf"; break;
                case Tool.Wand: title = "Sihirli değnek"; break;
                case Tool.Eraser: title = "Silgi"; break;
                case Tool.Brush: title = "Fırça"; break;
                case Tool.Effect: title = "Efekt fırçası"; break;
                case Tool.Clone: title = "Klon pulu"; break;
                case Tool.Picker: title = "Damlalık"; break;
                case Tool.Text: title = "Yazı"; break;
                case Tool.Shape: title = "Şekil çiz"; break;
                case Tool.Stamp: title = "Fotoğraf yerleştir"; break;
                default: title = "Kırpma"; break;
            }
            panelTitle.Text = title;
            panelHint.Text = (t == Tool.Select && sf != null)
                ? "Sürükle: taşı • köşe: boyutlandır • yuvarlak: döndür • Del: sil • PageUp/PageDown: sırala"
                : CurToolTag();
        }

        void Color_Changed(object s, TextChangedEventArgs e)
        {
            if (colorPreview == null) return;
            Color c;
            bool ok = TryColor(tbColor.Text, out c);
            if (ok) colorPreview.Background = new SolidColorBrush(c);
            if (ok && IsLoaded && !suppressShapeChange && selectedFloat != null && selectedFloat.IsShape &&
                (Cur() == Tool.Select || Cur() == Tool.Shape))
                ApplyPanelToShape(selectedFloat);
        }

        void Stroke_Changed(object s, TextChangedEventArgs e)
        {
            if (strokePreview == null) return;
            Color c;
            bool ok = TryColor(tbStroke.Text, out c);
            if (ok) strokePreview.Background = new SolidColorBrush(c);
            if (ok && IsLoaded && !suppressShapeChange && selectedFloat != null && selectedFloat.IsShape && !IsLine(selectedFloat.Kind))
                ApplyPanelToShape(selectedFloat);
        }

        void Tool_Checked(object s, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            status.Text = (string)((FrameworkElement)s).Tag;
            var t = Cur();
            img.Cursor = t == Tool.Select ? Cursors.Arrow : IsBrushTool(t) ? Cursors.None : Cursors.Cross;
            // Fırça / şekil gibi araçlarda nesnelerin altındaki resme de çizebilmek için
            // nesneler yalnızca Seç aracındayken fareyi yakalar.
            floatLayer.IsHitTestVisible = t == Tool.Select;
            lastStrokeEnd = null;
            // Başka araca geçince seçili nesne bırakılır; panelde yapılan renk/kalınlık değişikliği
            // yanlışlıkla eski nesneyi değiştirmesin.
            if (t != Tool.Select && selectedFloat != null) SelectFloat(null);
            // Kırpma aracından çıkınca eski seçim alanı kalmasın.
            if (t != Tool.Crop) ClearSel();
            UpdatePanels();
            UpdateRings(curX, curY);
        }

        void ShapeKind_Checked(object s, RoutedEventArgs e)
        {
            var rb = s as RadioButton;
            if (rb == null) return;
            curShape = (string)rb.Tag;
            if (IsLoaded) { rbShape.IsChecked = true; UpdatePanels(); }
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

        static BitmapSource Normalize(BitmapSource s)
        {
            var (p, bw, bh) = Read(s);
            var r = BitmapSource.Create(bw, bh, 96, 96, PixelFormats.Bgra32, null, p, bw * 4);
            r.Freeze();
            return r;
        }

        BitmapSource ToSource() => BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);

        const string ImgFilter = "Resimler|*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.gif";

        void OpenFromPixels(byte[] p, int nw, int nh, string name)
        {
            undo.Clear(); redo.Clear(); haveSrc = false; ClearFloats();
            SetImage(p, nw, nh);
            UpdateHistoryButtons();
            FitZoom(false);
            status.Text = name;
        }

        void OpenFromSource(BitmapSource src, string name)
        {
            var (p, nw, nh) = Read(src);
            OpenFromPixels(p, nw, nh, name);
        }

        bool OpenImageFile(string path)
        {
            try
            {
                OpenFromSource(LoadBmp(path), Path.GetFileName(path));
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Görsel açılamadı: " + ex.Message, "Dosya hatası", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        void Open_Click(object s, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = ImgFilter };
            if (dlg.ShowDialog() != true) return;
            OpenImageFile(dlg.FileName);
        }

        // ---------- Yeni boş görsel ----------
        void New_Click(object s, RoutedEventArgs e)
        {
            var dlg = new NewImageWindow { Owner = this };
            if (dlg.ShowDialog() != true) return;
            int nw = dlg.ImgW, nh = dlg.ImgH;
            var p = new byte[checked(nw * nh * 4)];
            var f = dlg.Fill;
            if (f.A != 0)
            {
                for (int i = 0; i < p.Length; i += 4)
                {
                    p[i] = f.B; p[i + 1] = f.G; p[i + 2] = f.R; p[i + 3] = 255;
                }
            }
            OpenFromPixels(p, nw, nh, $"Yeni görsel oluşturuldu: {nw} × {nh} px");
            rbSelect.IsChecked = true;
        }

        // ---------- Film efekti ----------
        void FilmEffect_Click(object s, RoutedEventArgs e)
        {
            if (!Ready) { status.Text = "Önce bir görsel aç ya da yeni görsel oluştur."; return; }
            // Uygulanmamış yazı / şekil / fotoğraflar da efektten etkilensin.
            if (floatObjects.Count > 0) ApplyFloats_Click(null, null);

            var dlg = new FilmEffectWindow(px, w, h) { Owner = this };
            if (dlg.ShowDialog() != true) return;

            var preset = dlg.SelectedPreset;
            double k = dlg.StrengthValue;
            bool gray = dlg.Gray;

            Push();
            var dst = new byte[px.Length];
            FilmFx.Apply(px, dst, w, h, preset, k, gray);
            Buffer.BlockCopy(dst, 0, px, 0, px.Length);
            Refresh();
            status.Text = "Film efekti uygulandı: " + preset.Name + (gray ? " (griskala)" : "");
        }

        void Save_Click(object s, RoutedEventArgs e)
        {
            if (!Ready) return;
            // Uygulanmamış yazı / fotoğraf / şekiller kaydedilen dosyada eksik kalmasın.
            if (floatObjects.Count > 0) ApplyFloats_Click(null, null);

            var dlg = new SaveFileDialog
            {
                Filter = "PNG Görseli|*.png|JPEG Görseli|*.jpg;*.jpeg|BMP Görseli|*.bmp|TIFF Görseli|*.tif;*.tiff|GIF Görseli|*.gif",
                FilterIndex = 1,
                DefaultExt = ".png",
                AddExtension = true,
                FileName = "sonuc.png"
            };

            if (dlg.ShowDialog() != true) return;

            try
            {
                string selectedExtension;
                switch (dlg.FilterIndex)
                {
                    case 2: selectedExtension = ".jpg"; break;
                    case 3: selectedExtension = ".bmp"; break;
                    case 4: selectedExtension = ".tif"; break;
                    case 5: selectedExtension = ".gif"; break;
                    default: selectedExtension = ".png"; break;
                }
                dlg.FileName = Path.ChangeExtension(dlg.FileName, selectedExtension);
                string ext = selectedExtension;
                BitmapEncoder enc;
                switch (ext)
                {
                    case ".jpg":
                    case ".jpeg":
                        enc = new JpegBitmapEncoder { QualityLevel = 95 };
                        break;
                    case ".bmp":
                        enc = new BmpBitmapEncoder();
                        break;
                    case ".tif":
                    case ".tiff":
                        enc = new TiffBitmapEncoder();
                        break;
                    case ".gif":
                        enc = new GifBitmapEncoder();
                        break;
                    case ".png":
                    default:
                        enc = new PngBitmapEncoder();
                        break;
                }

                enc.Frames.Add(BitmapFrame.Create(ToSource()));
                using (var fs = File.Create(dlg.FileName))
                    enc.Save(fs);

                status.Text = "Kaydedildi: " + dlg.FileName;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Dosya kaydedilemedi: " + ex.Message,
                    "Kayıt hatası", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void SetImage(byte[] p, int nw, int nh)
        {
            if (p == null || nw <= 0 || nh <= 0 || p.Length != checked(nw * nh * 4))
                throw new ArgumentException("Görsel verisi veya boyutları geçersiz.");
            px = p;
            if (wb == null || nw != w || nh != h)
            {
                w = nw; h = nh;
                wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
                img.Source = wb;
            }
            lastStrokeEnd = null;
            Refresh();
            ClearSel();
            info.Text = $"{w} × {h} px";
        }

        void Refresh() => wb.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0);

        // ---------- Sürükle-bırak / pano ----------
        void Window_DragOver(object sender, System.Windows.DragEventArgs e)
        {
            bool ok = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) ||
                      e.Data.GetDataPresent(System.Windows.DataFormats.Bitmap);
            e.Effects = ok ? System.Windows.DragDropEffects.Copy : System.Windows.DragDropEffects.None;
            e.Handled = true;
        }

        Point DropPoint(System.Windows.DragEventArgs e, int offsetIndex)
        {
            if (Ready)
            {
                var p = e.GetPosition(img);
                if (p.X >= 0 && p.Y >= 0 && p.X < w && p.Y < h)
                    return new Point(p.X + offsetIndex * 24, p.Y + offsetIndex * 24);
                return new Point(w / 2.0 + offsetIndex * 24, h / 2.0 + offsetIndex * 24);
            }
            return new Point(0, 0);
        }

        void Window_Drop(object sender, System.Windows.DragEventArgs e)
        {
            try
            {
                if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
                {
                    var all = e.Data.GetData(System.Windows.DataFormats.FileDrop) as string[];
                    var files = (all ?? new string[0])
                        .Where(f => ImgExt.Contains(Path.GetExtension(f).ToLowerInvariant()))
                        .ToArray();
                    if (files.Length == 0)
                    {
                        status.Text = "Bırakılan dosya desteklenen bir resim değil.";
                        e.Handled = true;
                        return;
                    }
                    int n = 0;
                    foreach (var f in files)
                    {
                        if (!Ready) { OpenImageFile(f); continue; }   // ilk resim ana görsel olur
                        var at = DropPoint(e, n);
                        PlaceNewPhoto(LoadBmp(f), at.X, at.Y);
                        n++;
                    }
                }
                else if (e.Data.GetDataPresent(System.Windows.DataFormats.Bitmap))
                {
                    var bs = e.Data.GetData(System.Windows.DataFormats.Bitmap) as BitmapSource;
                    if (bs != null)
                    {
                        bs = Normalize(bs);
                        if (!Ready) OpenFromSource(bs, "Bırakılan görsel");
                        else { var at = DropPoint(e, 0); PlaceNewPhoto(bs, at.X, at.Y); }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Bırakılan görsel eklenemedi: " + ex.Message, "Sürükle-bırak", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            e.Handled = true;
        }

        void PasteFromClipboard()
        {
            try
            {
                if (!System.Windows.Clipboard.ContainsImage()) return;
                var bs = System.Windows.Clipboard.GetImage();
                if (bs == null) return;
                bs = Normalize(bs);
                if (!Ready) OpenFromSource(bs, "Panodan yapıştırıldı");
                else PlaceNewPhoto(bs, w / 2.0, h / 2.0);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Pano yapıştırılamadı: " + ex.Message, "Yapıştır", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        void PlaceNewPhoto(BitmapSource src, double cx, double cy)
        {
            if (!Ready) return;
            stamp = src;
            double scale = Math.Min(1.0, Math.Min((w * 0.65) / src.PixelWidth, (h * 0.65) / src.PixelHeight));
            SelectFloat(null);
            suppressStampChange = true;
            try { slStamp.Value = Math.Max(slStamp.Minimum, Math.Min(slStamp.Maximum, scale * 100)); }
            finally { suppressStampChange = false; }
            AddImageFloat(src, cx, cy);
            rbSelect.IsChecked = true;
            img.Cursor = Cursors.Arrow;
            status.Text = "Fotoğraf eklendi ve seçildi. Sürükle: taşı • köşe: boyutlandır • üstteki simge: döndür • Enter: uygula.";
        }

        // ---------- Geri al / İleri al ----------
        Snap Now()
        {
            var snap = new Snap { P = (byte[])px.Clone(), W = w, H = h };
            foreach (var item in floatObjects)
            {
                snap.Floats.Add(new FloatSnap
                {
                    IsText = item.IsText,
                    IsShape = item.IsShape,
                    X = item.X,
                    Y = item.Y,
                    Width = item.Width,
                    Height = item.Height,
                    Angle = item.Angle,
                    TextValue = item.TextValue,
                    Source = item.Source,
                    FontFamily = item.Text?.FontFamily,
                    FontSize = item.Text?.FontSize ?? 16,
                    Foreground = item.Text?.Foreground,
                    FontWeight = item.Text?.FontWeight ?? FontWeights.Normal,
                    FontStyle = item.Text?.FontStyle ?? FontStyles.Normal,
                    TextAlignment = item.Text?.TextAlignment ?? TextAlignment.Left,
                    Kind = item.Kind,
                    HasFill = item.HasFill,
                    HasStroke = item.HasStroke,
                    FillColor = item.FillColor,
                    StrokeColor = item.StrokeColor,
                    StrokeWidth = item.StrokeWidth,
                    ShapeOpacity = item.ShapeOpacity
                });
            }
            return snap;
        }

        void Push()
        {
            undo.Add(Now());
            redo.Clear();
            if (undo.Count > 100) undo.RemoveAt(0);
            UpdateHistoryButtons();
        }

        void RestoreSnap(Snap snap)
        {
            if (snap == null) return;
            SetImage((byte[])snap.P.Clone(), snap.W, snap.H);
            ClearFloats();
            foreach (var saved in snap.Floats)
            {
                var item = new FloatObject
                {
                    IsText = saved.IsText,
                    IsShape = saved.IsShape,
                    X = saved.X,
                    Y = saved.Y,
                    Width = saved.Width,
                    Height = saved.Height,
                    Angle = saved.Angle,
                    TextValue = saved.TextValue,
                    Source = saved.Source,
                    Kind = saved.Kind ?? "rect",
                    HasFill = saved.HasFill,
                    HasStroke = saved.HasStroke,
                    FillColor = saved.FillColor,
                    StrokeColor = saved.StrokeColor,
                    StrokeWidth = saved.StrokeWidth,
                    ShapeOpacity = saved.ShapeOpacity
                };
                if (saved.IsText)
                {
                    item.Text = new TextBlock
                    {
                        Text = saved.TextValue ?? string.Empty,
                        FontFamily = saved.FontFamily ?? new FontFamily("Segoe UI"),
                        FontSize = saved.FontSize,
                        Foreground = saved.Foreground ?? Brushes.Black,
                        FontWeight = saved.FontWeight,
                        FontStyle = saved.FontStyle,
                        TextAlignment = saved.TextAlignment,
                        TextWrapping = TextWrapping.Wrap
                    };
                    item.Root = CreateFloatRoot(item, item.Text);
                }
                else if (saved.IsShape)
                {
                    item.Shape = new ShapePath();
                    item.Root = CreateFloatRoot(item, item.Shape);
                }
                else
                {
                    item.Image = new Image { Source = saved.Source, Stretch = Stretch.Fill, SnapsToDevicePixels = true };
                    item.Root = CreateFloatRoot(item, item.Image);
                }
                floatObjects.Add(item);
                floatLayer.Children.Add(item.Root);
                LayoutFloat(item);
            }
            SelectFloat(floatObjects.LastOrDefault());
        }

        void Undo_Click(object s, RoutedEventArgs e)
        {
            if (!Ready || undo.Count == 0) return;
            redo.Add(Now());
            var sn = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1);
            RestoreSnap(sn);
            haveSrc = false;
            UpdateHistoryButtons();
        }

        void Redo_Click(object s, RoutedEventArgs e)
        {
            if (!Ready || redo.Count == 0) return;
            undo.Add(Now());
            var sn = redo[redo.Count - 1]; redo.RemoveAt(redo.Count - 1);
            RestoreSnap(sn);
            haveSrc = false;
            UpdateHistoryButtons();
        }

        // Tümünü Geri Al: normal Undo zinciriyle geri sar; Ctrl+Y adım adım ilerletir.
        void ResetAll_Click(object s, RoutedEventArgs e)
        {
            if (!Ready || undo.Count == 0) return;
            while (undo.Count > 0)
                Undo_Click(null, null);

            haveSrc = false; needOffset = false; cloneBuf = null;
            ClearSel();
            rbSelect.IsChecked = true;
            status.Text = "Tüm işlemler geri alındı. Ctrl+Y ile adım adım yeniden ilerleyebilirsin.";
            UpdateHistoryButtons();
        }

        void Window_KeyDown(object s, KeyEventArgs e)
        {
            if (Keyboard.FocusedElement is TextBox) return;
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

            // Katman sırası: PageUp / PageDown (Ctrl = en öne / en arkaya)
            if (selectedFloat != null && (e.Key == Key.PageUp || e.Key == Key.PageDown))
            {
                bool up = e.Key == Key.PageUp;
                MoveZ(ctrl ? (up ? 0 : 3) : (up ? 1 : 2));
                e.Handled = true;
                return;
            }

            if (!ctrl)
            {
                if (e.Key == Key.OemPlus || e.Key == Key.Add) { BrushSize(4); e.Handled = true; }
                else if (e.Key == Key.OemMinus || e.Key == Key.Subtract) { BrushSize(-4); e.Handled = true; }
                else if (e.Key == Key.Enter && floatObjects.Count > 0) { ApplyFloats_Click(null, null); e.Handled = true; }
                else if (e.Key == Key.Enter && Cur() == Tool.Crop) { Crop_Click(null, null); e.Handled = true; }
                else if (e.Key == Key.Delete && selectedFloat != null) { DeleteSel_Click(null, null); e.Handled = true; }
                else if (selectedFloat != null && (e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Up || e.Key == Key.Down))
                {
                    Push();
                    double step = shift ? 10 : 1;
                    selectedFloat.X += e.Key == Key.Left ? -step : e.Key == Key.Right ? step : 0;
                    selectedFloat.Y += e.Key == Key.Up ? -step : e.Key == Key.Down ? step : 0;
                    LayoutFloat(selectedFloat); e.Handled = true;
                }
                return;
            }
            switch (e.Key)
            {
                case Key.Z: if (shift) Redo_Click(null, null); else Undo_Click(null, null); e.Handled = true; break;
                case Key.Y: Redo_Click(null, null); e.Handled = true; break;
                case Key.S: Save_Click(null, null); e.Handled = true; break;
                case Key.O: Open_Click(null, null); e.Handled = true; break;
                case Key.N: New_Click(null, null); e.Handled = true; break;
                case Key.D: Duplicate_Click(null, null); e.Handled = true; break;
                case Key.V: PasteFromClipboard(); e.Handled = true; break;
            }
        }

        void BrushSize(double d)
        {
            slBrush.Value = Math.Max(slBrush.Minimum, Math.Min(slBrush.Maximum, slBrush.Value + d));
            UpdateRings(curX, curY);
        }

        // ---------- Fare ----------
        static Point SnapAngle(Point a, Point b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.5) return b;
            double ang = Math.Atan2(dy, dx) * 180 / Math.PI;
            ang = Math.Round(ang / 45.0) * 45.0;
            double rad = ang * Math.PI / 180;
            return new Point(Math.Round(a.X + len * Math.Cos(rad)), Math.Round(a.Y + len * Math.Sin(rad)));
        }

        void Img_Down(object s, MouseButtonEventArgs e)
        {
            if (!Ready) return;
            Keyboard.ClearFocus(); Focus();
            var p = e.GetPosition(img);
            int x = (int)Math.Floor(p.X), y = (int)Math.Floor(p.Y);
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            var t = Cur();
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

            if (t == Tool.Select)
            {
                // Seçim aracında boş alana tıklamak yalnızca seçimi bırakır.
                SelectFloat(null);
                return;
            }
            if (t == Tool.Crop)
            {
                selecting = true; selStart = new Point(x, y); img.CaptureMouse(); UpdateSel(x, y);
            }
            else if (t == Tool.Shape)
            {
                BeginShape(p);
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
            else if (IsBrushTool(t))
            {
                if (t == Tool.Clone)
                {
                    // İlk sol tık kaynak; Ctrl+tık ile istediğin an yeni kaynak seçilir.
                    if (!haveSrc || (Keyboard.Modifiers & ModifierKeys.Control) != 0)
                    {
                        SetCloneSource(x, y);
                        e.Handled = true;
                        return;
                    }
                    if (needOffset || cbAligned.IsChecked != true)
                    {
                        cloneDx = (int)cloneSrc.X - x;
                        cloneDy = (int)cloneSrc.Y - y;
                        needOffset = false;
                    }
                }

                bool lineCapable = t != Tool.Clone;

                // Shift + tık: son noktadan buraya düz çizgi
                if (lineCapable && shift && lastStrokeEnd.HasValue)
                {
                    Push();
                    if (t == Tool.Effect) BeginEffect(undo[undo.Count - 1].P);
                    var end = new Point(x, y);
                    Paint(lastStrokeEnd.Value, end); Refresh();
                    lastStrokeEnd = end; lastPt = end;
                    UpdateRings(x, y);
                    return;
                }

                Push();
                if (t == Tool.Clone) cloneBuf = undo[undo.Count - 1].P;   // kaynak: vuruş başındaki hali
                straightActive = lineCapable && cbStraight.IsChecked == true;
                if (straightActive) { strokeBase = undo[undo.Count - 1].P; lineStart = new Point(x, y); }
                if (t == Tool.Effect) BeginEffect(undo[undo.Count - 1].P);
                painting = true; lastPt = new Point(x, y); img.CaptureMouse();
                Paint(lastPt, lastPt); Refresh(); UpdateRings(x, y);
            }
            else if (t == Tool.Text)
            {
                var created = AddTextFloat("Yeni yazı", x, y);
                var dialog = new TextEditWindow(created) { Owner = this };
                dialog.PreviewChanged += (sender, args) =>
                {
                    try { ApplyTextDialog(created, dialog); }
                    catch { /* Kullanıcı geçersiz/eksik değer yazarken son geçerli önizlemeyi koru. */ }
                };
                if (dialog.ShowDialog() != true)
                {
                    floatLayer.Children.Remove(created.Root);
                    floatObjects.Remove(created);
                    SelectFloat(null);
                    status.Text = "Yazı ekleme iptal edildi.";
                    return;
                }
                floatLayer.Children.Remove(created.Root);
                floatObjects.Remove(created);
                SelectFloat(null);
                Push();
                floatObjects.Add(created);
                floatLayer.Children.Add(created.Root);
                ApplyTextDialog(created, dialog);
                SelectFloat(created);
                rbSelect.IsChecked = true;
                status.Text = "Yazı eklendi ve seçim aracına geçildi. Sürükleyerek taşıyabilir, tutamaçlarla boyutlandırabilirsin.";
            }
            else if (t == Tool.Stamp)
            {
                if (stamp == null) { status.Text = "Önce üstteki 'Fotoğraf Ekle' ile bir fotoğraf seç ya da dosyayı pencereye sürükle."; return; }
                AddImageFloat(stamp, x, y);
                rbSelect.IsChecked = true;
            }
        }

        void Img_RDown(object s, MouseButtonEventArgs e)
        {
            if (Cur() != Tool.Clone) return;
            haveSrc = false;
            needOffset = true;
            cloneBuf = null;
            srcRing.Visibility = Visibility.Collapsed;
            status.Text = "Klon kaynağı temizlendi. Yeni kaynak için görsele sol tıkla.";
            e.Handled = true;
        }

        void SetCloneSource(int x, int y)
        {
            cloneSrc = new Point(x, y); haveSrc = true; needOffset = true;
            status.Text = "Kaynak seçildi. Şimdi kopyalamak istediğin yerde sürükle. (Ctrl+tık = yeni kaynak)";
            UpdateRings(x, y);
        }

        void Img_Move(object s, MouseEventArgs e)
        {
            var p = e.GetPosition(img);
            curX = (int)Math.Floor(p.X); curY = (int)Math.Floor(p.Y);
            if (drawingShape) { UpdateShapeDraft(p); return; }
            if (painting)
            {
                var cur = new Point(curX, curY);
                if (straightActive)
                {
                    if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) cur = SnapAngle(lineStart, cur);
                    Buffer.BlockCopy(strokeBase, 0, px, 0, px.Length);
                    if (Cur() == Tool.Effect && effMask != null) Array.Clear(effMask, 0, effMask.Length);
                    Paint(lineStart, cur); lastPt = cur;
                }
                else
                {
                    Paint(lastPt, cur); lastPt = cur;
                }
                Refresh();
            }
            else if (selecting) UpdateSel(curX, curY);
            UpdateRings(curX, curY);
        }

        void Img_Up(object s, MouseButtonEventArgs e)
        {
            bool wasPainting = painting;
            painting = false; selecting = false; straightActive = false;
            img.ReleaseMouseCapture();
            if (wasPainting) lastStrokeEnd = Cur() == Tool.Clone ? (Point?)null : lastPt;
            if (drawingShape) FinishShape();
            if (Cur() == Tool.Crop)
            {
                if (sel.Width < 2 || sel.Height < 2) ClearSel();
                else status.Text = $"Seçim: {sel.Width}x{sel.Height}  →  sağ panelden Kırp (veya Enter)";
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
            // Ctrl + tekerlek her zaman yalnızca yakınlaştırır; fırça boyutuna asla dokunmaz.
            if ((m & ModifierKeys.Control) != 0)
            {
                ZoomAtMouse(e);
                e.Handled = true;
                return;
            }
            // Alt + tekerlek: normal kaydırma
            if ((m & ModifierKeys.Alt) != 0) return;

            if ((m & ModifierKeys.Shift) != 0 || (Ready && IsBrushTool(Cur())))
            {
                double step = Math.Max(2, slBrush.Value * 0.08);
                BrushSize(e.Delta / 120.0 * step);
                e.Handled = true;
            }
        }

        void ZoomAtMouse(MouseWheelEventArgs e)
        {
            double factor = Math.Pow(1.1, e.Delta / 120.0);
            if (!Ready) { SetZoom(zoom.ScaleX * factor); return; }
            Point imgPt = e.GetPosition(img);
            Point scPt = e.GetPosition(scroller);
            SetZoom(zoom.ScaleX * factor);
            scroller.UpdateLayout();
            try
            {
                Point now = img.TranslatePoint(imgPt, scroller);
                scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset + now.X - scPt.X);
                scroller.ScrollToVerticalOffset(scroller.VerticalOffset + now.Y - scPt.Y);
            }
            catch { }
        }

        // ---------- Yakınlaştırma ----------
        void SetZoom(double z)
        {
            z = Math.Max(0.02, Math.Min(16, z));
            zoom.ScaleX = zoom.ScaleY = z;
            zoomText.Text = $"{z * 100:0}%";
            UpdateRings(curX, curY);
            if (selectedFloat != null) PositionGizmos();
        }

        void FitZoom(bool allowUp)
        {
            if (!Ready) return;
            scroller.UpdateLayout();
            double availableW = Math.Max(1, scroller.ViewportWidth - 80);
            double availableH = Math.Max(1, scroller.ViewportHeight - 80);
            double z = Math.Min(availableW / w, availableH / h);
            if (double.IsNaN(z) || double.IsInfinity(z) || z <= 0) z = 1;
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
            if (!IsBrushTool(t))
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

        // ---------- Boyama / silgi / klon / efekt ----------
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
                        if (oa <= 0) continue;
                        px[i] = (byte)Math.Clamp((c.B * a + px[i] * da * (1 - a)) / oa, 0, 255);
                        px[i + 1] = (byte)Math.Clamp((c.G * a + px[i + 1] * da * (1 - a)) / oa, 0, 255);
                        px[i + 2] = (byte)Math.Clamp((c.R * a + px[i + 2] * da * (1 - a)) / oa, 0, 255);
                        px[i + 3] = (byte)Math.Clamp(oa * 255, 0, 255);
                    }
                    else if (t == Tool.Effect)
                    {
                        if (effBase == null || effMask == null) continue;
                        int pos = y * w + x;
                        int nm = (int)(a * 255);
                        if (nm <= effMask[pos]) continue;
                        if (effMask[pos] != 0 && nm < 255 && nm - effMask[pos] < 6) continue;
                        effMask[pos] = (byte)nm;
                        if (effBase[i + 3] == 0) continue;
                        int er, eg, eb;
                        EffectPixel(x, y, out er, out eg, out eb);
                        double mm = nm / 255.0;
                        px[i] = (byte)Math.Clamp(effBase[i] * (1 - mm) + eb * mm, 0, 255);
                        px[i + 1] = (byte)Math.Clamp(effBase[i + 1] * (1 - mm) + eg * mm, 0, 255);
                        px[i + 2] = (byte)Math.Clamp(effBase[i + 2] * (1 - mm) + er * mm, 0, 255);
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

        // ---------- Efekt fırçası ----------
        static int ClampI(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        static uint Hash(int x, int y, int salt)
        {
            unchecked
            {
                uint hh = (uint)(x * 374761393) + (uint)(y * 668265263) + (uint)(salt * 2147483647);
                hh = (hh ^ (hh >> 13)) * 1274126177u;
                return hh ^ (hh >> 16);
            }
        }

        void BeginEffect(byte[] baseArr)
        {
            effBase = baseArr;
            if (effMask == null || effMask.Length != w * h) effMask = new byte[w * h];
            else Array.Clear(effMask, 0, effMask.Length);
            effKind = (Fx)Math.Max(0, cbEffect.SelectedIndex);
            effT = slEffect.Value / 100.0;
            mosaicCache.Clear();
            if (effKind == Fx.SmartBlur)
            {
                double sigma = 25 + 75 * effT;
                bilTable = new float[766];
                for (int d = 0; d < 766; d++) bilTable[d] = (float)Math.Exp(-(d * (double)d) / (2.0 * sigma * sigma));
            }
        }

        void EffectPixel(int x, int y, out int er, out int eg, out int eb)
        {
            int i = (y * w + x) * 4;
            int b0 = effBase[i], g0 = effBase[i + 1], r0 = effBase[i + 2];
            er = r0; eg = g0; eb = b0;
            switch (effKind)
            {
                case Fx.Gray:
                    {
                        int l = (int)(0.299 * r0 + 0.587 * g0 + 0.114 * b0);
                        er = eg = eb = l;
                        break;
                    }
                case Fx.Sepia:
                    {
                        er = ClampI((int)(0.393 * r0 + 0.769 * g0 + 0.189 * b0), 0, 255);
                        eg = ClampI((int)(0.349 * r0 + 0.686 * g0 + 0.168 * b0), 0, 255);
                        eb = ClampI((int)(0.272 * r0 + 0.534 * g0 + 0.131 * b0), 0, 255);
                        break;
                    }
                case Fx.Invert:
                    {
                        er = 255 - r0; eg = 255 - g0; eb = 255 - b0;
                        break;
                    }
                case Fx.Mosaic:
                    {
                        int n = 3 + (int)(effT * 37);
                        int cx0 = x / n, cy0 = y / n;
                        int key = (cy0 << 16) ^ cx0;
                        int packed;
                        if (!mosaicCache.TryGetValue(key, out packed))
                        {
                            int x0 = cx0 * n, y0 = cy0 * n;
                            int x1 = Math.Min(w, x0 + n), y1 = Math.Min(h, y0 + n);
                            long sr = 0, sg = 0, sb = 0; int cnt = 0;
                            for (int yy = y0; yy < y1; yy++)
                                for (int xx = x0; xx < x1; xx++)
                                {
                                    int j = (yy * w + xx) * 4;
                                    if (effBase[j + 3] == 0) continue;
                                    sb += effBase[j]; sg += effBase[j + 1]; sr += effBase[j + 2]; cnt++;
                                }
                            if (cnt == 0) packed = (r0 << 16) | (g0 << 8) | b0;
                            else packed = ((int)(sr / cnt) << 16) | ((int)(sg / cnt) << 8) | (int)(sb / cnt);
                            mosaicCache[key] = packed;
                        }
                        er = (packed >> 16) & 255; eg = (packed >> 8) & 255; eb = packed & 255;
                        break;
                    }
                case Fx.Jitter:
                    {
                        int d = 1 + (int)(effT * 14);
                        uint hsh = Hash(x, y, 7);
                        int ox = (int)(hsh % (uint)(2 * d + 1)) - d;
                        int oy = (int)((hsh >> 11) % (uint)(2 * d + 1)) - d;
                        int jj = (ClampI(y + oy, 0, h - 1) * w + ClampI(x + ox, 0, w - 1)) * 4;
                        eb = effBase[jj]; eg = effBase[jj + 1]; er = effBase[jj + 2];
                        break;
                    }
                case Fx.Crystal:
                    {
                        int n = 6 + (int)(effT * 40);
                        int gx0 = x / n, gy0 = y / n;
                        double best = double.MaxValue; int bx = x, by = y;
                        for (int gy = gy0 - 1; gy <= gy0 + 1; gy++)
                            for (int gx = gx0 - 1; gx <= gx0 + 1; gx++)
                            {
                                double sx = gx * n + (Hash(gx, gy, 1) % 1000) / 1000.0 * n;
                                double sy = gy * n + (Hash(gx, gy, 2) % 1000) / 1000.0 * n;
                                double dd = (sx - x) * (sx - x) + (sy - y) * (sy - y);
                                if (dd < best) { best = dd; bx = (int)sx; by = (int)sy; }
                            }
                        int cj = (ClampI(by, 0, h - 1) * w + ClampI(bx, 0, w - 1)) * 4;
                        eb = effBase[cj]; eg = effBase[cj + 1]; er = effBase[cj + 2];
                        break;
                    }
                case Fx.Blur:
                    {
                        int R = 1 + (int)(effT * 11);
                        long sb = 0, sg = 0, sr = 0, sa = 0;
                        int y0 = Math.Max(0, y - R), y1 = Math.Min(h - 1, y + R);
                        int x0 = Math.Max(0, x - R), x1 = Math.Min(w - 1, x + R);
                        for (int yy = y0; yy <= y1; yy++)
                            for (int xx = x0; xx <= x1; xx++)
                            {
                                int j = (yy * w + xx) * 4;
                                int al = effBase[j + 3];
                                if (al == 0) continue;
                                sb += effBase[j] * al; sg += effBase[j + 1] * al; sr += effBase[j + 2] * al; sa += al;
                            }
                        if (sa > 0) { eb = (int)(sb / sa); eg = (int)(sg / sa); er = (int)(sr / sa); }
                        break;
                    }
                case Fx.Brighten:
                    {
                        double k = 0.08 + effT * 0.5;
                        er = (int)(r0 + (255 - r0) * k);
                        eg = (int)(g0 + (255 - g0) * k);
                        eb = (int)(b0 + (255 - b0) * k);
                        break;
                    }
                case Fx.Deepen:
                    {
                        double l = 0.299 * r0 + 0.587 * g0 + 0.114 * b0;
                        double sat = 1 + effT * 1.6;
                        er = ClampI((int)(l + (r0 - l) * sat), 0, 255);
                        eg = ClampI((int)(l + (g0 - l) * sat), 0, 255);
                        eb = ClampI((int)(l + (b0 - l) * sat), 0, 255);
                        break;
                    }
                case Fx.Darken:
                    {
                        double k = 1 - (0.08 + effT * 0.6);
                        er = (int)(r0 * k); eg = (int)(g0 * k); eb = (int)(b0 * k);
                        break;
                    }
                case Fx.SmartBlur:
                    {
                        int R = 2 + (int)(effT * 4);
                        double sb = 0, sg = 0, sr = 0, sw = 0;
                        int y0 = Math.Max(0, y - R), y1 = Math.Min(h - 1, y + R);
                        int x0 = Math.Max(0, x - R), x1 = Math.Min(w - 1, x + R);
                        for (int yy = y0; yy <= y1; yy++)
                            for (int xx = x0; xx <= x1; xx++)
                            {
                                int j = (yy * w + xx) * 4;
                                int al = effBase[j + 3];
                                if (al == 0) continue;
                                int diff = Math.Abs(effBase[j] - b0) + Math.Abs(effBase[j + 1] - g0) + Math.Abs(effBase[j + 2] - r0);
                                double wt = bilTable[diff] * al;
                                sb += effBase[j] * wt; sg += effBase[j + 1] * wt; sr += effBase[j + 2] * wt; sw += wt;
                            }
                        if (sw > 0) { eb = (int)(sb / sw); eg = (int)(sg / sw); er = (int)(sr / sw); }
                        break;
                    }
                case Fx.Sharpen:
                    {
                        double amt = 0.6 + effT * 2.4;
                        long sb = 0, sg = 0, sr = 0; int cnt = 0;
                        for (int yy = y - 1; yy <= y + 1; yy++)
                            for (int xx = x - 1; xx <= x + 1; xx++)
                            {
                                int j = (ClampI(yy, 0, h - 1) * w + ClampI(xx, 0, w - 1)) * 4;
                                sb += effBase[j]; sg += effBase[j + 1]; sr += effBase[j + 2]; cnt++;
                            }
                        double bb = sb / (double)cnt, bg = sg / (double)cnt, br = sr / (double)cnt;
                        eb = ClampI((int)(b0 + (b0 - bb) * amt), 0, 255);
                        eg = ClampI((int)(g0 + (g0 - bg) * amt), 0, 255);
                        er = ClampI((int)(r0 + (r0 - br) * amt), 0, 255);
                        break;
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
            int first = sy * w + sx;
            stack.Push(first); visited[first] = true;
            while (stack.Count > 0)
            {
                int pos = stack.Pop();
                int i = pos * 4;
                if (!Similar(i, b, g, r, tol)) continue;
                px[i + 3] = 0;
                int x = pos % w, y = pos / w;
                void Add(int next)
                {
                    if (!visited[next]) { visited[next] = true; stack.Push(next); }
                }
                if (x > 0) Add(pos - 1);
                if (x < w - 1) Add(pos + 1);
                if (y > 0) Add(pos - w);
                if (y < h - 1) Add(pos + w);
            }
        }

        void Auto_Click(object s, RoutedEventArgs e)
        {
            if (!Ready) return;
            Push(); FloodRemove(0, 0, (int)slTol.Value, cbContig.IsChecked == true); Refresh();
        }

        // ---------- Yazı / fotoğraf / şekil bindirme ----------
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

            try
            {
                var src = LoadBmp(dlg.FileName);
                if (!Ready)
                {
                    stamp = src;
                    MessageBox.Show("Önce üzerinde çalışacağın ana görseli aç ya da yeni görsel oluştur. Ardından fotoğrafı ekleyebilirsin.",
                        "Ana görsel gerekli", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                PlaceNewPhoto(src, w / 2.0, h / 2.0);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Fotoğraf eklenemedi: " + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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
            UpdateCropInfo();
        }

        void ClearSel()
        {
            sel = new Int32Rect();
            if (selRect != null) selRect.Visibility = Visibility.Collapsed;
            UpdateCropInfo();
        }

        void ClearCrop_Click(object s, RoutedEventArgs e)
        {
            ClearSel();
            status.Text = "Kırpma seçimi temizlendi.";
        }

        void Crop_Click(object s, RoutedEventArgs e)
        {
            if (!Ready) return;
            if (sel.Width < 2 || sel.Height < 2) { status.Text = "Önce 'Kırpma Seçimi' aracıyla resim üzerinde bir alan çiz."; return; }
            Push();
            var r = sel; var n = new byte[r.Width * r.Height * 4];
            for (int y = 0; y < r.Height; y++)
                Buffer.BlockCopy(px, ((r.Y + y) * w + r.X) * 4, n, y * r.Width * 4, r.Width * 4);
            haveSrc = false; ClearFloats();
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
            haveSrc = false; ClearFloats(); SetImage(n, w, h);
        }

        void FlipV_Click(object s, RoutedEventArgs e)
        {
            if (!Ready) return; Push();
            var n = new byte[px.Length];
            for (int y = 0; y < h; y++) Buffer.BlockCopy(px, y * w * 4, n, (h - 1 - y) * w * 4, w * 4);
            haveSrc = false; ClearFloats(); SetImage(n, w, h);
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
            haveSrc = false; ClearFloats(); SetImage(n, nw, nh);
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
                if (nw <= 0 || nh <= 0 || nw > 16000 || nh > 16000)
                    throw new ArgumentOutOfRangeException("Boyut", "Boyutlar 1 ile 16000 piksel arasında olmalı.");
                Push();
                var dv = new DrawingVisual();
                RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
                using (var dc = dv.RenderOpen()) dc.DrawImage(ToSource(), new Rect(0, 0, nw, nh));
                var rtb = new RenderTargetBitmap(nw, nh, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                var (p, rw, rh) = Read(rtb);
                haveSrc = false; ClearFloats(); SetImage(p, rw, rh);
                status.Text = $"Yeni boyut: {w}x{h}";
            }
            catch (Exception ex) { MessageBox.Show("Geçersiz boyut: " + ex.Message, "Boyutlandırma", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        // ---------- Şekil geometrisi ----------
        static Geometry Poly(params Point[] pts)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(pts[0], true, true);
                c.PolyLineTo(new List<Point>(pts.Skip(1)), true, false);
            }
            g.Freeze();
            return g;
        }

        static Geometry RegPoly(int n, double cx, double cy, double rx, double ry)
        {
            var pts = new Point[n];
            for (int i = 0; i < n; i++)
            {
                double ang = (-90 + i * 360.0 / n) * Math.PI / 180;
                pts[i] = new Point(cx + rx * Math.Cos(ang), cy + ry * Math.Sin(ang));
            }
            return Poly(pts);
        }

        static Geometry Star(double cx, double cy, double rx, double ry)
        {
            var pts = new Point[10];
            for (int i = 0; i < 10; i++)
            {
                double ang = (-90 + i * 36.0) * Math.PI / 180;
                double k = i % 2 == 0 ? 1.0 : 0.42;
                pts[i] = new Point(cx + rx * k * Math.Cos(ang), cy + ry * k * Math.Sin(ang));
            }
            return Poly(pts);
        }

        static Geometry Heart(double x, double y, double wd, double ht)
        {
            Func<double, double, Point> P = (u, v) => new Point(x + u * wd, y + v * ht);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(P(.5, .95), true, true);
                c.BezierTo(P(.1, .65), P(0, .4), P(0, .25), true, false);
                c.BezierTo(P(0, .1), P(.12, 0), P(.27, 0), true, false);
                c.BezierTo(P(.38, 0), P(.46, .06), P(.5, .14), true, false);
                c.BezierTo(P(.54, .06), P(.62, 0), P(.73, 0), true, false);
                c.BezierTo(P(.88, 0), P(1, .1), P(1, .25), true, false);
                c.BezierTo(P(1, .4), P(.9, .65), P(.5, .95), true, false);
            }
            g.Freeze();
            return g;
        }

        // Şekil, (0,0)-(w,h) kutusuna sığacak biçimde üretilir; sw çerçeve kalınlığı kadar içeri çekilir.
        static Geometry BuildShapeGeometry(string kind, double w, double h, double sw)
        {
            double m = sw / 2.0;
            double x = m, y = m, rw = Math.Max(1, w - sw), rh = Math.Max(1, h - sw);
            double cx = x + rw / 2, cy = y + rh / 2;
            switch (kind)
            {
                case "round":
                    {
                        double rad = Math.Min(rw, rh) * 0.2;
                        return new RectangleGeometry(new Rect(x, y, rw, rh), rad, rad);
                    }
                case "ellipse":
                    return new EllipseGeometry(new Point(cx, cy), rw / 2, rh / 2);
                case "triangle":
                    return Poly(new Point(cx, y), new Point(x + rw, y + rh), new Point(x, y + rh));
                case "diamond":
                    return Poly(new Point(cx, y), new Point(x + rw, cy), new Point(cx, y + rh), new Point(x, cy));
                case "pentagon":
                    return RegPoly(5, cx, cy, rw / 2, rh / 2);
                case "hexagon":
                    return RegPoly(6, cx, cy, rw / 2, rh / 2);
                case "star":
                    return Star(cx, cy, rw / 2, rh / 2);
                case "heart":
                    return Heart(x, y, rw, rh);
                case "cross":
                    {
                        double a = rw / 3, b = rh / 3;
                        return Poly(
                            new Point(x + a, y), new Point(x + 2 * a, y), new Point(x + 2 * a, y + b),
                            new Point(x + rw, y + b), new Point(x + rw, y + 2 * b), new Point(x + 2 * a, y + 2 * b),
                            new Point(x + 2 * a, y + rh), new Point(x + a, y + rh), new Point(x + a, y + 2 * b),
                            new Point(x, y + 2 * b), new Point(x, y + b), new Point(x + a, y + b));
                    }
                case "line":
                    {
                        var g = new StreamGeometry();
                        using (var c = g.Open())
                        {
                            c.BeginFigure(new Point(x, h / 2), false, false);
                            c.LineTo(new Point(x + rw, h / 2), true, false);
                        }
                        g.Freeze();
                        return g;
                    }
                case "arrow":
                    {
                        double hs = Math.Min(Math.Max(sw * 3.5, 14), rw * 0.6);
                        double ty = h / 2;
                        var g = new StreamGeometry();
                        using (var c = g.Open())
                        {
                            c.BeginFigure(new Point(x, ty), false, false);
                            c.LineTo(new Point(x + rw, ty), true, false);
                            c.BeginFigure(new Point(x + rw - hs, ty - hs * 0.55), false, false);
                            c.LineTo(new Point(x + rw, ty), true, false);
                            c.LineTo(new Point(x + rw - hs, ty + hs * 0.55), true, false);
                        }
                        g.Freeze();
                        return g;
                    }
                default:
                    return new RectangleGeometry(new Rect(x, y, rw, rh));
            }
        }

        static double EffStroke(FloatObject it)
        {
            bool stroke = IsLine(it.Kind) || it.HasStroke || !it.HasFill;
            return stroke ? it.StrokeWidth : 0;
        }

        void ApplyShapeStyle(FloatObject it)
        {
            var sp = it.Shape;
            if (sp == null) return;
            bool line = IsLine(it.Kind);
            bool stroke = line || it.HasStroke || !it.HasFill;
            sp.Fill = (!line && it.HasFill) ? new SolidColorBrush(it.FillColor) : null;
            sp.Stroke = stroke ? new SolidColorBrush(it.StrokeColor) : null;
            sp.StrokeThickness = stroke ? it.StrokeWidth : 0;
            sp.StrokeLineJoin = PenLineJoin.Round;
            sp.StrokeStartLineCap = PenLineCap.Round;
            sp.StrokeEndLineCap = PenLineCap.Round;
            sp.Opacity = it.ShapeOpacity;
        }

        void DrawShapeTo(DrawingContext dc, FloatObject it)
        {
            bool line = IsLine(it.Kind);
            bool stroke = line || it.HasStroke || !it.HasFill;
            double sw = stroke ? it.StrokeWidth : 0;
            Brush fill = (!line && it.HasFill) ? new SolidColorBrush(it.FillColor) : null;
            Pen pen = null;
            if (stroke)
            {
                pen = new Pen(new SolidColorBrush(it.StrokeColor), it.StrokeWidth)
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round
                };
            }
            var geo = BuildShapeGeometry(it.Kind, it.Width, it.Height, sw);
            dc.PushOpacity(it.ShapeOpacity);
            dc.PushTransform(new TranslateTransform(it.X, it.Y));
            dc.DrawGeometry(fill, pen, geo);
            dc.Pop();
            dc.Pop();
        }

        // ---------- Şekil oluşturma / çizme ----------
        FloatObject CreateShapeFloat(string kind, double x, double y, double wd, double ht)
        {
            bool line = IsLine(kind);
            var it = new FloatObject
            {
                IsShape = true,
                Kind = kind,
                X = x,
                Y = y,
                Width = wd,
                Height = ht,
                Angle = 0,
                StrokeWidth = slStrokeW.Value,
                ShapeOpacity = slShapeOpacity.Value / 100.0
            };
            if (line)
            {
                it.HasFill = false; it.HasStroke = true;
                it.StrokeColor = GetColor(); it.FillColor = GetColor();
            }
            else
            {
                it.FillColor = GetColor(); it.HasFill = cbShapeFill.IsChecked == true;
                it.StrokeColor = GetStrokeColor(); it.HasStroke = cbShapeStroke.IsChecked == true;
            }
            it.Shape = new ShapePath();
            it.Root = CreateFloatRoot(it, it.Shape);
            floatObjects.Add(it);
            floatLayer.Children.Add(it.Root);
            SelectFloat(it);
            LayoutFloat(it);
            return it;
        }

        void BeginShape(Point p)
        {
            Push();
            shapeStart = p;
            shapeDraft = CreateShapeFloat(curShape, p.X, p.Y, 2, IsLine(curShape) ? LineBoxHeight(slStrokeW.Value) : 2);
            drawingShape = true;
            img.CaptureMouse();
            UpdateShapeDraft(p);
        }

        void UpdateShapeDraft(Point p)
        {
            var it = shapeDraft;
            if (it == null) return;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            double dx = p.X - shapeStart.X, dy = p.Y - shapeStart.Y;
            if (IsLine(it.Kind))
            {
                double ang = Math.Atan2(dy, dx) * 180 / Math.PI;
                if (shift) ang = Math.Round(ang / 15.0) * 15.0;
                double len = Math.Max(4, Math.Sqrt(dx * dx + dy * dy));
                double rad = ang * Math.PI / 180;
                double ex = shapeStart.X + len * Math.Cos(rad), ey = shapeStart.Y + len * Math.Sin(rad);
                double bh = LineBoxHeight(it.StrokeWidth);
                double mx = (shapeStart.X + ex) / 2, my = (shapeStart.Y + ey) / 2;
                it.Width = len; it.Height = bh;
                it.X = mx - len / 2; it.Y = my - bh / 2;
                it.Angle = ang;
            }
            else
            {
                if (shift)
                {
                    double sz = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    dx = (dx < 0 ? -1 : 1) * sz;
                    dy = (dy < 0 ? -1 : 1) * sz;
                }
                it.X = Math.Min(shapeStart.X, shapeStart.X + dx);
                it.Y = Math.Min(shapeStart.Y, shapeStart.Y + dy);
                it.Width = Math.Max(2, Math.Abs(dx));
                it.Height = Math.Max(2, Math.Abs(dy));
            }
            LayoutFloat(it);
        }

        void FinishShape()
        {
            drawingShape = false;
            var it = shapeDraft;
            shapeDraft = null;
            if (it == null) return;
            if (IsLine(it.Kind))
            {
                if (it.Width <= 5)
                {
                    it.Angle = 0; it.Width = 180; it.Height = LineBoxHeight(it.StrokeWidth);
                    it.X = shapeStart.X; it.Y = shapeStart.Y - it.Height / 2;
                }
            }
            else if (it.Width <= 3 && it.Height <= 3)
            {
                it.Width = 140; it.Height = 140;
                it.X = shapeStart.X - 70; it.Y = shapeStart.Y - 70;
            }
            LayoutFloat(it);
            rbSelect.IsChecked = true;
            SelectFloat(it);
            status.Text = "Şekil eklendi. Sürükle: taşı • köşe: boyutlandır • üstteki yuvarlak: döndür • sağ panelden renk/kalınlık/opaklık değiştir • Enter: uygula.";
        }

        void LoadShapeToPanel(FloatObject it)
        {
            suppressShapeChange = true;
            try
            {
                bool line = IsLine(it.Kind);
                tbColor.Text = Hex(line ? it.StrokeColor : it.FillColor);
                if (!line) tbStroke.Text = Hex(it.StrokeColor);
                cbShapeFill.IsChecked = it.HasFill;
                cbShapeStroke.IsChecked = it.HasStroke;
                slStrokeW.Value = Math.Max(slStrokeW.Minimum, Math.Min(slStrokeW.Maximum, it.StrokeWidth));
                slShapeOpacity.Value = Math.Max(slShapeOpacity.Minimum, Math.Min(slShapeOpacity.Maximum, it.ShapeOpacity * 100));
            }
            finally { suppressShapeChange = false; }
        }

        void ApplyPanelToShape(FloatObject it)
        {
            if (it == null || !it.IsShape) return;
            bool line = IsLine(it.Kind);
            it.StrokeWidth = slStrokeW.Value;
            it.ShapeOpacity = slShapeOpacity.Value / 100.0;
            Color c;
            if (line)
            {
                if (TryColor(tbColor.Text, out c)) it.StrokeColor = c;
                double cy = it.Y + it.Height / 2;
                it.Height = LineBoxHeight(it.StrokeWidth);
                it.Y = cy - it.Height / 2;
            }
            else
            {
                if (TryColor(tbColor.Text, out c)) it.FillColor = c;
                if (TryColor(tbStroke.Text, out c)) it.StrokeColor = c;
                it.HasFill = cbShapeFill.IsChecked == true;
                it.HasStroke = cbShapeStroke.IsChecked == true;
            }
            LayoutFloat(it);
        }

        void ShapeProp_Click(object sender, RoutedEventArgs e)
        {
            if (suppressShapeChange || selectedFloat == null || !selectedFloat.IsShape) return;
            ApplyPanelToShape(selectedFloat);
        }

        void ShapeSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (suppressShapeChange || selectedFloat == null || !selectedFloat.IsShape) return;
            ApplyPanelToShape(selectedFloat);
        }

        // ---------- Serbest nesneler (metin / fotoğraf / şekil) ----------
        FloatObject AddTextFloat(string value, double x, double y)
        {
            const double defaultSize = 48;
            var item = new FloatObject
            {
                IsText = true,
                TextValue = value,
                X = x,
                Y = y,
                Width = 80,
                Height = defaultSize * 1.8,
                Angle = 0
            };
            item.Text = new TextBlock
            {
                Text = value,
                Foreground = new SolidColorBrush(GetColor()),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = defaultSize,
                FontWeight = FontWeights.Normal,
                FontStyle = FontStyles.Normal,
                TextWrapping = TextWrapping.Wrap
            };
            item.Text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            item.Width = Math.Max(60, Math.Min(720, item.Text.DesiredSize.Width + 8));
            item.Height = Math.Max(defaultSize * 1.35, item.Text.DesiredSize.Height + 8);
            item.Root = CreateFloatRoot(item, item.Text);
            floatObjects.Add(item); floatLayer.Children.Add(item.Root); SelectFloat(item);
            LayoutFloat(item);
            status.Text = "Yazı eklendi. Çift tıklayarak düzenleyebilirsin.";
            return item;
        }

        void AddImageFloat(BitmapSource source, double x, double y)
        {
            if (Ready) Push();
            double scale = slStamp.Value / 100.0;
            var item = new FloatObject
            {
                IsText = false,
                Source = source,
                X = x - source.PixelWidth * scale / 2,
                Y = y - source.PixelHeight * scale / 2,
                Width = Math.Max(1, source.PixelWidth * scale),
                Height = Math.Max(1, source.PixelHeight * scale),
                Angle = 0
            };
            item.Image = new Image { Source = source, Stretch = Stretch.Fill, SnapsToDevicePixels = true };
            item.Root = CreateFloatRoot(item, item.Image);
            floatLayer.Children.Add(item.Root);
            Canvas.SetLeft(item.Root, item.X); Canvas.SetTop(item.Root, item.Y);
            floatObjects.Add(item); SelectFloat(item); LayoutFloat(item);
            status.Text = "Fotoğraf eklendi. Sürükleyerek taşı; ölçek ve açıyı sağ panelden değiştir; Enter ile uygula.";
        }

        Border CreateFloatRoot(FloatObject item, UIElement content)
        {
            var root = new Border
            {
                Width = item.Width,
                Height = item.Height,
                Child = content,
                Background = Brushes.Transparent,
                Tag = item,
                Cursor = Cursors.SizeAll,
                RenderTransformOrigin = new Point(.5, .5)
            };
            item.Rotation = new RotateTransform(item.Angle);
            root.RenderTransform = item.Rotation;
            root.MouseLeftButtonDown += Float_Down;
            root.MouseMove += Float_Move;
            root.MouseLeftButtonUp += Float_Up;
            LayoutFloat(item);
            return root;
        }

        void LayoutFloat(FloatObject item)
        {
            if (item?.Root == null) return;

            item.Root.Width = Math.Max(1, item.Width);
            item.Root.Height = Math.Max(1, item.Height);
            if (item.Rotation == null)
            {
                item.Rotation = new RotateTransform(item.Angle);
                item.Root.RenderTransform = item.Rotation;
            }
            else item.Rotation.Angle = item.Angle;

            Canvas.SetLeft(item.Root, item.X);
            Canvas.SetTop(item.Root, item.Y);
            if (item.Image != null)
            {
                item.Image.Width = item.Width;
                item.Image.Height = item.Height;
            }
            else if (item.Text != null)
            {
                item.Text.Width = item.Width;
                item.Text.Height = item.Height;
            }
            else if (item.Shape != null)
            {
                ApplyShapeStyle(item);
                item.Shape.Data = BuildShapeGeometry(item.Kind, item.Width, item.Height, EffStroke(item));
            }
            if (item == selectedFloat) PositionGizmos();
        }

        void SelectFloat(FloatObject item)
        {
            selectedFloat = item;
            if (item != null)
            {
                suppressAngleChange = true;
                try { slAngle.Value = (item.Angle % 360 + 360) % 360; }
                finally { suppressAngleChange = false; }

                if (!item.IsText && !item.IsShape && item.Source != null)
                {
                    suppressStampChange = true;
                    try
                    {
                        slStamp.Value = Math.Max(slStamp.Minimum, Math.Min(slStamp.Maximum,
                            item.Width / item.Source.PixelWidth * 100));
                    }
                    finally { suppressStampChange = false; }
                }
                if (item.IsShape) LoadShapeToPanel(item);
            }
            UpdateGizmos();
        }

        Border CreateGizmo(string text, double size, Color background, string tag, Cursor cursor, double fontSize = 14)
        {
            return new Border
            {
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(size / 2),
                Background = new SolidColorBrush(background),
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(1.2),
                Child = new TextBlock
                {
                    Text = text,
                    Foreground = Brushes.White,
                    FontSize = fontSize,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center
                },
                Cursor = cursor,
                Tag = tag
            };
        }

        void UpdateGizmos()
        {
            UpdatePanels();
            if (gizmoLayer == null) return;
            if (selectedFloat == null)
            {
                gizmoLayer.Children.Clear();
                rotateHandle = resizeHandle = rightResizeHandle = bottomResizeHandle = deleteHandle = null;
                selFrame = null;
                return;
            }

            if (rotateHandle == null || resizeHandle == null || rightResizeHandle == null ||
                bottomResizeHandle == null || deleteHandle == null || selFrame == null)
            {
                gizmoLayer.Children.Clear();
                selFrame = new System.Windows.Shapes.Rectangle
                {
                    Stroke = new SolidColorBrush(Color.FromRgb(10, 132, 255)),
                    StrokeThickness = 1.4,
                    StrokeDashArray = new DoubleCollection { 4, 3 },
                    IsHitTestVisible = false,
                    RenderTransformOrigin = new Point(.5, .5),
                    RenderTransform = new RotateTransform(0)
                };
                gizmoLayer.Children.Add(selFrame);

                rotateHandle = CreateGizmo("⟳", 28, Color.FromRgb(10, 132, 255), "ROTATE", Cursors.Hand, 20);
                resizeHandle = CreateGizmo("", 14, Colors.White, "RESIZE", Cursors.SizeNWSE);
                resizeHandle.Child = null;
                resizeHandle.BorderBrush = new SolidColorBrush(Color.FromRgb(10, 132, 255));
                resizeHandle.BorderThickness = new Thickness(2);
                rightResizeHandle = CreateGizmo("", 20, Colors.White, "RIGHT", Cursors.SizeWE);
                rightResizeHandle.Child = null;
                rightResizeHandle.BorderBrush = new SolidColorBrush(Color.FromRgb(10, 132, 255));
                rightResizeHandle.BorderThickness = new Thickness(2);
                bottomResizeHandle = CreateGizmo("", 14, Colors.White, "BOTTOM", Cursors.SizeNS);
                bottomResizeHandle.Child = null;
                bottomResizeHandle.BorderBrush = new SolidColorBrush(Color.FromRgb(10, 132, 255));
                bottomResizeHandle.BorderThickness = new Thickness(2);
                deleteHandle = CreateGizmo("×", 22, Color.FromRgb(225, 65, 75), "DELETE", Cursors.Hand, 17);
                foreach (var handle in new[] { rotateHandle, resizeHandle, rightResizeHandle, bottomResizeHandle, deleteHandle })
                {
                    handle.MouseLeftButtonDown += Float_Down;
                    handle.MouseMove += Float_Move;
                    handle.MouseLeftButtonUp += Float_Up;
                    gizmoLayer.Children.Add(handle);
                }
            }
            PositionGizmos();
        }

        // Tutamak merkezini, nesnenin dönüşünü hesaba katarak yerleştirir.
        void PlaceHandle(Border hd, FloatObject it, double lx, double ly, double s)
        {
            double th = it.Angle * Math.PI / 180.0, cs = Math.Cos(th), sn = Math.Sin(th);
            double ox = lx - it.Width / 2, oy = ly - it.Height / 2;
            double hx = it.X + it.Width / 2 + ox * cs - oy * sn;
            double hy = it.Y + it.Height / 2 + ox * sn + oy * cs;
            hd.RenderTransformOrigin = new Point(.5, .5);
            hd.RenderTransform = new ScaleTransform(s, s);
            Canvas.SetLeft(hd, hx - hd.Width / 2);
            Canvas.SetTop(hd, hy - hd.Height / 2);
        }

        void PositionGizmos()
        {
            var it = selectedFloat;
            if (it == null || rotateHandle == null || resizeHandle == null || selFrame == null) return;

            // Yakınlaştırınca tutamaçlar ekranda aynı boyutta kalsın.
            double s = Math.Min(4, Math.Max(0.35, 1.0 / Math.Max(0.02, zoom.ScaleX)));

            selFrame.Width = Math.Max(1, it.Width);
            selFrame.Height = Math.Max(1, it.Height);
            selFrame.StrokeThickness = 1.4 * s;
            selFrame.StrokeDashArray = new DoubleCollection { 4, 3 };
            Canvas.SetLeft(selFrame, it.X);
            Canvas.SetTop(selFrame, it.Y);
            var rt = selFrame.RenderTransform as RotateTransform;
            if (rt != null) rt.Angle = it.Angle;

            PlaceHandle(rotateHandle, it, it.Width / 2, -42 * s, s);
            PlaceHandle(deleteHandle, it, it.Width, 0, s);
            PlaceHandle(rightResizeHandle, it, it.Width, it.Height / 2, s);
            PlaceHandle(bottomResizeHandle, it, it.Width / 2, it.Height, s);
            PlaceHandle(resizeHandle, it, it.Width, it.Height, s);
            Panel.SetZIndex(rightResizeHandle, 100);
            Panel.SetZIndex(resizeHandle, 99);
            Panel.SetZIndex(bottomResizeHandle, 98);

            // Metinde yalnızca sağ-alt tutamaç fontu ölçekler. Görselde kenarlar bağımsız,
            // sağ-alt köşe en-boy oranını korur; şekilde köşe serbest (Shift = oranı koru).
            resizeHandle.Tag = it.IsText ? "TEXTSCALE" : "RESIZE";
            resizeHandle.Visibility = Visibility.Visible;
            bottomResizeHandle.Visibility = it.IsText ? Visibility.Collapsed : Visibility.Visible;
            rightResizeHandle.Visibility = it.IsText ? Visibility.Collapsed : Visibility.Visible;
        }

        void Float_Down(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;

            var element = sender as FrameworkElement;
            bool IsHandleTag(object tag) => tag is string value &&
                (value == "ROTATE" || value == "RESIZE" || value == "TEXTSCALE" ||
                 value == "RIGHT" || value == "BOTTOM" || value == "DELETE");

            if (element == null || (!(element.Tag is FloatObject) && !IsHandleTag(element.Tag)))
            {
                DependencyObject d = e.OriginalSource as DependencyObject;
                while (d != null && !(d is FrameworkElement fe &&
                    (fe.Tag is FloatObject || IsHandleTag(fe.Tag))))
                    d = VisualTreeHelper.GetParent(d);
                element = d as FrameworkElement;
            }
            if (element == null) return;

            var handle = element.Tag as string;
            FloatObject item = element.Tag as FloatObject;
            if (handle != null) item = selectedFloat;
            if (item == null) return;
            if (handle == "DELETE")
            {
                DeleteSel_Click(null, null);
                e.Handled = true;
                return;
            }
            SelectFloat(item);
            if (item.IsText && e.ClickCount >= 2)
            {
                EditTextFloat(item);
                e.Handled = true;
                return;
            }
            // Her taşıma / boyutlandırma / döndürme hareketi tek bir geçmiş adımıdır.
            if (handle == null || handle == "ROTATE" || handle == "RESIZE" ||
                handle == "TEXTSCALE" || handle == "RIGHT" || handle == "BOTTOM")
                Push();
            dragStart = e.GetPosition(floatLayer);
            floatStartX = item.X; floatStartY = item.Y;
            floatStartWidth = item.Width; floatStartHeight = item.Height;
            floatStartFontSize = item.Text?.FontSize ?? 0;
            draggingFloat = handle == null;
            resizingFloat = handle == "RESIZE" || handle == "TEXTSCALE" || handle == "RIGHT" || handle == "BOTTOM";
            activeResizeHandle = handle ?? "RESIZE";
            rotatingFloat = handle == "ROTATE";
            if (rotatingFloat)
            {
                var center = new Point(item.X + item.Width / 2, item.Y + item.Height / 2);
                var p = e.GetPosition(floatLayer);
                rotateStartMouseAngle = Math.Atan2(p.Y - center.Y, p.X - center.X) * 180 / Math.PI;
                rotateStartAngle = item.Angle;
            }
            if (item.Image != null)
                RenderOptions.SetBitmapScalingMode(item.Root, BitmapScalingMode.LowQuality);
            element.CaptureMouse();
            e.Handled = true;
        }

        void EditText_Click(object sender, RoutedEventArgs e)
        {
            if (selectedFloat != null && selectedFloat.IsText) EditTextFloat(selectedFloat);
        }

        void EditTextFloat(FloatObject item)
        {
            if (item == null || !item.IsText || item.Text == null) return;
            var before = Now();   // düzenleme geri alınabilsin
            var dialog = new TextEditWindow(item) { Owner = this };
            string oldValue = item.TextValue; double oldWidth = item.Width, oldHeight = item.Height;
            var oldFont = item.Text.FontFamily; double oldSize = item.Text.FontSize;
            var oldForeground = item.Text.Foreground; var oldWeight = item.Text.FontWeight;
            var oldStyle = item.Text.FontStyle; var oldAlignment = item.Text.TextAlignment;
            dialog.PreviewChanged += (s, e) => { try { ApplyTextDialog(item, dialog); } catch { } };
            bool? result = dialog.ShowDialog();
            if (result != true)
            {
                item.TextValue = oldValue; item.Text.Text = oldValue;
                item.Width = oldWidth; item.Height = oldHeight; item.Text.FontFamily = oldFont;
                item.Text.FontSize = oldSize; item.Text.Foreground = oldForeground;
                item.Text.FontWeight = oldWeight; item.Text.FontStyle = oldStyle;
                item.Text.TextAlignment = oldAlignment; LayoutFloat(item); SelectFloat(item);
                return;
            }
            try
            {
                ApplyTextDialog(item, dialog);
                SelectFloat(item);
                undo.Add(before); redo.Clear();
                if (undo.Count > 100) undo.RemoveAt(0);
                UpdateHistoryButtons();
                status.Text = "Yazı güncellendi.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Yazı güncellenemedi: " + ex.Message, "Yazı düzenleme", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        void ApplyTextDialog(FloatObject item, TextEditWindow dialog)
        {
            item.TextValue = dialog.EditedText;
            item.Text.Text = item.TextValue;
            item.Text.FontFamily = dialog.EditedFont;
            item.Text.FontSize = dialog.EditedSize;
            item.Text.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dialog.EditedColor));
            item.Text.FontWeight = dialog.IsBold ? FontWeights.Bold : FontWeights.Normal;
            item.Text.FontStyle = dialog.IsItalic ? FontStyles.Italic : FontStyles.Normal;
            item.Text.TextAlignment = dialog.EditedAlignment;
            item.Text.TextWrapping = TextWrapping.Wrap;
            item.Text.Width = double.NaN;
            item.Text.Height = double.NaN;
            item.Text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            item.Width = Math.Max(60, Math.Min(720, item.Text.DesiredSize.Width + 8));
            item.Text.Width = item.Width;
            item.Text.Measure(new Size(item.Width, double.PositiveInfinity));
            item.Height = Math.Max(dialog.EditedSize * 1.35, item.Text.DesiredSize.Height + 8);
            item.Text.Height = item.Height;
            LayoutFloat(item);
        }

        void Float_Move(object sender, MouseEventArgs e)
        {
            if (selectedFloat == null || (!draggingFloat && !resizingFloat && !rotatingFloat)) return;
            var it = selectedFloat;
            var p = e.GetPosition(floatLayer);
            if (draggingFloat)
            {
                it.X = floatStartX + p.X - dragStart.X;
                it.Y = floatStartY + p.Y - dragStart.Y;
            }
            else if (resizingFloat)
            {
                // Fare hareketini nesnenin kendi eksenlerine çevir (döndürülmüş nesnede de doğru çalışsın).
                double th = it.Angle * Math.PI / 180.0, cs = Math.Cos(th), sn = Math.Sin(th);
                double dxs = p.X - dragStart.X, dys = p.Y - dragStart.Y;
                double dx = dxs * cs + dys * sn;
                double dy = -dxs * sn + dys * cs;
                double width = floatStartWidth;
                double height = floatStartHeight;
                bool shiftKey = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

                if (activeResizeHandle == "TEXTSCALE" && it.IsText && it.Text != null)
                {
                    double baseSize = Math.Max(40, Math.Max(floatStartWidth, floatStartHeight));
                    double factor = Math.Max(0.15, 1.0 + (dx + dy) / (2.0 * baseSize));
                    double newSize = Math.Max(8, Math.Min(400, floatStartFontSize * factor));
                    factor = newSize / Math.Max(1, floatStartFontSize);
                    it.Text.FontSize = newSize;
                    width = Math.Max(40, floatStartWidth * factor);
                    height = Math.Max(25, floatStartHeight * factor);
                }
                else if (activeResizeHandle == "RIGHT")
                {
                    width = Math.Max(IsLine(it.Kind) ? 10 : 20, floatStartWidth + dx);
                    if (it.IsText && it.Text != null)
                    {
                        it.Text.Width = width;
                        it.Text.Height = double.NaN;
                        it.Text.Measure(new Size(width, double.PositiveInfinity));
                        height = Math.Max(it.Text.FontSize * 1.35, it.Text.DesiredSize.Height + 8);
                    }
                }
                else if (activeResizeHandle == "BOTTOM")
                {
                    height = Math.Max(20, floatStartHeight + dy);
                }
                else
                {
                    width = Math.Max(20, floatStartWidth + dx);
                    height = Math.Max(20, floatStartHeight + dy);
                    if (it.Source != null || (it.IsShape && shiftKey))
                    {
                        double ratio = floatStartWidth / Math.Max(1, floatStartHeight);
                        if (Math.Abs(dx) >= Math.Abs(dy)) height = width / ratio;
                        else width = height * ratio;
                    }
                }

                // Sol-üst köşe (nesnenin kendi eksenlerinde) sabit kalsın.
                double c0x = floatStartX + floatStartWidth / 2, c0y = floatStartY + floatStartHeight / 2;
                double fx = c0x + (-floatStartWidth / 2) * cs - (-floatStartHeight / 2) * sn;
                double fy = c0y + (-floatStartWidth / 2) * sn + (-floatStartHeight / 2) * cs;
                double ncx = fx + (width / 2) * cs - (height / 2) * sn;
                double ncy = fy + (width / 2) * sn + (height / 2) * cs;
                it.Width = width;
                it.Height = height;
                it.X = ncx - width / 2;
                it.Y = ncy - height / 2;
            }
            else if (rotatingFloat)
            {
                var center = new Point(it.X + it.Width / 2, it.Y + it.Height / 2);
                double angle = Math.Atan2(p.Y - center.Y, p.X - center.X) * 180 / Math.PI;
                it.Angle = rotateStartAngle + angle - rotateStartMouseAngle;
                if (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift))
                    it.Angle = Math.Round(it.Angle / 15.0) * 15.0;
                suppressAngleChange = true;
                slAngle.Value = (it.Angle % 360 + 360) % 360;
                suppressAngleChange = false;
            }
            LayoutFloat(it);
            e.Handled = true;
        }

        void Float_Up(object sender, MouseButtonEventArgs e)
        {
            if (draggingFloat || resizingFloat || rotatingFloat)
            {
                if (selectedFloat?.Root != null)
                    RenderOptions.SetBitmapScalingMode(selectedFloat.Root, BitmapScalingMode.HighQuality);
                draggingFloat = resizingFloat = rotatingFloat = false;
                Mouse.Capture(null);
                UpdateGizmos();
                e.Handled = true;
            }
        }

        // ---------- Katman sırası (öne getir / arkaya gönder) ----------
        // mode: 0 = en öne, 1 = bir öne, 2 = bir arkaya, 3 = en arkaya
        void MoveZ(int mode)
        {
            var it = selectedFloat;
            if (it == null) return;
            int i = floatObjects.IndexOf(it), n = floatObjects.Count;
            if (i < 0) return;
            int j = mode == 0 ? n - 1 : mode == 1 ? Math.Min(n - 1, i + 1) : mode == 2 ? Math.Max(0, i - 1) : 0;
            if (j == i)
            {
                status.Text = (mode == 0 || mode == 1) ? "Nesne zaten en önde." : "Nesne zaten en arkada.";
                return;
            }
            Push();
            floatObjects.RemoveAt(i);
            floatObjects.Insert(j, it);
            floatLayer.Children.Remove(it.Root);
            floatLayer.Children.Insert(j, it.Root);
            status.Text = mode == 0 ? "En öne getirildi." : mode == 1 ? "Bir öne alındı." : mode == 2 ? "Bir arkaya alındı." : "En arkaya gönderildi.";
        }

        void ZFront_Click(object sender, RoutedEventArgs e) => MoveZ(0);
        void ZUp_Click(object sender, RoutedEventArgs e) => MoveZ(1);
        void ZDown_Click(object sender, RoutedEventArgs e) => MoveZ(2);
        void ZBack_Click(object sender, RoutedEventArgs e) => MoveZ(3);

        void ApplyFloats_Click(object sender, RoutedEventArgs e)
        {
            if (!Ready || floatObjects.Count == 0) return;
            Push();
            var items = floatObjects.ToArray();
            Overlay(dc =>
            {
                foreach (var item in items)
                {
                    dc.PushTransform(new RotateTransform(item.Angle, item.X + item.Width / 2, item.Y + item.Height / 2));
                    if (item.IsText && item.Text != null)
                    {
                        // Her yazı kendi yazı tipi / rengi / hizasıyla işlenir.
                        var tb = item.Text;
                        var ft = new FormattedText(item.TextValue ?? "", CultureInfo.CurrentUICulture,
                            FlowDirection.LeftToRight, new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, FontStretches.Normal),
                            tb.FontSize, tb.Foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                        ft.MaxTextWidth = Math.Max(1, item.Width);
                        ft.TextAlignment = tb.TextAlignment;
                        dc.DrawText(ft, new Point(item.X, item.Y));
                    }
                    else if (item.IsShape)
                        DrawShapeTo(dc, item);
                    else if (item.Source != null)
                        dc.DrawImage(item.Source, new Rect(item.X, item.Y, item.Width, item.Height));
                    dc.Pop();
                }
            });
            ClearFloats(); Refresh();
            status.Text = "Nesneler görsele uygulandı.";
        }

        void ClearFloats()
        {
            floatLayer.Children.Clear(); floatObjects.Clear(); selectedFloat = null;
            draggingFloat = resizingFloat = rotatingFloat = false;
            drawingShape = false; shapeDraft = null;
            if (gizmoLayer != null) gizmoLayer.Children.Clear();
            rotateHandle = resizeHandle = rightResizeHandle = bottomResizeHandle = deleteHandle = null;
            selFrame = null;
            UpdatePanels();
        }

        void Duplicate_Click(object sender, RoutedEventArgs e)
        {
            if (selectedFloat == null) { status.Text = "Önce bir yazı, fotoğraf veya şekil seç."; return; }
            var old = selectedFloat;
            if (old.IsText)
            {
                Push();
                AddTextFloat(old.TextValue, old.X + 20, old.Y + 20);
                var copy = selectedFloat;
                // biçimlendirmeyi de kopyala
                if (old.Text != null && copy.Text != null)
                {
                    copy.Text.FontFamily = old.Text.FontFamily;
                    copy.Text.FontSize = old.Text.FontSize;
                    copy.Text.Foreground = old.Text.Foreground;
                    copy.Text.FontWeight = old.Text.FontWeight;
                    copy.Text.FontStyle = old.Text.FontStyle;
                    copy.Text.TextAlignment = old.Text.TextAlignment;
                }
                copy.Width = old.Width; copy.Height = old.Height; copy.Angle = old.Angle;
                LayoutFloat(copy);
                SelectFloat(copy);
            }
            else if (old.IsShape)
            {
                Push();
                var copy = CreateShapeFloat(old.Kind, old.X + 20, old.Y + 20, old.Width, old.Height);
                copy.Angle = old.Angle;
                copy.HasFill = old.HasFill; copy.HasStroke = old.HasStroke;
                copy.FillColor = old.FillColor; copy.StrokeColor = old.StrokeColor;
                copy.StrokeWidth = old.StrokeWidth; copy.ShapeOpacity = old.ShapeOpacity;
                LayoutFloat(copy);
                SelectFloat(copy);
            }
            else if (old.Source != null)
            {
                AddImageFloat(old.Source, old.X + old.Width / 2 + 20, old.Y + old.Height / 2 + 20);
                selectedFloat.Width = old.Width; selectedFloat.Height = old.Height; selectedFloat.Angle = old.Angle;
                LayoutFloat(selectedFloat);
            }
        }

        void DeleteSel_Click(object sender, RoutedEventArgs e)
        {
            if (selectedFloat == null) return;
            Push();
            floatLayer.Children.Remove(selectedFloat.Root);
            floatObjects.Remove(selectedFloat); selectedFloat = null;
            UpdateGizmos();
            status.Text = "Seçili nesne silindi.";
        }

        void Stamp_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (suppressStampChange || selectedFloat == null || selectedFloat.IsText || selectedFloat.IsShape || selectedFloat.Source == null) return;
            double ratio = slStamp.Value / 100.0;
            selectedFloat.Width = selectedFloat.Source.PixelWidth * ratio;
            selectedFloat.Height = selectedFloat.Source.PixelHeight * ratio;
            LayoutFloat(selectedFloat);
        }

        void Angle_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (suppressAngleChange || selectedFloat == null) return;
            selectedFloat.Angle = slAngle.Value;
            LayoutFloat(selectedFloat);
        }

        DrawingBrush CreateCheckerBrush()
        {
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 16, 16))));
            var squares = new GeometryGroup();
            squares.Children.Add(new RectangleGeometry(new Rect(0, 0, 8, 8)));
            squares.Children.Add(new RectangleGeometry(new Rect(8, 8, 8, 8)));
            group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(190, 190, 190)), null, squares));
            return new DrawingBrush(group) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 16, 16), ViewportUnits = BrushMappingMode.Absolute };
        }

        void CanvasBg_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (canvasBgMode?.SelectedItem is ComboBoxItem item)
                ApplyCanvasBackground(item.Content?.ToString() ?? "Kareli");
        }

        void ApplyCanvasBackground(string mode)
        {
            if (canvasSurface == null) return;
            switch (mode)
            {
                case "Koyu": canvasSurface.Background = new SolidColorBrush(Color.FromRgb(48, 48, 52)); break;
                case "Siyah": canvasSurface.Background = Brushes.Black; break;
                case "Gizle": canvasSurface.Background = Brushes.Transparent; break;
                default: canvasSurface.Background = CreateCheckerBrush(); break;
            }
        }

        // Kaydırma: orta tuş (fırça dışı araçlarda) veya boşluk + sol tuş.
        // Fırça araçlarında orta tuşla sürükleme = fırça boyutu.
        void Scroller_Down(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Middle && Ready && IsBrushTool(Cur()))
            {
                sizingBrush = true;
                sizeStartX = e.GetPosition(scroller).X;
                sizeStartVal = slBrush.Value;
                scroller.CaptureMouse();
                e.Handled = true;
                return;
            }

            bool space = Keyboard.IsKeyDown(Key.Space);
            if (e.ChangedButton != MouseButton.Middle && !(space && e.ChangedButton == MouseButton.Left)) return;
            panning = true;
            panLast = e.GetPosition(scroller);
            scroller.Cursor = Cursors.SizeAll;
            scroller.CaptureMouse();
            e.Handled = true;
        }

        void Scroller_Move(object sender, MouseEventArgs e)
        {
            if (sizingBrush)
            {
                var q = e.GetPosition(scroller);
                slBrush.Value = Math.Max(slBrush.Minimum, Math.Min(slBrush.Maximum, sizeStartVal + (q.X - sizeStartX) * 0.6));
                UpdateRings(curX, curY);
                e.Handled = true;
                return;
            }
            if (!panning) return;
            var p = e.GetPosition(scroller);
            double dx = p.X - panLast.X;
            double dy = p.Y - panLast.Y;
            if (Math.Abs(dx) > 0.01 || Math.Abs(dy) > 0.01)
            {
                scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset - dx);
                scroller.ScrollToVerticalOffset(scroller.VerticalOffset - dy);
                panLast = p;
            }
            e.Handled = true;
        }

        void Scroller_Up(object sender, MouseButtonEventArgs e)
        {
            if (sizingBrush)
            {
                sizingBrush = false;
                scroller.ReleaseMouseCapture();
                e.Handled = true;
                return;
            }
            if (!panning) return;
            panning = false;
            scroller.Cursor = Cursors.Arrow;
            scroller.ReleaseMouseCapture();
            e.Handled = true;
        }

        // ---------- Küçük giriş penceresi ----------
        string Prompt(string title, string label, string def)
        {
            var tb = MkTb(300, def);
            tb.Margin = new Thickness(0, 6, 0, 12);
            var ok = MkBtn("Tamam", true);
            ok.IsDefault = true;
            ok.MinWidth = 90;
            ok.HorizontalAlignment = HorizontalAlignment.Right;
            var win = new Window
            {
                Title = title,
                SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                Owner = this,
                Background = new SolidColorBrush(DlgBg),
                Foreground = Brushes.White,
                Content = new StackPanel
                {
                    Margin = new Thickness(18),
                    Children = { new TextBlock { Text = label }, tb, ok }
                }
            };
            string result = null;
            ok.Click += (s, e) => { result = tb.Text; win.DialogResult = true; };
            win.Loaded += (s, e) => { tb.Focus(); tb.SelectAll(); };
            win.ShowDialog();
            return result;
        }

        // ===== KISA KODDAN AKTARILAN YARDIMCILAR =====
        // =====================================================================
        //  Ortak küçük yardımcılar
        // =====================================================================
        static SolidColorBrush Br(byte r, byte g, byte b) { return new SolidColorBrush(Color.FromRgb(r, g, b)); }
        static byte ClampB(double v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : (int)(v + 0.5)); }
        static double Cl01(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static (string, Action) Mi(string t, Action a) { return (t, a); }

        // Ana pencerenin koyu temalı stilini (Slider, CheckBox) diyaloglara uygular.
        static T Skin<T>(T c, Window owner) where T : FrameworkElement
        {
            var st = owner?.TryFindResource(typeof(T)) as Style;
            if (st != null) c.Style = st;
            return c;
        }

        static Slider MkSlider(Window owner, double min, double max, double val)
        {
            return Skin(new Slider { Minimum = min, Maximum = max, Value = val }, owner);
        }

        static CheckBox MkCheck(Window owner, string text, bool on)
        {
            return Skin(new CheckBox { Content = text, IsChecked = on, Foreground = Brushes.White, Margin = new Thickness(0, 8, 0, 0) }, owner);
        }

        static Slider AddSliderRow(Panel host, Window owner, string label, double min, double max, double val, Action changed)
        {
            var sl = MkSlider(owner, min, max, val);
            var vt = new TextBlock { Foreground = Br(142, 142, 147), Text = Math.Round(val).ToString("0", CultureInfo.InvariantCulture) };
            var dp = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            DockPanel.SetDock(vt, Dock.Right);
            dp.Children.Add(vt);
            dp.Children.Add(new TextBlock { Text = label, Foreground = Brushes.White });
            host.Children.Add(dp);
            host.Children.Add(sl);
            sl.ValueChanged += (s, e) =>
            {
                vt.Text = Math.Round(sl.Value).ToString("0", CultureInfo.InvariantCulture);
                changed();
            };
            return sl;
        }

        static DrawingBrush CheckerBrush()
        {
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 16, 16))));
            var sq = new GeometryGroup();
            sq.Children.Add(new RectangleGeometry(new Rect(0, 0, 8, 8)));
            sq.Children.Add(new RectangleGeometry(new Rect(8, 8, 8, 8)));
            group.Children.Add(new GeometryDrawing(Br(190, 190, 190), null, sq));
            return new DrawingBrush(group) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 16, 16), ViewportUnits = BrushMappingMode.Absolute };
        }

        // =====================================================================
        //  YENİ GÖRSEL penceresi  (en-boy oranı seçenekleri + oran kilidi eklendi)
        // =====================================================================


        // ===== KISA KODDAN AKTARILAN YENİ ARAÇLAR =====


        // =====================================================================
        //  Menü / ayar çubuğu
        // =====================================================================
        const string IcLevels = "M4,20 V11 M9,20 V4 M14,20 V13 M19,20 V8";
        const string IcSharp = "M12,4 L21,20 H3 Z";
        const string IcRefresh = "M3,12 A9,9 0 0 1 18.5,5.7 L21,8 M21,3 V8 H16 M21,12 A9,9 0 0 1 5.5,18.3 L3,16 M3,21 V16 H8";
        const string IcSun = "M12,8 A4,4 0 1 0 12,16 A4,4 0 1 0 12,8 M12,2 V4 M12,20 V22 M4.9,4.9 L6.3,6.3 M17.7,17.7 L19.1,19.1 M2,12 H4 M20,12 H22 M4.9,19.1 L6.3,17.7 M17.7,6.3 L19.1,4.9";
        const string IcSliders = "M4,21 V14 M4,10 V3 M12,21 V12 M12,8 V3 M20,21 V16 M20,12 V3 M1,14 H7 M9,8 H15 M17,16 H23";
        const string IcFunnel = "M3,4 H21 L14,12.5 V19 L10,21 V12.5 Z";
        const string IcFrame = "M3,3 H21 V21 H3 Z M7,7 H17 V17 H7 Z";
        const string IcCircle = "M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3";
        const string IcMargin = "M4,4 H20 V20 H4 Z M8,12 H16 M12,8 V16";
        const string IcLine = "M3,3 H21 V21 H3 Z";
        const string IcRatio = "M3,6 H21 V18 H3 Z M7,10 H17";

        System.Windows.Shapes.Path MkIcon(string data)
        {
            var p = new System.Windows.Shapes.Path { Data = Geometry.Parse(data) };
            var st = TryFindResource("Ico") as Style;
            if (st != null) p.Style = st;
            return p;
        }

        static Border Sep()
        {
            return new Border { Width = 1, Height = 26, Background = Br(68, 68, 68), Margin = new Thickness(8, 4, 8, 4) };
        }

        void ShowMenu(FrameworkElement anchor, IEnumerable<(string Text, Action Act)> items)
        {
            var panel = new StackPanel { Margin = new Thickness(4) };
            var pop = new System.Windows.Controls.Primitives.Popup
            {
                PlacementTarget = anchor,
                Placement = PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = true,
                PopupAnimation = PopupAnimation.Fade
            };
            foreach (var it in items)
            {
                if (it.Text == "-")
                {
                    panel.Children.Add(new Border { Height = 1, Background = Br(75, 75, 82), Margin = new Thickness(6, 4, 6, 4) });
                    continue;
                }
                var act = it.Act;
                var row = new Border
                {
                    Padding = new Thickness(12, 7, 18, 7),
                    CornerRadius = new CornerRadius(6),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Child = new TextBlock { Text = it.Text, Foreground = Brushes.White }
                };
                row.MouseEnter += (s, e) => row.Background = Br(10, 132, 255);
                row.MouseLeave += (s, e) => row.Background = Brushes.Transparent;
                row.MouseLeftButtonUp += (s, e) => { pop.IsOpen = false; act(); };
                panel.Children.Add(row);
            }
            pop.Child = new Border
            {
                Background = Br(43, 43, 48),
                BorderBrush = Br(74, 74, 82),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 4, 10, 10),
                MinWidth = 200,
                Child = panel,
                Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 2, Opacity = 0.5, Color = Colors.Black }
            };
            pop.IsOpen = true;
        }

        UIElement AdjBtn(string icon, string text, string tip, Action<FrameworkElement> click, Func<IEnumerable<(string, Action)>> menu)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 4, 0) };
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(MkIcon(icon));
            content.Children.Add(new TextBlock { Text = text, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            var main = new Button { Content = content, ToolTip = tip, Margin = new Thickness(3, 3, menu != null ? 1 : 3, 3) };
            main.Click += (s, e) => click(main);
            sp.Children.Add(main);
            if (menu != null)
            {
                var arrow = new Button { Content = "▾", ToolTip = "Seçenekler", Padding = new Thickness(7, 6, 7, 6), Margin = new Thickness(0, 3, 3, 3) };
                arrow.Click += (s, e) => ShowMenu(arrow, menu());
                sp.Children.Add(arrow);
            }
            return sp;
        }

        void BuildAdjustBar()
        {
            if (adjustHost == null) return;
            var hst = adjustHost.Children;
            hst.Clear();

            hst.Add(AdjBtn(IcLevels, "Otom Düzey", "Renk düzeylerini otomatik ayarlar", s => AutoLevel(0), () => new[] {
                Mi("Otomatik düzey", () => AutoLevel(0)),
                Mi("Otomatik kontrast", () => AutoLevel(1)),
                Mi("Otomatik renk dengesi", () => AutoLevel(2)) }));

            hst.Add(AdjBtn(IcSharp, "Keskinlik", "Keskinleştir / yumuşat", s => Sharpen("Keskinlik (orta)", 2, 1.2), () => new[] {
                Mi("Hafif keskinlik", () => Sharpen("Keskinlik (hafif)", 1, 0.7)),
                Mi("Orta keskinlik", () => Sharpen("Keskinlik (orta)", 2, 1.2)),
                Mi("Güçlü keskinlik", () => Sharpen("Keskinlik (güçlü)", 2, 2.2)),
                Mi("-", null),
                Mi("Yumuşat", () => RunOp("Yumuşatma", (a, W, H) => BlurImage(a, W, H, 1, 2))) }));

            hst.Add(AdjBtn(IcRefresh, "Tazeleme", "Parlak, canlı, hafif ışıltılı görünüm", s => Bloom("Tazeleme (orta)", 0.6), () => new[] {
                Mi("Hafif", () => Bloom("Tazeleme (hafif)", 0.35)),
                Mi("Orta", () => Bloom("Tazeleme (orta)", 0.6)),
                Mi("Güçlü", () => Bloom("Tazeleme (güçlü)", 0.95)) }));

            hst.Add(AdjBtn(IcSun, "Arka Işığı", "Karanlık (ters ışıklı) bölgeleri aydınlatır", s => Backlight("Arka ışığı (orta)", 0.75), () => new[] {
                Mi("Hafif", () => Backlight("Arka ışığı (hafif)", 0.45)),
                Mi("Orta", () => Backlight("Arka ışığı (orta)", 0.75)),
                Mi("Güçlü", () => Backlight("Arka ışığı (güçlü)", 1.0)) }));

            hst.Add(Sep());

            hst.Add(AdjBtn(IcSliders, "Parlak, Renk", "Parlaklık, kontrast, doygunluk, ton, sıcaklık", s => OpenColorAdjust(), () => new[] {
                Mi("Parlak, Renk penceresi…", () => OpenColorAdjust()),
                Mi("-", null),
                Mi("Parlaklık +", () => QuickAdj("Parlaklık +", new ColorAdj { Bri = 20 })),
                Mi("Parlaklık −", () => QuickAdj("Parlaklık −", new ColorAdj { Bri = -20 })),
                Mi("Kontrast +", () => QuickAdj("Kontrast +", new ColorAdj { Con = 25 })),
                Mi("Kontrast −", () => QuickAdj("Kontrast −", new ColorAdj { Con = -25 })),
                Mi("Doygunluk +", () => QuickAdj("Doygunluk +", new ColorAdj { Sat = 30 })),
                Mi("Doygunluk −", () => QuickAdj("Doygunluk −", new ColorAdj { Sat = -30 })),
                Mi("Sıcak ton", () => QuickAdj("Sıcak ton", new ColorAdj { Temp = 30 })),
                Mi("Soğuk ton", () => QuickAdj("Soğuk ton", new ColorAdj { Temp = -30 })) }));

            hst.Add(AdjBtn(IcFunnel, "Filtre", "Hazır filtreler", s => ShowMenu(s, FilterMenu()), () => FilterMenu()));

            hst.Add(Sep());

            hst.Add(AdjBtn(IcFrame, "Çerçeve", "Marj, köşe yuvarlama ve çerçeve çizgisi (önizlemeli)", s => OpenFrame(0), null));
            hst.Add(AdjBtn(IcCircle, "Daire", "Görseli daire / elips olarak kırp (köşeler şeffaf olur)", s => CircleCrop(), null));
            hst.Add(AdjBtn(IcMargin, "Marj", "Görselin etrafına boşluk ekle", s => OpenFrame(1), null));
            hst.Add(AdjBtn(IcLine, "Çerç.Çizgisi", "Görselin etrafına çizgi ekle", s => OpenFrame(3), null));

            hst.Add(Sep());

            hst.Add(AdjBtn(IcRatio, "Oranla Kır", "Görseli ortadan seçilen en-boy oranına kırp", s => ShowMenu(s, RatioMenu()), () => RatioMenu()));
        }

        IEnumerable<(string, Action)> RatioMenu()
        {
            return new[] {
                Mi("16:9  (yatay video)", () => CropToRatio(16, 9)),
                Mi("9:16  (dikey / story)", () => CropToRatio(9, 16)),
                Mi("1:1  (kare)", () => CropToRatio(1, 1)),
                Mi("4:3", () => CropToRatio(4, 3)),
                Mi("3:4", () => CropToRatio(3, 4)),
                Mi("3:2", () => CropToRatio(3, 2)),
                Mi("2:3", () => CropToRatio(2, 3)),
                Mi("4:5  (Instagram)", () => CropToRatio(4, 5)),
                Mi("21:9  (ultra geniş)", () => CropToRatio(21, 9)) };
        }

        IEnumerable<(string, Action)> FilterMenu()
        {
            return new[] {
                Mi("Griskala", () => RunOp("Griskala", FxGray)),
                Mi("Eskitme (sepya)", () => RunOp("Sepya", FxSepia)),
                Mi("Negatif", () => RunOp("Negatif", (a, W, H) => FxLut(a, v => 255 - v))),
                Mi("-", null),
                Mi("Bulanıklaştır (hafif)", () => RunOp("Bulanıklaştırma", (a, W, H) => BlurImage(a, W, H, 2, 2))),
                Mi("Bulanıklaştır (güçlü)", () => RunOp("Bulanıklaştırma", (a, W, H) => BlurImage(a, W, H, Math.Max(4, Math.Max(W, H) / 100), 3))),
                Mi("Kabartma", () => RunOp("Kabartma", FxEmboss)),
                Mi("Kenar bul", () => RunOp("Kenar bulma", FxEdge)),
                Mi("Karakalem", () => RunOp("Karakalem", FxSketch)),
                Mi("Posterize", () => RunOp("Posterize", (a, W, H) => FxLut(a, v => (int)(Math.Round(v * 4 / 255.0) * 255 / 4)))),
                Mi("Solarize", () => RunOp("Solarize", (a, W, H) => FxLut(a, v => v > 127 ? 255 - v : v))),
                Mi("Gürültü ekle", () => RunOp("Gürültü", FxNoise)),
                Mi("Mozaik", () => RunOp("Mozaik", FxMosaic)),
                Mi("Vinyet (köşeleri karart)", () => RunOp("Vinyet", FxVignette)) };
        }

        // =====================================================================
        //  Ortak işlem koşucusu
        // =====================================================================
        bool PrepOp()
        {
            if (!Ready) { status.Text = "Önce bir görsel aç ya da yeni görsel oluştur."; return false; }
            if (floatObjects.Count > 0) ApplyFloats_Click(null, null);
            return true;
        }

        void RunOp(string name, Func<byte[], int, int, byte[]> op)
        {
            if (!PrepOp()) return;
            Push();
            try
            {
                var dst = op(px, w, h);
                Buffer.BlockCopy(dst, 0, px, 0, px.Length);
                Refresh();
                status.Text = name + " uygulandı.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("İşlem uygulanamadı: " + ex.Message, name, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // =====================================================================
        //  Bulanıklık çekirdeği (alfa ağırlıklı, ayrılabilir kutu bulanıklığı)
        // =====================================================================
        static float[] BlurPremult(byte[] src, int W, int H, int r, int passes)
        {
            var d = new float[W * H * 4];
            var t = new float[W * H * 4];
            Parallel.For(0, W * H, i =>
            {
                int k = i * 4; float al = src[k + 3] / 255f;
                d[k] = src[k] * al; d[k + 1] = src[k + 1] * al; d[k + 2] = src[k + 2] * al; d[k + 3] = al;
            });
            for (int p = 0; p < passes; p++) { BoxPass(d, t, W, H, r, true); BoxPass(t, d, W, H, r, false); }
            return d;
        }

        static void BoxPass(float[] s, float[] o, int W, int H, int r, bool horiz)
        {
            int len = horiz ? W : H, lines = horiz ? H : W;
            int stride = horiz ? 4 : W * 4, lineStride = horiz ? W * 4 : 4;
            float inv = 1f / (2 * r + 1);
            Parallel.For(0, lines, ln =>
            {
                int bas = ln * lineStride;
                float s0 = 0, s1 = 0, s2 = 0, s3 = 0;
                for (int j = 0; j <= Math.Min(r, len - 1); j++)
                {
                    int k = bas + j * stride; s0 += s[k]; s1 += s[k + 1]; s2 += s[k + 2]; s3 += s[k + 3];
                }
                for (int j = 0; j < len; j++)
                {
                    int k = bas + j * stride;
                    o[k] = s0 * inv; o[k + 1] = s1 * inv; o[k + 2] = s2 * inv; o[k + 3] = s3 * inv;
                    int add = j + r + 1, rem = j - r;
                    if (add < len) { int q = bas + add * stride; s0 += s[q]; s1 += s[q + 1]; s2 += s[q + 2]; s3 += s[q + 3]; }
                    if (rem >= 0) { int q = bas + rem * stride; s0 -= s[q]; s1 -= s[q + 1]; s2 -= s[q + 2]; s3 -= s[q + 3]; }
                }
            });
        }

        static byte[] BlurImage(byte[] src, int W, int H, int r, int passes)
        {
            var bl = BlurPremult(src, W, H, Math.Max(1, r), passes);
            var dst = (byte[])src.Clone();
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int k = (y * W + x) * 4;
                    if (src[k + 3] == 0) continue;
                    float a = bl[k + 3];
                    if (a < 1e-4f) continue;
                    dst[k] = ClampB(bl[k] / a); dst[k + 1] = ClampB(bl[k + 1] / a); dst[k + 2] = ClampB(bl[k + 2] / a);
                }
            });
            return dst;
        }

        // =====================================================================
        //  Otom Düzey / Keskinlik / Tazeleme / Arka Işığı
        // =====================================================================
        static void HistRange(int[] hst, long clip, out int lo, out int hi)
        {
            long acc = 0; lo = 0;
            for (int v = 0; v < 256; v++) { acc += hst[v]; if (acc > clip) { lo = v; break; } }
            acc = 0; hi = 255;
            for (int v = 255; v >= 0; v--) { acc += hst[v]; if (acc > clip) { hi = v; break; } }
        }

        void AutoLevel(int mode)
        {
            string[] names = { "Otomatik düzey", "Otomatik kontrast", "Otomatik renk dengesi" };
            RunOp(names[mode], (src, W, H) =>
            {
                var dst = (byte[])src.Clone();
                int n = W * H;
                var hist = new int[4][];
                for (int c = 0; c < 4; c++) hist[c] = new int[256];
                long total = 0; double sb = 0, sg = 0, sr = 0;
                for (int i = 0; i < n; i++)
                {
                    int k = i * 4;
                    if (src[k + 3] == 0) continue;
                    hist[0][src[k]]++; hist[1][src[k + 1]]++; hist[2][src[k + 2]]++;
                    hist[3][(int)(0.299 * src[k + 2] + 0.587 * src[k + 1] + 0.114 * src[k])]++;
                    total++; sb += src[k]; sg += src[k + 1]; sr += src[k + 2];
                }
                if (total == 0) return dst;
                var lut = new byte[3][];
                for (int c = 0; c < 3; c++) lut[c] = new byte[256];
                if (mode == 2)
                {
                    double mean = (sb + sg + sr) / (3.0 * total);
                    double[] gain = { mean / Math.Max(1, sb / total), mean / Math.Max(1, sg / total), mean / Math.Max(1, sr / total) };
                    for (int c = 0; c < 3; c++)
                        for (int v = 0; v < 256; v++) lut[c][v] = ClampB(v * gain[c]);
                }
                else
                {
                    long clip = (long)(total * 0.005);
                    for (int c = 0; c < 3; c++)
                    {
                        int lo, hi;
                        HistRange(hist[mode == 0 ? c : 3], clip, out lo, out hi);
                        if (hi - lo < 8) { lo = 0; hi = 255; }
                        for (int v = 0; v < 256; v++) lut[c][v] = ClampB((v - lo) * 255.0 / (hi - lo));
                    }
                }
                Parallel.For(0, n, i =>
                {
                    int k = i * 4;
                    if (src[k + 3] == 0) return;
                    dst[k] = lut[0][src[k]]; dst[k + 1] = lut[1][src[k + 1]]; dst[k + 2] = lut[2][src[k + 2]];
                });
                return dst;
            });
        }

        void Sharpen(string name, int radius, double amount)
        {
            RunOp(name, (src, W, H) =>
            {
                var bl = BlurPremult(src, W, H, radius, 2);
                var dst = (byte[])src.Clone();
                Parallel.For(0, H, y =>
                {
                    for (int x = 0; x < W; x++)
                    {
                        int k = (y * W + x) * 4;
                        if (src[k + 3] == 0) continue;
                        float a = bl[k + 3];
                        for (int c = 0; c < 3; c++)
                        {
                            double b = a > 1e-4f ? bl[k + c] / a : src[k + c];
                            dst[k + c] = ClampB(src[k + c] + (src[k + c] - b) * amount);
                        }
                    }
                });
                return dst;
            });
        }

        // Tazeleme: parlak bölgelerden yumuşak ışıltı (bloom) + hafif canlılık.
        void Bloom(string name, double k0)
        {
            RunOp(name, (src, W, H) =>
            {
                int r = Math.Max(2, Math.Max(W, H) / 70);
                var bl = BlurPremult(src, W, H, r, 3);
                var dst = (byte[])src.Clone();
                double sat = 1 + 0.15 * k0;
                Parallel.For(0, H, y =>
                {
                    var o = new double[3];
                    for (int x = 0; x < W; x++)
                    {
                        int k = (y * W + x) * 4;
                        if (src[k + 3] == 0) continue;
                        float a = bl[k + 3];
                        for (int c = 0; c < 3; c++)
                        {
                            double s = src[k + c] / 255.0;
                            double b = a > 1e-4f ? bl[k + c] / a / 255.0 : s;
                            double glow = Math.Max(0, (b - 0.35) / 0.65);
                            o[c] = 1 - (1 - s) * (1 - glow * k0);
                        }
                        double l = 0.114 * o[0] + 0.587 * o[1] + 0.299 * o[2];
                        for (int c = 0; c < 3; c++) dst[k + c] = ClampB((l + (o[c] - l) * sat) * 255.0);
                    }
                });
                return dst;
            });
        }

        // Arka ışığı: karanlık bölgeleri parlak bölgelere dokunmadan aydınlatır.
        void Backlight(string name, double k0)
        {
            RunOp(name, (src, W, H) =>
            {
                var lut = new byte[256][];
                for (int l = 0; l < 256; l++)
                {
                    double sh = 1 - l / 255.0; sh *= sh;
                    double e = 1 - 0.6 * k0 * sh;
                    lut[l] = new byte[256];
                    for (int v = 0; v < 256; v++) lut[l][v] = ClampB(Math.Pow(v / 255.0, e) * 255.0);
                }
                var dst = (byte[])src.Clone();
                Parallel.For(0, W * H, i =>
                {
                    int k = i * 4;
                    if (src[k + 3] == 0) return;
                    int l = (int)(0.299 * src[k + 2] + 0.587 * src[k + 1] + 0.114 * src[k]);
                    var t = lut[l];
                    dst[k] = t[src[k]]; dst[k + 1] = t[src[k + 1]]; dst[k + 2] = t[src[k + 2]];
                });
                return dst;
            });
        }

        // =====================================================================
        //  Filtreler
        // =====================================================================
        static byte[] FxLut(byte[] src, Func<int, int> f)
        {
            var lut = new byte[256];
            for (int v = 0; v < 256; v++) lut[v] = ClampB(f(v));
            var dst = (byte[])src.Clone();
            Parallel.For(0, src.Length / 4, i =>
            {
                int k = i * 4;
                if (src[k + 3] == 0) return;
                dst[k] = lut[src[k]]; dst[k + 1] = lut[src[k + 1]]; dst[k + 2] = lut[src[k + 2]];
            });
            return dst;
        }

        static byte[] FxGray(byte[] src, int W, int H)
        {
            var dst = (byte[])src.Clone();
            Parallel.For(0, W * H, i =>
            {
                int k = i * 4;
                if (src[k + 3] == 0) return;
                byte l = ClampB(0.299 * src[k + 2] + 0.587 * src[k + 1] + 0.114 * src[k]);
                dst[k] = dst[k + 1] = dst[k + 2] = l;
            });
            return dst;
        }

        static byte[] FxSepia(byte[] src, int W, int H)
        {
            var dst = (byte[])src.Clone();
            Parallel.For(0, W * H, i =>
            {
                int k = i * 4;
                if (src[k + 3] == 0) return;
                double b = src[k], g = src[k + 1], r = src[k + 2];
                dst[k + 2] = ClampB(0.393 * r + 0.769 * g + 0.189 * b);
                dst[k + 1] = ClampB(0.349 * r + 0.686 * g + 0.168 * b);
                dst[k] = ClampB(0.272 * r + 0.534 * g + 0.131 * b);
            });
            return dst;
        }

        static float[] Luma(byte[] src, int W, int H)
        {
            var g = new float[W * H];
            Parallel.For(0, W * H, i =>
            {
                int k = i * 4;
                g[i] = (float)(0.299 * src[k + 2] + 0.587 * src[k + 1] + 0.114 * src[k]);
            });
            return g;
        }

        static float Gs(float[] g, int W, int H, int x, int y)
        {
            x = x < 0 ? 0 : x >= W ? W - 1 : x;
            y = y < 0 ? 0 : y >= H ? H - 1 : y;
            return g[y * W + x];
        }

        static byte[] FxEmboss(byte[] src, int W, int H)
        {
            var g = Luma(src, W, H);
            var dst = (byte[])src.Clone();
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int k = (y * W + x) * 4;
                    if (src[k + 3] == 0) continue;
                    double v = 128 - 2 * Gs(g, W, H, x - 1, y - 1) - Gs(g, W, H, x, y - 1) - Gs(g, W, H, x - 1, y)
                        + Gs(g, W, H, x, y) + Gs(g, W, H, x + 1, y) + Gs(g, W, H, x, y + 1) + 2 * Gs(g, W, H, x + 1, y + 1);
                    dst[k] = dst[k + 1] = dst[k + 2] = ClampB(v);
                }
            });
            return dst;
        }

        static byte[] FxEdge(byte[] src, int W, int H)
        {
            var g = Luma(src, W, H);
            var dst = (byte[])src.Clone();
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int k = (y * W + x) * 4;
                    if (src[k + 3] == 0) continue;
                    double gx = -Gs(g, W, H, x - 1, y - 1) - 2 * Gs(g, W, H, x - 1, y) - Gs(g, W, H, x - 1, y + 1)
                        + Gs(g, W, H, x + 1, y - 1) + 2 * Gs(g, W, H, x + 1, y) + Gs(g, W, H, x + 1, y + 1);
                    double gy = -Gs(g, W, H, x - 1, y - 1) - 2 * Gs(g, W, H, x, y - 1) - Gs(g, W, H, x + 1, y - 1)
                        + Gs(g, W, H, x - 1, y + 1) + 2 * Gs(g, W, H, x, y + 1) + Gs(g, W, H, x + 1, y + 1);
                    dst[k] = dst[k + 1] = dst[k + 2] = ClampB(Math.Sqrt(gx * gx + gy * gy));
                }
            });
            return dst;
        }

        static byte[] FxSketch(byte[] src, int W, int H)
        {
            var g = Luma(src, W, H);
            var inv = new byte[src.Length];
            Parallel.For(0, W * H, i =>
            {
                int k = i * 4;
                byte v = ClampB(255 - g[i]);
                inv[k] = inv[k + 1] = inv[k + 2] = v; inv[k + 3] = 255;
            });
            var bl = BlurPremult(inv, W, H, Math.Max(2, Math.Max(W, H) / 150), 2);
            var dst = (byte[])src.Clone();
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x, k = i * 4;
                    if (src[k + 3] == 0) continue;
                    double b = bl[k + 3] > 1e-4f ? bl[k] / bl[k + 3] : 255;
                    double v = Math.Min(255, g[i] * 255.0 / Math.Max(1, 256 - b));
                    dst[k] = dst[k + 1] = dst[k + 2] = ClampB(v);
                }
            });
            return dst;
        }

        static byte[] FxNoise(byte[] src, int W, int H)
        {
            var dst = (byte[])src.Clone();
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int k = (y * W + x) * 4;
                    if (src[k + 3] == 0) continue;
                    double n = ((Hash(x, y, 3) % 1000) / 1000.0 - 0.5) * 70;
                    dst[k] = ClampB(src[k] + n); dst[k + 1] = ClampB(src[k + 1] + n); dst[k + 2] = ClampB(src[k + 2] + n);
                }
            });
            return dst;
        }

        static byte[] FxVignette(byte[] src, int W, int H)
        {
            var dst = (byte[])src.Clone();
            double cx = (W - 1) / 2.0, cy = (H - 1) / 2.0;
            Parallel.For(0, H, y =>
            {
                double dy = (y - cy) / Math.Max(1, cy);
                for (int x = 0; x < W; x++)
                {
                    int k = (y * W + x) * 4;
                    if (src[k + 3] == 0) continue;
                    double dx = (x - cx) / Math.Max(1, cx);
                    double f = Math.Max(0, 1 - 0.75 * ((dx * dx + dy * dy) / 2.0));
                    dst[k] = ClampB(src[k] * f); dst[k + 1] = ClampB(src[k + 1] * f); dst[k + 2] = ClampB(src[k + 2] * f);
                }
            });
            return dst;
        }

        static byte[] FxMosaic(byte[] src, int W, int H)
        {
            int n = Math.Max(4, Math.Max(W, H) / 80);
            var dst = (byte[])src.Clone();
            int rows = (H + n - 1) / n, cols = (W + n - 1) / n;
            Parallel.For(0, rows, by =>
            {
                for (int bx = 0; bx < cols; bx++)
                {
                    int x0 = bx * n, y0 = by * n, x1 = Math.Min(W, x0 + n), y1 = Math.Min(H, y0 + n);
                    long sb = 0, sg = 0, sr = 0; int cnt = 0;
                    for (int yy = y0; yy < y1; yy++)
                        for (int xx = x0; xx < x1; xx++)
                        {
                            int k = (yy * W + xx) * 4;
                            if (src[k + 3] == 0) continue;
                            sb += src[k]; sg += src[k + 1]; sr += src[k + 2]; cnt++;
                        }
                    if (cnt == 0) continue;
                    byte cb = (byte)(sb / cnt), cg = (byte)(sg / cnt), cr = (byte)(sr / cnt);
                    for (int yy = y0; yy < y1; yy++)
                        for (int xx = x0; xx < x1; xx++)
                        {
                            int k = (yy * W + xx) * 4;
                            if (src[k + 3] == 0) continue;
                            dst[k] = cb; dst[k + 1] = cg; dst[k + 2] = cr;
                        }
                }
            });
            return dst;
        }

        // =====================================================================
        //  Orana göre kırp
        // =====================================================================
        void CropToRatio(int a, int b)
        {
            if (!PrepOp()) return;
            double target = (double)a / b;
            int nw = w, nh = h;
            if ((double)w / h > target) nw = (int)Math.Round(h * target);
            else nh = (int)Math.Round(w / target);
            nw = Math.Max(1, Math.Min(w, nw)); nh = Math.Max(1, Math.Min(h, nh));
            if (nw == w && nh == h) { status.Text = "Görsel zaten " + a + ":" + b + " oranında."; return; }
            int x0 = (w - nw) / 2, y0 = (h - nh) / 2;
            Push();
            var n = new byte[nw * nh * 4];
            for (int y = 0; y < nh; y++)
                Buffer.BlockCopy(px, ((y0 + y) * w + x0) * 4, n, y * nw * 4, nw * 4);
            haveSrc = false; ClearFloats();
            SetImage(n, nw, nh);
            FitZoom(false);
            status.Text = $"{a}:{b} oranına kırpıldı: {w} × {h} px";
        }

        // =====================================================================
        //  Parlak, Renk
        // =====================================================================
        sealed class ColorAdj
        {
            public double Bri, Con, Sat, Hue, Temp, Gam;   // hepsi -100..100 (Hue: -180..180)
        }

        static void ApplyColorAdj(byte[] src, byte[] dst, int W, int H, ColorAdj a)
        {
            double bri = a.Bri / 100.0 * 0.5;
            double con = 1 + a.Con / 100.0;
            double sat = 1 + a.Sat / 100.0;
            double tmp = a.Temp / 100.0 * 0.15;
            double ig = 1.0 / Math.Pow(2, a.Gam / 100.0);
            bool useHue = Math.Abs(a.Hue) > 0.01, useGam = Math.Abs(a.Gam) > 0.01;
            double ang = a.Hue * Math.PI / 180.0, cs = Math.Cos(ang), sn = Math.Sin(ang);
            double m00 = .213 + cs * .787 - sn * .213, m01 = .715 - cs * .715 - sn * .715, m02 = .072 - cs * .072 + sn * .928;
            double m10 = .213 - cs * .213 + sn * .143, m11 = .715 + cs * .285 + sn * .140, m12 = .072 - cs * .072 - sn * .283;
            double m20 = .213 - cs * .213 - sn * .787, m21 = .715 - cs * .715 + sn * .715, m22 = .072 + cs * .928 + sn * .072;
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int k = (y * W + x) * 4;
                    byte al = src[k + 3];
                    if (al == 0) { dst[k] = src[k]; dst[k + 1] = src[k + 1]; dst[k + 2] = src[k + 2]; dst[k + 3] = 0; continue; }
                    double r = src[k + 2] / 255.0, g = src[k + 1] / 255.0, b = src[k] / 255.0;
                    if (tmp != 0) { r = Cl01(r + tmp); b = Cl01(b - tmp); }
                    if (useGam) { r = Math.Pow(r, ig); g = Math.Pow(g, ig); b = Math.Pow(b, ig); }
                    if (useHue)
                    {
                        double nr = m00 * r + m01 * g + m02 * b, ng = m10 * r + m11 * g + m12 * b, nb = m20 * r + m21 * g + m22 * b;
                        r = Cl01(nr); g = Cl01(ng); b = Cl01(nb);
                    }
                    double l = .299 * r + .587 * g + .114 * b;
                    r = l + (r - l) * sat; g = l + (g - l) * sat; b = l + (b - l) * sat;
                    r = (r + bri - .5) * con + .5; g = (g + bri - .5) * con + .5; b = (b + bri - .5) * con + .5;
                    dst[k] = ClampB(Cl01(b) * 255); dst[k + 1] = ClampB(Cl01(g) * 255); dst[k + 2] = ClampB(Cl01(r) * 255); dst[k + 3] = al;
                }
            });
        }

        void OpenColorAdjust()
        {
            if (!PrepOp()) return;
            var dlg = new BrightColorWindow(this, px, w, h);
            if (dlg.ShowDialog() != true) return;
            QuickAdj("Parlaklık / renk", dlg.Result);
        }

        void QuickAdj(string name, ColorAdj adj)
        {
            RunOp(name, (s, W, H) => { var d = new byte[s.Length]; ApplyColorAdj(s, d, W, H, adj); return d; });
        }

        sealed class BrightColorWindow : Window
        {
            readonly byte[] prevSrc;
            readonly int pw, ph;
            readonly Image preview;
            readonly Slider slBri, slCon, slSat, slHue, slTmp, slGam;
            readonly CheckBox cbPrev;
            bool ready;

            public ColorAdj Result
            {
                get
                {
                    return new ColorAdj { Bri = slBri.Value, Con = slCon.Value, Sat = slSat.Value, Hue = slHue.Value, Temp = slTmp.Value, Gam = slGam.Value };
                }
            }

            public BrightColorWindow(Window owner, byte[] src, int sw, int sh)
            {
                Owner = owner;
                Title = "Parlaklık ve Renk";
                Width = 920; Height = 640; MinWidth = 740; MinHeight = 580;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
                ShowInTaskbar = false;
                Background = new SolidColorBrush(DlgBg);
                Foreground = Brushes.White;

                var pv = Downscale(src, sw, sh, 640);
                prevSrc = pv.p; pw = pv.w; ph = pv.h;

                var root = new Grid { Margin = new Thickness(16) };
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });

                preview = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(10) };
                RenderOptions.SetBitmapScalingMode(preview, BitmapScalingMode.HighQuality);
                root.Children.Add(new Border
                {
                    Background = CheckerBrush(),
                    CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(0, 0, 16, 0),
                    ClipToBounds = true,
                    Child = preview
                });

                var right = new StackPanel();
                Grid.SetColumn(right, 1);
                right.Children.Add(DlgLabel("PARLAKLIK VE RENK"));
                Action ch = () => { if (ready) UpdatePreview(); };
                slBri = AddSliderRow(right, owner, "Parlaklık", -100, 100, 0, ch);
                slCon = AddSliderRow(right, owner, "Kontrast", -100, 100, 0, ch);
                slSat = AddSliderRow(right, owner, "Doygunluk", -100, 100, 0, ch);
                slHue = AddSliderRow(right, owner, "Ton (renk çarkı)", -180, 180, 0, ch);
                slTmp = AddSliderRow(right, owner, "Sıcaklık (soğuk ↔ sıcak)", -100, 100, 0, ch);
                slGam = AddSliderRow(right, owner, "Gama (orta tonlar)", -100, 100, 0, ch);

                cbPrev = MkCheck(owner, "Önizleme", true);
                cbPrev.Click += (s, e) => UpdatePreview();
                right.Children.Add(cbPrev);

                var reset = MkBtn("Sıfırla"); reset.HorizontalAlignment = HorizontalAlignment.Left; reset.Margin = new Thickness(0, 16, 0, 0);
                reset.Click += (s, e) =>
                {
                    ready = false;
                    slBri.Value = slCon.Value = slSat.Value = slHue.Value = slTmp.Value = slGam.Value = 0;
                    ready = true; UpdatePreview();
                };
                right.Children.Add(reset);

                var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 26, 0, 0) };
                var cancel = MkBtn("İptal"); cancel.MinWidth = 90; cancel.IsCancel = true;
                var ok = MkBtn("Uygula", true); ok.MinWidth = 100; ok.IsDefault = true;
                ok.Click += (s, e) => DialogResult = true;
                buttons.Children.Add(cancel); buttons.Children.Add(ok);
                right.Children.Add(buttons);

                root.Children.Add(right);
                Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
                ready = true;
                UpdatePreview();
            }

            void UpdatePreview()
            {
                byte[] shown = prevSrc;
                if (cbPrev.IsChecked == true)
                {
                    shown = new byte[prevSrc.Length];
                    ApplyColorAdj(prevSrc, shown, pw, ph, Result);
                }
                var bs = BitmapSource.Create(pw, ph, 96, 96, PixelFormats.Bgra32, null, shown, pw * 4);
                bs.Freeze();
                preview.Source = bs;
            }
        }

        // =====================================================================
        //  Çerçeve / Marj / Çerçeve çizgisi / Daire
        // =====================================================================
        static double Sdf(double x, double y, double hw, double hh, double rad, bool ellipse)
        {
            if (ellipse)
            {
                double a = Math.Max(0.5, hw), b = Math.Max(0.5, hh);
                double k = Math.Sqrt((x * x) / (a * a) + (y * y) / (b * b));
                return (k - 1) * Math.Min(a, b);
            }
            double qx = Math.Abs(x) - (hw - rad), qy = Math.Abs(y) - (hh - rad);
            double ox = Math.Max(qx, 0), oy = Math.Max(qy, 0);
            return Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0) - rad;
        }

        // Düzen:  [marj m][çizgi L][fotoğraf]  — köşeler yumuşak kenarlı (anti-alias).
        static (byte[] p, int w, int h) RenderFrame(byte[] src, int sw, int sh, int m, int L, double radius,
            bool ellipse, Color mc, bool marginTransparent, Color lc)
        {
            int off = m + L;
            int nw = sw + 2 * off, nh = sh + 2 * off;
            var dst = new byte[checked(nw * nh * 4)];
            double hw = sw / 2.0, hh = sh / 2.0, cx = nw / 2.0, cy = nh / 2.0;
            double R = ellipse ? 0 : Math.Max(0, Math.Min(radius, Math.Min(hw, hh)));
            double ma = marginTransparent ? 0 : 1;
            double mr = mc.R / 255.0, mg = mc.G / 255.0, mb = mc.B / 255.0;
            double lr = lc.R / 255.0, lg = lc.G / 255.0, lb = lc.B / 255.0;
            Parallel.For(0, nh, y =>
            {
                for (int x = 0; x < nw; x++)
                {
                    double dx = x + 0.5 - cx, dy = y + 0.5 - cy;
                    double covP = Cl01(0.5 - Sdf(dx, dy, hw, hh, R, ellipse));
                    double a = ma, r = mr * ma, g = mg * ma, b = mb * ma;
                    if (L > 0)
                    {
                        double covL = Cl01(0.5 - Sdf(dx, dy, hw + L, hh + L, R + L, ellipse));
                        if (covL > 0)
                        {
                            r = lr * covL + r * (1 - covL); g = lg * covL + g * (1 - covL); b = lb * covL + b * (1 - covL);
                            a = covL + a * (1 - covL);
                        }
                    }
                    if (covP > 0)
                    {
                        int sx = Math.Max(0, Math.Min(sw - 1, x - off)), sy = Math.Max(0, Math.Min(sh - 1, y - off));
                        int k = (sy * sw + sx) * 4;
                        double sa = src[k + 3] / 255.0 * covP;
                        if (sa > 0)
                        {
                            r = src[k + 2] / 255.0 * sa + r * (1 - sa);
                            g = src[k + 1] / 255.0 * sa + g * (1 - sa);
                            b = src[k] / 255.0 * sa + b * (1 - sa);
                            a = sa + a * (1 - sa);
                        }
                    }
                    int o = (y * nw + x) * 4;
                    if (a > 1e-6)
                    {
                        dst[o] = ClampB(b / a * 255); dst[o + 1] = ClampB(g / a * 255); dst[o + 2] = ClampB(r / a * 255); dst[o + 3] = ClampB(a * 255);
                    }
                }
            });
            return (dst, nw, nh);
        }

        void OpenFrame(int startPreset)
        {
            if (!PrepOp()) return;
            var dlg = new FrameWindow(this, px, w, h, startPreset);
            if (dlg.ShowDialog() != true) return;
            ApplyFrame(dlg.M, dlg.L, dlg.RadiusPx, dlg.Circle, dlg.MarginColor, dlg.MarginTransparent, dlg.LineColor, "Çerçeve");
        }

        void CircleCrop()
        {
            if (!PrepOp()) return;
            ApplyFrame(0, 0, 0, true, Colors.Black, true, Colors.White, "Daire kırpma");
        }

        void ApplyFrame(int m, int l, double radius, bool circle, Color mc, bool mt, Color lc, string name)
        {
            long nw = (long)w + 2L * (m + l), nh = (long)h + 2L * (m + l);
            if (nw > 16000 || nh > 16000)
            {
                MessageBox.Show("Sonuç görsel çok büyük olurdu (en fazla 16000 piksel).", name, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            Push();
            var r = RenderFrame(px, w, h, m, l, radius, circle, mc, mt, lc);
            haveSrc = false; ClearFloats();
            SetImage(r.p, r.w, r.h);
            FitZoom(false);
            status.Text = name + " uygulandı: " + w + " × " + h + " px";
        }

        sealed class FrameWindow : Window
        {
            // ad, marj %, çizgi %, köşe %, daire, marj rengi, çizgi rengi, şeffaf marj
            static readonly (string Name, double M, double L, double R, bool Circle, Color MC, Color LC, bool T)[] Presets =
            {
                ("Çerçeve yok", 0, 0, 0, false, Colors.White, Colors.White, false),
                ("Beyaz çerçeve", 4, 0, 0, false, Colors.White, Colors.White, false),
                ("Siyah çerçeve", 4, 0, 0, false, Colors.Black, Colors.White, false),
                ("İnce çizgi", 0, 1.2, 0, false, Colors.White, Colors.White, false),
                ("Yuvarlak köşe", 0, 0, 14, false, Colors.White, Colors.White, true),
                ("Daire / elips", 0, 0, 0, true, Colors.White, Colors.White, true),
                ("Altın çerçeve", 3, 1.2, 0, false, Color.FromRgb(20, 20, 20), Color.FromRgb(212, 175, 55), false),
                ("Kart", 5, 0, 4, false, Colors.White, Colors.White, false)
            };

            readonly byte[] prevSrc;
            readonly int sw, sh, pw, ph, baseSide;
            readonly Image preview;
            readonly TextBlock info;
            readonly Slider slM, slL, slR;
            readonly CheckBox cbTransp;
            readonly Border swM, swL;
            Color mColor = Colors.White, lColor = Colors.White;
            bool circle, ready;

            public int M { get { return (int)Math.Round(slM.Value); } }
            public int L { get { return (int)Math.Round(slL.Value); } }
            public double RadiusPx { get { return slR.Value / 100.0 * Math.Min(sw, sh) / 2.0; } }
            public bool Circle { get { return circle; } }
            public Color MarginColor { get { return mColor; } }
            public bool MarginTransparent { get { return cbTransp.IsChecked == true; } }
            public Color LineColor { get { return lColor; } }

            public FrameWindow(Window owner, byte[] src, int srcW, int srcH, int startPreset)
            {
                Owner = owner;
                Title = "Çerçeve";
                Width = 960; Height = 680; MinWidth = 780; MinHeight = 600;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
                ShowInTaskbar = false;
                Background = new SolidColorBrush(DlgBg);
                Foreground = Brushes.White;

                sw = srcW; sh = srcH; baseSide = Math.Min(srcW, srcH);
                var pv = Downscale(src, srcW, srcH, 560);
                prevSrc = pv.p; pw = pv.w; ph = pv.h;

                var root = new Grid { Margin = new Thickness(16) };
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });

                preview = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(14) };
                RenderOptions.SetBitmapScalingMode(preview, BitmapScalingMode.HighQuality);
                root.Children.Add(new Border
                {
                    Background = CheckerBrush(),
                    CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(0, 0, 16, 0),
                    ClipToBounds = true,
                    Child = preview
                });

                var right = new StackPanel();
                Grid.SetColumn(right, 1);

                right.Children.Add(DlgLabel("HAZIR ÇERÇEVE"));
                var chips = new WrapPanel { Margin = new Thickness(-3, 0, 0, 0) };
                for (int i = 0; i < Presets.Length; i++)
                {
                    int idx = i;
                    var b = MkBtn(Presets[i].Name); b.Padding = new Thickness(10, 5, 10, 5); b.FontSize = 12;
                    b.Click += (s, e) => ApplyPreset(idx);
                    chips.Children.Add(b);
                }
                right.Children.Add(chips);

                right.Children.Add(DlgLabel("MARJ", 14));
                int mMax = Math.Max(20, baseSide / 3), lMax = Math.Max(10, baseSide / 8);
                slM = AddSliderRow(right, owner, "Marj (piksel)", 0, mMax, 0, () => { if (ready) Update(); });
                swM = new Border
                {
                    Width = 28,
                    Height = 28,
                    CornerRadius = new CornerRadius(6),
                    Background = new SolidColorBrush(mColor),
                    BorderBrush = Br(136, 136, 136),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    ToolTip = "Marj rengi",
                    Margin = new Thickness(0, 0, 10, 0)
                };
                swM.MouseLeftButtonDown += (s, e) =>
                {
                    var r = ColorPickerWindow.Pick(this, mColor);
                    if (r.HasValue) { mColor = Color.FromRgb(r.Value.R, r.Value.G, r.Value.B); swM.Background = new SolidColorBrush(mColor); cbTransp.IsChecked = false; Update(); }
                };
                cbTransp = MkCheck(owner, "Şeffaf marj", false);
                cbTransp.Margin = new Thickness(0);
                cbTransp.VerticalAlignment = VerticalAlignment.Center;
                cbTransp.Click += (s, e) => Update();
                var mRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
                mRow.Children.Add(swM); mRow.Children.Add(cbTransp);
                right.Children.Add(mRow);

                right.Children.Add(DlgLabel("ÇERÇEVE ÇİZGİSİ", 14));
                slL = AddSliderRow(right, owner, "Çizgi kalınlığı (piksel)", 0, lMax, 0, () => { if (ready) Update(); });
                swL = new Border
                {
                    Width = 28,
                    Height = 28,
                    CornerRadius = new CornerRadius(6),
                    Background = new SolidColorBrush(lColor),
                    BorderBrush = Br(136, 136, 136),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    ToolTip = "Çizgi rengi",
                    Margin = new Thickness(0, 8, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                swL.MouseLeftButtonDown += (s, e) =>
                {
                    var r = ColorPickerWindow.Pick(this, lColor);
                    if (r.HasValue) { lColor = Color.FromRgb(r.Value.R, r.Value.G, r.Value.B); swL.Background = new SolidColorBrush(lColor); Update(); }
                };
                right.Children.Add(swL);

                right.Children.Add(DlgLabel("KÖŞE", 14));
                slR = AddSliderRow(right, owner, "Köşe yuvarlama (%)", 0, 100, 0, () => { if (ready) { circle = false; Update(); } });
                var daire = MkBtn("Daire / elips yap"); daire.HorizontalAlignment = HorizontalAlignment.Left; daire.Margin = new Thickness(0, 8, 0, 0);
                daire.Click += (s, e) => { circle = true; Update(); };
                right.Children.Add(daire);

                info = new TextBlock { Foreground = Br(142, 142, 147), Margin = new Thickness(0, 16, 0, 0) };
                right.Children.Add(info);

                var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
                var cancel = MkBtn("İptal"); cancel.MinWidth = 90; cancel.IsCancel = true;
                var ok = MkBtn("Uygula", true); ok.MinWidth = 100; ok.IsDefault = true;
                ok.Click += (s, e) => DialogResult = true;
                buttons.Children.Add(cancel); buttons.Children.Add(ok);
                right.Children.Add(buttons);

                root.Children.Add(right);
                Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };

                ready = true;
                ApplyPreset(Math.Max(0, Math.Min(Presets.Length - 1, startPreset)));
            }

            void ApplyPreset(int i)
            {
                var p = Presets[i];
                ready = false;
                slM.Value = Math.Min(slM.Maximum, Math.Round(baseSide * p.M / 100.0));
                slL.Value = Math.Min(slL.Maximum, Math.Round(baseSide * p.L / 100.0));
                slR.Value = p.R;
                circle = p.Circle;
                mColor = p.MC; lColor = p.LC;
                swM.Background = new SolidColorBrush(mColor);
                swL.Background = new SolidColorBrush(lColor);
                cbTransp.IsChecked = p.T;
                ready = true;
                Update();
            }

            void Update()
            {
                double s = (double)pw / sw;
                int m = (int)Math.Round(M * s);
                int l = L > 0 ? Math.Max(1, (int)Math.Round(L * s)) : 0;
                var r = RenderFrame(prevSrc, pw, ph, m, l, RadiusPx * s, circle, mColor, MarginTransparent, lColor);
                var bs = BitmapSource.Create(r.w, r.h, 96, 96, PixelFormats.Bgra32, null, r.p, r.w * 4);
                bs.Freeze();
                preview.Source = bs;
                info.Text = "Sonuç: " + (sw + 2 * (M + L)) + " × " + (sh + 2 * (M + L)) + " px" + (circle ? "  •  daire/elips kırpma" : "");
            }
        }

    }
}