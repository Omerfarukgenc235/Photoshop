using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Effects;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Button = System.Windows.Controls.Button;
using Image = System.Windows.Controls.Image;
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
        class Snap
        {
            public byte[] P;
            public int W, H;
            public List<FloatSnap> Floats = new List<FloatSnap>();
        }
        class FloatSnap
        {
            public bool IsText;
            public double X, Y, Width, Height, Angle;
            public string TextValue;
            public BitmapSource Source;
            public FontFamily FontFamily;
            public double FontSize;
            public Brush Foreground;
            public FontWeight FontWeight;
            public FontStyle FontStyle;
            public TextAlignment TextAlignment;
        }
        sealed class FloatObject
        {
            public Border Root;
            public TextBlock Text;
            public Image Image;
            public bool IsText;
            public double X, Y, Width, Height, Angle;
            public string TextValue;
            public BitmapSource Source;
            public RotateTransform Rotation;
        }

        sealed class TextEditWindow : Window
        {
            public string EditedText => editor.Text;
            public FontFamily EditedFont => font.SelectedItem as FontFamily ?? new FontFamily("Segoe UI");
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

            public TextEditWindow(FloatObject item)
            {
                Title = "Metin Düzenleyici"; Width = 620; Height = 590; MinWidth = 500; MinHeight = 470;
                WindowStartupLocation = WindowStartupLocation.CenterOwner; ResizeMode = ResizeMode.CanResize;
                Background = new SolidColorBrush(Color.FromRgb(34, 35, 39)); Foreground = Brushes.White;
                var outer = new StackPanel { Margin = new Thickness(20) };
                outer.Children.Add(new TextBlock { Text = "METİN İÇERİĞİ", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(175, 185, 200)), Margin = new Thickness(0, 0, 0, 8) });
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
                outer.Children.Add(new TextBlock { Text = "YAZI BİÇİMLENDİRME", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(175, 185, 200)), Margin = new Thickness(0, 18, 0, 8) });
                var row1 = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 9) };
                font = new ComboBox
                {
                    ItemsSource = Fonts.SystemFontFamilies.OrderBy(f => f.Source).ToList(),
                    SelectedItem = item.Text?.FontFamily ?? new FontFamily("Segoe UI"),
                    IsEditable = true,
                    MinWidth = 250,
                    Margin = new Thickness(0, 0, 10, 0),
                    Padding = new Thickness(5)
                };
                DockPanel.SetDock(font, Dock.Left); row1.Children.Add(font);
                sizeBox = new TextBox
                {
                    Text = (item.Text?.FontSize ?? 48).ToString("0", CultureInfo.InvariantCulture),
                    Width = 72,
                    Padding = new Thickness(7),
                    VerticalContentAlignment = VerticalAlignment.Center,
                    ToolTip = "Punto / piksel boyutu"
                }; row1.Children.Add(sizeBox); outer.Children.Add(row1);
                var row2 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 9) };
                bold = new CheckBox { Content = "Kalın", IsChecked = item.Text?.FontWeight == FontWeights.Bold, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
                italic = new CheckBox { Content = "İtalik", IsChecked = item.Text?.FontStyle == FontStyles.Italic, VerticalAlignment = VerticalAlignment.Center };
                row2.Children.Add(bold); row2.Children.Add(italic); outer.Children.Add(row2);
                var row3 = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 16) };
                colorBox = new TextBox
                {
                    Text = item.Text?.Foreground is SolidColorBrush scb ? scb.Color.ToString() : "#FFFFFFFF",
                    Width = 125,
                    Padding = new Thickness(7),
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                DockPanel.SetDock(colorBox, Dock.Left); row3.Children.Add(colorBox);
                alignment = new ComboBox { Items = { "Sola hizala", "Ortala", "Sağa hizala" }, SelectedIndex = item.Text?.TextAlignment == TextAlignment.Center ? 1 : item.Text?.TextAlignment == TextAlignment.Right ? 2 : 0, Padding = new Thickness(5) };
                row3.Children.Add(alignment); outer.Children.Add(row3);
                outer.Children.Add(new TextBlock { Text = "Renk paleti", FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(170, 175, 185)), Margin = new Thickness(0, 0, 0, 6) });
                var palette = new WrapPanel { Margin = new Thickness(-2, 0, 0, 12) };
                string[] paletteColors = { "#FFFFFFFF", "#FF000000", "#FF1E1E1E", "#FF808080", "#FFFF3B30", "#FFFF9500", "#FFFFCC00", "#FF34C759", "#FF00C7BE", "#FF0A84FF", "#FF5E5CE6", "#FFBF5AF2", "#FFFF2D55", "#FF8E8E93", "#FFFFD6E7", "#FFB9E6FF" };
                foreach (var hex in paletteColors)
                {
                    var swatch = new Button
                    {
                        Width = 25,
                        Height = 25,
                        Padding = new Thickness(0),
                        Margin = new Thickness(3),
                        Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(95, 100, 110)),
                        BorderThickness = new Thickness(1),
                        ToolTip = hex,
                        Cursor = Cursors.Hand
                    };
                    string selectedHex = hex;
                    swatch.Click += (sender, args) => colorBox.Text = selectedHex;
                    palette.Children.Add(swatch);
                }
                outer.Children.Add(palette);
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                var cancel = new Button { Content = "İptal", Width = 90, Padding = new Thickness(8), Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
                var ok = new Button { Content = "Uygula", Width = 100, Padding = new Thickness(8), IsDefault = true, Background = new SolidColorBrush(Color.FromRgb(10, 132, 255)), Foreground = Brushes.White };
                ok.Click += (s, e) => {
                    if (string.IsNullOrWhiteSpace(EditedText)) { MessageBox.Show(this, "Metin boş olamaz.", "Yazı", MessageBoxButton.OK, MessageBoxImage.Information); return; }
                    try { ColorConverter.ConvertFromString(EditedColor); } catch { MessageBox.Show(this, "Geçerli bir renk gir. Örnek: #FFFFFFFF", "Renk", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
                    DialogResult = true;
                };
                buttons.Children.Add(cancel); buttons.Children.Add(ok); outer.Children.Add(buttons);
                Content = outer;
                editor.TextChanged += (s, e) => RaisePreview();
                sizeBox.TextChanged += (s, e) => RaisePreview();
                colorBox.TextChanged += (s, e) => RaisePreview();
                font.SelectionChanged += (s, e) => RaisePreview();
                font.LostKeyboardFocus += (s, e) => RaisePreview();
                alignment.SelectionChanged += (s, e) => RaisePreview();
                bold.Checked += (s, e) => RaisePreview(); bold.Unchecked += (s, e) => RaisePreview();
                italic.Checked += (s, e) => RaisePreview(); italic.Unchecked += (s, e) => RaisePreview();
                Loaded += (s, e) => { editor.Focus(); editor.CaretIndex = editor.Text.Length; };
            }
        }
        enum Tool { Select, Wand, Eraser, Brush, Clone, Picker, Text, Stamp, Crop }

        WriteableBitmap wb;
        byte[] px;                       // BGRA
        int w, h;
        readonly List<Snap> undo = new List<Snap>(), redo = new List<Snap>();
        byte[] originalPixels;
        int originalWidth, originalHeight;
        bool hasOriginalImage;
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

        readonly List<FloatObject> floatObjects = new List<FloatObject>();
        FloatObject selectedFloat;
        bool draggingFloat, panning, resizingFloat, rotatingFloat;
        bool suppressAngleChange, suppressStampChange;
        Point dragStart, panStart;
        double rotateStartAngle, rotateStartMouseAngle;
        double floatStartX, floatStartY, floatStartWidth, floatStartHeight, floatStartFontSize;
        Point scrollStart, panLast;
        Border rotateHandle, resizeHandle, rightResizeHandle, bottomResizeHandle, deleteHandle;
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

        Tool Cur()
        {
            if (rbSelect.IsChecked == true) return Tool.Select;
            if (rbEraser.IsChecked == true) return Tool.Eraser;
            if (rbBrush.IsChecked == true) return Tool.Brush;
            if (rbClone.IsChecked == true) return Tool.Clone;
            if (rbPicker.IsChecked == true) return Tool.Picker;
            if (rbText.IsChecked == true) return Tool.Text;
            if (rbStamp.IsChecked == true) return Tool.Stamp;
            if (rbCrop.IsChecked == true) return Tool.Crop;
            return Tool.Wand;
        }

        Color GetColor()
        {
            try
            {
                var value = ColorConverter.ConvertFromString(tbColor.Text.Trim());
                return value is Color color ? color : Colors.Black;
            }
            catch { return Colors.Black; }
        }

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
            status.Text = (string)rbSelect.Tag;
            foreach (var f in Fonts.SystemFontFamilies.OrderBy(x => x.Source)) cbFont.Items.Add(f.Source);
            cbFont.SelectedItem = "Segoe UI";
            floatLayer.IsHitTestVisible = true;
            gizmoLayer.IsHitTestVisible = true;
            if (canvasBgMode != null) canvasBgMode.SelectedIndex = 0;
            ApplyCanvasBackground("Kareli");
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
            img.Cursor = t == Tool.Select ? Cursors.Arrow :
                (t == Tool.Eraser || t == Tool.Brush || t == Tool.Clone) ? Cursors.None : Cursors.Cross;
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
            try
            {
                var (p, nw, nh) = Read(LoadBmp(dlg.FileName));
                originalPixels = (byte[])p.Clone();
                originalWidth = nw; originalHeight = nh; hasOriginalImage = true;
                undo.Clear(); redo.Clear(); haveSrc = false; ClearFloats();
                SetImage(p, nw, nh);
                UpdateHistoryButtons();
            }
            catch (Exception ex) { MessageBox.Show("Görsel açılamadı: " + ex.Message, "Dosya hatası", MessageBoxButton.OK, MessageBoxImage.Error); return; }
            FitZoom(false);
            status.Text = Path.GetFileName(dlg.FileName);
        }

        void Save_Click(object s, RoutedEventArgs e)
        {
            if (!Ready) return;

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
                // Seçilen dosya türü uzantıyı da belirlesin; örneğin JPG filtresinde
                // varsayılan .png uzantısı kalıp yanlış formatta kayıt yapılmasın.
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
            Refresh();
            ClearSel();
            info.Text = $"{w} × {h} px";
        }

        void Refresh() => wb.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0);

        // ---------- Geri al / İleri al ----------
        Snap Now()
        {
            var snap = new Snap { P = (byte[])px.Clone(), W = w, H = h };
            foreach (var item in floatObjects)
            {
                snap.Floats.Add(new FloatSnap
                {
                    IsText = item.IsText,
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
                    TextAlignment = item.Text?.TextAlignment ?? TextAlignment.Left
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
                    X = saved.X,
                    Y = saved.Y,
                    Width = saved.Width,
                    Height = saved.Height,
                    Angle = saved.Angle,
                    TextValue = saved.TextValue,
                    Source = saved.Source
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

        // Tümünü Geri Al: işlemleri tek hamlede silmek yerine normal Undo zinciriyle geri sar.
        // Böylece Ctrl+Y her seferinde bir önceki aşamayı (önce son fotoğrafı, sonra yazıyı) getirir.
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
                    double step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 10 : 1;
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
                case Key.D: Duplicate_Click(null, null); e.Handled = true; break;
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
                    // İlk sol tık kaynak; sonraki sol tık/sürükleme hedef boyamadır.
                    if (!haveSrc)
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
                Push();
                if (t == Tool.Clone) cloneBuf = undo[undo.Count - 1].P;   // kaynak: vuruş başındaki hali
                painting = true; lastPt = new Point(x, y); img.CaptureMouse();
                Paint(lastPt, lastPt); Refresh(); UpdateRings(x, y);
            }
            else if (t == Tool.Text)
            {
                // Yazı aracında tuvale tıklamak doğrudan profesyonel düzenleyiciyi açar.
                // Önce geçici nesneyi tuvale ekle; metin penceresi açıkken değişiklikler canlı görünür.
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
                // Geçici önizlemeyi kısa süreliğine çıkarıp önceki durumu geçmişe kaydet.
                floatLayer.Children.Remove(created.Root);
                floatObjects.Remove(created);
                SelectFloat(null);
                Push();
                floatObjects.Add(created);
                floatLayer.Children.Add(created.Root);
                ApplyTextDialog(created, dialog);
                SelectFloat(created);
                // Tek bir yazı eklendikten sonra araç otomatik olarak seçime dönsün.
                rbSelect.IsChecked = true;
                status.Text = "Yazı eklendi ve seçim aracına geçildi. Sürükleyerek taşıyabilir, tutamaçlarla boyutlandırabilirsin.";
            }
            else if (t == Tool.Stamp)
            {
                if (stamp == null) { status.Text = "Önce sağ panelden 'Fotoğraf Seç' ile bir fotoğraf seç."; return; }
                AddImageFloat(stamp, x, y);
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
            if ((m & ModifierKeys.Control) != 0)
            {
                SetZoom(zoom.ScaleX * (e.Delta > 0 ? 1.1 : 1 / 1.1));
                e.Handled = true;
            }
            else if (Cur() == Tool.Clone)
            {
                BrushSize(e.Delta > 0 ? 4 : -4);
                e.Handled = true;
            }
            else if ((m & ModifierKeys.Shift) != 0)
            {
                BrushSize(e.Delta > 0 ? 4 : -4);
                e.Handled = true;
            }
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
                        if (oa <= 0) continue;
                        px[i] = (byte)Math.Clamp((c.B * a + px[i] * da * (1 - a)) / oa, 0, 255);
                        px[i + 1] = (byte)Math.Clamp((c.G * a + px[i + 1] * da * (1 - a)) / oa, 0, 255);
                        px[i + 2] = (byte)Math.Clamp((c.R * a + px[i + 2] * da * (1 - a)) / oa, 0, 255);
                        px[i + 3] = (byte)Math.Clamp(oa * 255, 0, 255);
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

            try
            {
                stamp = LoadBmp(dlg.FileName);
                if (!Ready)
                {
                    MessageBox.Show("Önce üzerinde çalışacağın ana görseli aç. Ardından fotoğrafı ekleyebilirsin.",
                        "Ana görsel gerekli", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                double scale = Math.Min(1.0, Math.Min((w * 0.65) / stamp.PixelWidth, (h * 0.65) / stamp.PixelHeight));
                SelectFloat(null); // Yeni fotoğraf eklenirken önceki nesnenin ölçeği değişmesin.
                suppressStampChange = true;
                try { slStamp.Value = Math.Max(slStamp.Minimum, Math.Min(slStamp.Maximum, scale * 100)); }
                finally { suppressStampChange = false; }
                AddImageFloat(stamp, w / 2.0, h / 2.0);
                rbSelect.IsChecked = true;
                img.Cursor = Cursors.Arrow;
                status.Text = "Fotoğraf eklendi ve seçildi. Sürükle: taşı • köşe: boyutlandır • üstteki simge: döndür.";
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

        // ---------- Serbest nesneler (metin / fotoğraf) ----------
        FloatObject AddTextFloat(string value, double x, double y)
        {
            var item = new FloatObject
            {
                IsText = true,
                TextValue = value,
                X = x,
                Y = y,
                Width = 80,
                Height = slFont.Value * 1.8,
                Angle = slAngle.Value
            };
            item.Text = new TextBlock
            {
                Text = value,
                Foreground = new SolidColorBrush(GetColor()),
                FontFamily = new System.Windows.Media.FontFamily(cbFont.SelectedItem as string ?? "Segoe UI"),
                FontSize = slFont.Value,
                FontWeight = tgBold.IsChecked == true ? FontWeights.Bold : FontWeights.Normal,
                FontStyle = tgItalic.IsChecked == true ? FontStyles.Italic : FontStyles.Normal,
                TextWrapping = TextWrapping.Wrap
            };
            // İlk kutu metnin gerçek genişliğine göre oluşsun; 320 px sabit boşluk bırakma.
            item.Text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            item.Width = Math.Max(60, Math.Min(720, item.Text.DesiredSize.Width + 8));
            item.Height = Math.Max(slFont.Value * 1.35, item.Text.DesiredSize.Height + 8);
            item.Root = CreateFloatRoot(item, item.Text);
            floatObjects.Add(item); floatLayer.Children.Add(item.Root); SelectFloat(item);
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
                Angle = slAngle.Value
            };
            item.Image = new Image { Source = source, Stretch = Stretch.Fill, SnapsToDevicePixels = true };
            item.Root = CreateFloatRoot(item, item.Image);
            floatLayer.Children.Add(item.Root);
            Canvas.SetLeft(item.Root, item.X); Canvas.SetTop(item.Root, item.Y);
            floatObjects.Add(item); SelectFloat(item); LayoutFloat(item);
            status.Text = "Fotoğraf eklendi. Sürükleyerek taşı; ölçek ve açı ayarlarını sağ panelden değiştir; Enter ile uygula.";
        }

        Border CreateFloatRoot(FloatObject item, UIElement content)
        {
            var root = new Border
            {
                Width = item.Width,
                Height = item.Height,
                Child = content,
                BorderBrush = new SolidColorBrush(Color.FromArgb(190, 10, 132, 255)),
                BorderThickness = new Thickness(1),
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

            // Transform nesnesini her mouse hareketinde yeniden üretme; yalnızca değerini güncelle.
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
            if (item == selectedFloat) PositionGizmos();
        }

        void SelectFloat(FloatObject item)
        {
            if (selectedFloat != null && selectedFloat.Root != null)
                selectedFloat.Root.BorderThickness = new Thickness(0);

            selectedFloat = item;
            if (selectedFloat != null)
            {
                selectedFloat.Root.BorderThickness = new Thickness(1.5);
                slAngle.Value = (selectedFloat.Angle % 360 + 360) % 360;
                if (!selectedFloat.IsText && selectedFloat.Source != null)
                {
                    // Seçim değişirken slider yalnızca mevcut Width değerini gösterir.
                    // ValueChanged olayı bu sırada nesnenin Height değerine dokunmamalı.
                    suppressStampChange = true;
                    try
                    {
                        slStamp.Value = Math.Max(slStamp.Minimum, Math.Min(slStamp.Maximum,
                            selectedFloat.Width / selectedFloat.Source.PixelWidth * 100));
                    }
                    finally { suppressStampChange = false; }
                }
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
            if (gizmoLayer == null) return;
            if (selectedFloat == null)
            {
                gizmoLayer.Children.Clear();
                rotateHandle = resizeHandle = rightResizeHandle = bottomResizeHandle = deleteHandle = null;
                return;
            }

            if (rotateHandle == null || resizeHandle == null || rightResizeHandle == null || bottomResizeHandle == null || deleteHandle == null)
            {
                gizmoLayer.Children.Clear();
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

        void PositionGizmos()
        {
            if (selectedFloat == null || rotateHandle == null || resizeHandle == null) return;
            double cx = selectedFloat.X + selectedFloat.Width / 2;
            Canvas.SetLeft(rotateHandle, cx - 14);
            Canvas.SetTop(rotateHandle, selectedFloat.Y - 42);
            Canvas.SetLeft(deleteHandle, selectedFloat.X + selectedFloat.Width - 11);
            Canvas.SetTop(deleteHandle, selectedFloat.Y - 11);
            Canvas.SetLeft(rightResizeHandle, selectedFloat.X + selectedFloat.Width - 10);
            Canvas.SetTop(rightResizeHandle, selectedFloat.Y + selectedFloat.Height / 2 - 10);
            Panel.SetZIndex(rightResizeHandle, 100);
            Panel.SetZIndex(resizeHandle, 99);
            Panel.SetZIndex(bottomResizeHandle, 98);
            Canvas.SetLeft(bottomResizeHandle, selectedFloat.X + selectedFloat.Width / 2 - 7);
            Canvas.SetTop(bottomResizeHandle, selectedFloat.Y + selectedFloat.Height - 7);
            Canvas.SetLeft(resizeHandle, selectedFloat.X + selectedFloat.Width - 7);
            Canvas.SetTop(resizeHandle, selectedFloat.Y + selectedFloat.Height - 7);
            // Metinde yalnızca sağ-alt tutamaç fontu ölçekler. Görselde kenarlar bağımsız,
            // sağ-alt köşe ise en-boy oranını koruyarak boyutlandırır.
            resizeHandle.Tag = selectedFloat.IsText ? "TEXTSCALE" : "RESIZE";
            resizeHandle.Visibility = Visibility.Visible;
            bottomResizeHandle.Visibility = selectedFloat.IsText ? Visibility.Collapsed : Visibility.Visible;
            rightResizeHandle.Visibility = selectedFloat.IsText ? Visibility.Collapsed : Visibility.Visible;
        }

        void Float_Down(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;

            // Tutamaçta tıklanınca sender'ın Tag değerini esas al. Böylece olayın
            // görsel ağaçta kök nesneye yükselip normal taşıma gibi algılanmasını önle.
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

        void EditTextFloat(FloatObject item)
        {
            if (item == null || !item.IsText || item.Text == null) return;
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
            // Önce satırların doğal genişliğini ölç, ardından gerektiğinde tuval için sınırla.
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
            var p = e.GetPosition(floatLayer);
            if (draggingFloat)
            {
                selectedFloat.X = floatStartX + p.X - dragStart.X;
                selectedFloat.Y = floatStartY + p.Y - dragStart.Y;
            }
            else if (resizingFloat)
            {
                double width = floatStartWidth;
                double height = floatStartHeight;
                if (activeResizeHandle == "TEXTSCALE" && selectedFloat.IsText && selectedFloat.Text != null)
                {
                    // Sağ-alt köşe metnin kutusunu değil, fontu ve kutuyu birlikte ölçekler.
                    double dx = p.X - dragStart.X;
                    double dy = p.Y - dragStart.Y;
                    double baseSize = Math.Max(40, Math.Max(floatStartWidth, floatStartHeight));
                    double factor = Math.Max(0.15, 1.0 + (dx + dy) / (2.0 * baseSize));
                    double newSize = Math.Max(8, Math.Min(400, floatStartFontSize * factor));
                    factor = newSize / Math.Max(1, floatStartFontSize);
                    selectedFloat.Text.FontSize = newSize;
                    width = Math.Max(40, floatStartWidth * factor);
                    height = Math.Max(25, floatStartHeight * factor);
                }
                else if (activeResizeHandle == "RIGHT")
                {
                    width = Math.Max(40, floatStartWidth + p.X - dragStart.X);
                    if (selectedFloat.Source != null)
                    {
                        // Sağ-orta tutamaç yalnızca Width değiştirir. Height hem modelde
                        // hem de WPF Image/Border üzerinde başlangıç değerinde sabit kalır.
                        height = floatStartHeight;
                    }
                    else if (selectedFloat.Text != null)
                    {
                        selectedFloat.Text.Width = width;
                        selectedFloat.Text.Height = double.NaN;
                        selectedFloat.Text.Measure(new Size(width, double.PositiveInfinity));
                        height = Math.Max(selectedFloat.Text.FontSize * 1.35, selectedFloat.Text.DesiredSize.Height + 8);
                    }
                }
                else if (activeResizeHandle == "BOTTOM")
                {
                    height = Math.Max(30, floatStartHeight + p.Y - dragStart.Y);
                    width = floatStartWidth; // alt tutamak yalnızca Height değiştirir
                }
                else
                {
                    width = Math.Max(20, floatStartWidth + p.X - dragStart.X);
                    height = Math.Max(20, floatStartHeight + p.Y - dragStart.Y);
                    if (selectedFloat.Source != null)
                    {
                        double ratio = floatStartWidth / Math.Max(1, floatStartHeight);
                        if (Math.Abs(p.X - dragStart.X) >= Math.Abs(p.Y - dragStart.Y)) height = width / ratio;
                        else width = height * ratio;
                    }
                }
                selectedFloat.Width = width;
                selectedFloat.Height = height;
                if (activeResizeHandle == "RIGHT" && selectedFloat.Source != null)
                {
                    // Yatay tutamaçta otomatik en-boy oranı/ölçekleme kesinlikle yok.
                    selectedFloat.Height = floatStartHeight;
                    if (selectedFloat.Image != null) selectedFloat.Image.Height = floatStartHeight;
                    if (selectedFloat.Root != null) selectedFloat.Root.Height = floatStartHeight;
                }
            }
            else if (rotatingFloat)
            {
                var center = new Point(selectedFloat.X + selectedFloat.Width / 2, selectedFloat.Y + selectedFloat.Height / 2);
                double angle = Math.Atan2(p.Y - center.Y, p.X - center.X) * 180 / Math.PI;
                selectedFloat.Angle = rotateStartAngle + angle - rotateStartMouseAngle;
                if (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift))
                    selectedFloat.Angle = Math.Round(selectedFloat.Angle / 15.0) * 15.0;
                suppressAngleChange = true;
                slAngle.Value = (selectedFloat.Angle % 360 + 360) % 360;
                suppressAngleChange = false;
            }
            LayoutFloat(selectedFloat);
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
                    if (item.IsText)
                    {
                        var family = new System.Windows.Media.FontFamily(cbFont.SelectedItem as string ?? "Segoe UI");
                        var weight = tgBold.IsChecked == true ? FontWeights.Bold : FontWeights.Normal;
                        var style = tgItalic.IsChecked == true ? FontStyles.Italic : FontStyles.Normal;
                        var ft = new FormattedText(item.TextValue ?? "", CultureInfo.CurrentUICulture,
                            FlowDirection.LeftToRight, new Typeface(family, style, weight, FontStretches.Normal),
                            slFont.Value, new SolidColorBrush(GetColor()), VisualTreeHelper.GetDpi(this).PixelsPerDip);
                        dc.DrawText(ft, new Point(item.X, item.Y));
                    }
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
            if (gizmoLayer != null) gizmoLayer.Children.Clear();
            rotateHandle = resizeHandle = null;
        }

        void Duplicate_Click(object sender, RoutedEventArgs e)
        {
            if (selectedFloat == null) { status.Text = "Önce bir yazı veya fotoğraf seç."; return; }
            var old = selectedFloat;
            if (old.IsText)
            {
                Push();
                AddTextFloat(old.TextValue, old.X + 20, old.Y + 20);
                var copy = selectedFloat;
                copy.Width = old.Width; copy.Height = old.Height; copy.Angle = old.Angle;
                LayoutFloat(copy);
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

        void TextStyle_Click(object sender, RoutedEventArgs e)
        {
            if (selectedFloat == null || !selectedFloat.IsText) return;
            LayoutFloat(selectedFloat);
        }

        void Font_SelChanged(object sender, SelectionChangedEventArgs e)
        {
            if (selectedFloat?.IsText == true) LayoutFloat(selectedFloat);
        }

        void Font_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (selectedFloat?.IsText == true)
            {
                selectedFloat.Height = Math.Max(20, slFont.Value * 1.8);
                LayoutFloat(selectedFloat);
            }
        }

        void Stamp_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            // Slider kullanıcı tarafından oynatıldığında iki boyutu birlikte ölçekler.
            // Kod içinden seçim senkronizasyonu yapılırken nesnenin ölçülerini değiştirme.
            if (suppressStampChange || selectedFloat == null || selectedFloat.IsText || selectedFloat.Source == null) return;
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

        // Kaydırma: orta tuş veya boşluk + sol tuş
        void Scroller_Down(object sender, MouseButtonEventArgs e)
        {
            bool space = Keyboard.IsKeyDown(Key.Space);
            if (e.ChangedButton != MouseButton.Middle && !(space && e.ChangedButton == MouseButton.Left)) return;
            panning = true;
            panLast = e.GetPosition(scroller);
            scroller.Cursor = Cursors.SizeAll;
            scroller.CaptureMouse();
            // Space + sol tık, alttaki resim aracına da ulaşmasın.
            e.Handled = true;
        }

        void Scroller_Move(object sender, MouseEventArgs e)
        {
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
            if (!panning) return;
            panning = false;
            scroller.Cursor = Cursors.Arrow;
            scroller.ReleaseMouseCapture();
            e.Handled = true;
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