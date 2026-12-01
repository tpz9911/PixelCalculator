using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Navigation;
using System.Windows.Threading;

namespace PixelCalculator
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private const int MaxDimensionDigits = 7;
        private const int MaxMegapixelsLength = 15;

        public MainWindow()
        {
            InitializeComponent();
            DataContext = new MainWindowViewModel();
        }

        protected override void OnClosed(EventArgs e)
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.Cleanup();
            }
            base.OnClosed(e);
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            if (e.Uri == null || (e.Uri.Scheme != Uri.UriSchemeHttp && e.Uri.Scheme != Uri.UriSchemeHttps))
            {
                return;
            }

            try
            {
                // .NET 8 中需显式设置 UseShellExecute = true 才能调用系统默认浏览器打开 URL
                Process.Start(new ProcessStartInfo
                {
                    FileName = e.Uri.AbsoluteUri,
                    UseShellExecute = true
                });
                e.Handled = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"打开链接失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string GetProposedText(TextBox textBox, string insertedText)
        {
            string currentText = textBox.Text ?? string.Empty;
            int selectionStart = Math.Clamp(textBox.SelectionStart, 0, currentText.Length);
            int selectionLength = Math.Clamp(textBox.SelectionLength, 0, currentText.Length - selectionStart);
            return currentText.Remove(selectionStart, selectionLength).Insert(selectionStart, insertedText);
        }

        private static bool IsValidIntegerInput(string proposedText, int maxDigits)
        {
            return proposedText.Length <= maxDigits && proposedText.All(char.IsAsciiDigit);
        }

        private static bool IsValidDecimalInput(string proposedText)
        {
            if (proposedText.Length > MaxMegapixelsLength) return false;
            if (string.IsNullOrEmpty(proposedText)) return true;

            string normalized = proposedText.Replace(',', '.');
            if (normalized == ".") return true;

            int dotCount = 0;
            foreach (char c in normalized)
            {
                if (c == '.')
                {
                    dotCount++;
                    if (dotCount > 1) return false;
                }
                else if (!char.IsAsciiDigit(c))
                {
                    return false;
                }
            }

            return double.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double val)
                   && double.IsFinite(val);
        }

        private static bool IsValidCustomRatioInput(string proposedText)
        {
            if (string.IsNullOrEmpty(proposedText) || proposedText.Length > 2 || proposedText.StartsWith('0'))
            {
                return false;
            }

            if (!proposedText.All(char.IsAsciiDigit))
            {
                return false;
            }

            return int.TryParse(proposedText, NumberStyles.None, CultureInfo.InvariantCulture, out int val)
                   && val >= 1 && val <= 99;
        }

        private void IntegerTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (sender is not TextBox textBox || string.IsNullOrEmpty(e.Text))
            {
                e.Handled = true;
                return;
            }

            string proposedText = GetProposedText(textBox, e.Text);
            e.Handled = !IsValidIntegerInput(proposedText, MaxDimensionDigits);
        }

        private void IntegerTextBox_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (sender is not TextBox textBox || !e.DataObject.GetDataPresent(DataFormats.Text))
            {
                e.CancelCommand();
                return;
            }

            string pasteText = e.DataObject.GetData(DataFormats.Text) as string;
            if (string.IsNullOrEmpty(pasteText))
            {
                e.CancelCommand();
                return;
            }

            string proposedText = GetProposedText(textBox, pasteText);
            if (!IsValidIntegerInput(proposedText, MaxDimensionDigits))
            {
                e.CancelCommand();
            }
        }

        private void DecimalTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (sender is not TextBox textBox || string.IsNullOrEmpty(e.Text))
            {
                e.Handled = true;
                return;
            }

            string proposedText = GetProposedText(textBox, e.Text);
            e.Handled = !IsValidDecimalInput(proposedText);
        }

        private void DecimalTextBox_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (sender is not TextBox textBox || !e.DataObject.GetDataPresent(DataFormats.Text))
            {
                e.CancelCommand();
                return;
            }

            string pasteText = e.DataObject.GetData(DataFormats.Text) as string;
            if (string.IsNullOrEmpty(pasteText))
            {
                e.CancelCommand();
                return;
            }

            string proposedText = GetProposedText(textBox, pasteText);
            if (!IsValidDecimalInput(proposedText))
            {
                e.CancelCommand();
            }
        }

        // 自定义比例输入框：限制最多只能输入两位大于0的整数 (1~99)
        private void CustomRatioTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (sender is not TextBox textBox || string.IsNullOrEmpty(e.Text))
            {
                e.Handled = true;
                return;
            }

            string proposedText = GetProposedText(textBox, e.Text);
            e.Handled = !IsValidCustomRatioInput(proposedText);
        }

        // 避免 RadioButton 内部拦截 MouseCapture 导致 TextBox 失焦
        private void CustomRatioTextBox_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is TextBox textBox)
            {
                if (textBox.DataContext is RatioItem ratioItem && DataContext is MainWindowViewModel vm)
                {
                    vm.SelectedRatio = ratioItem;
                }

                if (!textBox.IsFocused)
                {
                    textBox.Focus();
                    e.Handled = true;
                }
            }
        }

        private void CustomRatioTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox textBox && textBox.DataContext is RatioItem ratioItem && DataContext is MainWindowViewModel vm)
            {
                vm.SelectedRatio = ratioItem;
            }
        }

        // 拦截并过滤非法剪贴板粘贴数据
        private void CustomRatioTextBox_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (sender is not TextBox textBox || !e.DataObject.GetDataPresent(DataFormats.Text))
            {
                e.CancelCommand();
                return;
            }

            string pasteText = e.DataObject.GetData(DataFormats.Text) as string;
            if (string.IsNullOrEmpty(pasteText))
            {
                e.CancelCommand();
                return;
            }

            string proposedText = GetProposedText(textBox, pasteText);
            if (!IsValidCustomRatioInput(proposedText))
            {
                e.CancelCommand();
            }
        }

        private void ResultWidthTextBlock_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.CopyResultValue(vm.ResultWidthValue);
            }
        }

        private void ResultHeightTextBlock_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.CopyResultValue(vm.ResultHeightValue);
            }
        }
    }

    /// <summary>
    /// WPF ViewModel 数据驱动基础类
    /// </summary>
    public class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>
    /// 存储比例信息及选中状态
    /// </summary>
    public class RatioItem : ObservableObject
    {
        private string _name;
        private double _widthRatio = 1;
        private double _heightRatio = 1;
        private string _customWidthText;
        private string _customHeightText;
        private bool _isSelected;

        public bool IsCustom { get; set; }

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        public double WidthRatio
        {
            get => _widthRatio;
            set
            {
                if (!double.IsFinite(value) || value <= 0) return;
                if (Math.Abs(_widthRatio - value) > 0.0001)
                {
                    _widthRatio = value;
                    OnPropertyChanged();
                }
            }
        }

        public double HeightRatio
        {
            get => _heightRatio;
            set
            {
                if (!double.IsFinite(value) || value <= 0) return;
                if (Math.Abs(_heightRatio - value) > 0.0001)
                {
                    _heightRatio = value;
                    OnPropertyChanged();
                }
            }
        }

        public string CustomWidthText
        {
            get => _customWidthText;
            set
            {
                if (_customWidthText == value) return;
                _customWidthText = value;
                OnPropertyChanged();
                UpdateCustomRatio();
            }
        }

        public string CustomHeightText
        {
            get => _customHeightText;
            set
            {
                if (_customHeightText == value) return;
                _customHeightText = value;
                OnPropertyChanged();
                UpdateCustomRatio();
            }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                OnPropertyChanged();
                if (_isSelected)
                {
                    OnSelected?.Invoke(this);
                }
            }
        }

        public Action OnRatioChanged { get; set; }
        public Action<RatioItem> OnSelected { get; set; }

        public void SetSelectedSilent(bool isSelected)
        {
            if (_isSelected == isSelected) return;
            _isSelected = isSelected;
            OnPropertyChanged(nameof(IsSelected));
        }

        private void UpdateCustomRatio()
        {
            if (int.TryParse(_customWidthText, NumberStyles.None, CultureInfo.InvariantCulture, out int w) && w >= 1 && w <= 99 &&
                int.TryParse(_customHeightText, NumberStyles.None, CultureInfo.InvariantCulture, out int h) && h >= 1 && h <= 99)
            {
                WidthRatio = w;
                HeightRatio = h;
                OnRatioChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// 倍数对齐方式
    /// </summary>
    public enum AlignMode
    {
        Up,
        Down,
        WidthUpHeightDown,
        WidthDownHeightUp
    }

    /// <summary>
    /// 对齐方式下拉选项
    /// </summary>
    public class AlignModeOption
    {
        public AlignMode Mode { get; init; }
        public string DisplayName { get; init; }
    }

    /// <summary>
    /// 主界面的核心计算视图模型
    /// </summary>
    public class MainWindowViewModel : ObservableObject
    {
        private enum InputSource
        {
            Width,
            Height,
            Megapixels
        }

        private const int MaxDimension = 9_999_999;
        private const double PreviewMaxSize = 84.0;
        private const string DefaultCopyHintText = "点击数值可复制 (Click to Copy)";

        private bool _isAspectRatioLocked = true;
        private RatioItem _selectedRatio;
        private int? _width;
        private int? _height;
        private string _megapixelsRaw;

        private bool _isMultipleAlignEnabled;
        private int _selectedMultiple = 16;
        private AlignModeOption _selectedAlignMode;

        private string _totalPixelsDisplay = "-";
        private string _resultWidthDisplay = "-";
        private string _resultHeightDisplay = "-";
        private string _copyHintText = DefaultCopyHintText;
        private bool _isCopyFeedbackActive;
        private bool _isCopyErrorActive;
        private bool _hasResult;
        private double _previewBoxWidth = PreviewMaxSize;
        private double _previewBoxHeight = PreviewMaxSize;

        private bool _isUpdating;
        private InputSource _lastSource = InputSource.Width;
        private readonly List<InputSource> _recentInputs = new();
        private readonly DispatcherTimer _copyFeedbackTimer;

        public RatioItem OneToOneRatio { get; }
        public List<RatioItem> PairRatios { get; }
        public RatioItem CustomRatio { get; }
        public List<RatioItem> AllRatios { get; }

        public List<int> MultipleOptions { get; } = new() { 8, 16, 32, 64 };

        public List<AlignModeOption> AlignModes { get; } = new()
        {
            new AlignModeOption { Mode = AlignMode.Up, DisplayName = "向上对齐 (Up)" },
            new AlignModeOption { Mode = AlignMode.Down, DisplayName = "向下对齐 (Down)" },
            new AlignModeOption { Mode = AlignMode.WidthUpHeightDown, DisplayName = "宽度向上、高度向下 (W↑ H↓)" },
            new AlignModeOption { Mode = AlignMode.WidthDownHeightUp, DisplayName = "宽度向下、高度向上 (W↓ H↑)" }
        };

        public MainWindowViewModel()
        {
            OneToOneRatio = new RatioItem { Name = "1:1", WidthRatio = 1, HeightRatio = 1 };

            PairRatios = new List<RatioItem>
            {
                new RatioItem { Name = "16:9", WidthRatio = 16, HeightRatio = 9 },
                new RatioItem { Name = "9:16", WidthRatio = 9, HeightRatio = 16 },
                new RatioItem { Name = "4:3", WidthRatio = 4, HeightRatio = 3 },
                new RatioItem { Name = "3:4", WidthRatio = 3, HeightRatio = 4 },
                new RatioItem { Name = "3:2", WidthRatio = 3, HeightRatio = 2 },
                new RatioItem { Name = "2:3", WidthRatio = 2, HeightRatio = 3 },
                new RatioItem { Name = "5:4", WidthRatio = 5, HeightRatio = 4 },
                new RatioItem { Name = "4:5", WidthRatio = 4, HeightRatio = 5 },
                new RatioItem { Name = "16:10", WidthRatio = 16, HeightRatio = 10 },
                new RatioItem { Name = "10:16", WidthRatio = 10, HeightRatio = 16 },
                new RatioItem { Name = "21:9", WidthRatio = 21, HeightRatio = 9 },
                new RatioItem { Name = "9:21", WidthRatio = 9, HeightRatio = 21 }
            };

            CustomRatio = new RatioItem
            {
                Name = "自定义",
                IsCustom = true,
                WidthRatio = 1,
                HeightRatio = 1
            };
            CustomRatio.OnRatioChanged = () =>
            {
                if (SelectedRatio == CustomRatio && IsAspectRatioLocked)
                {
                    OnSelectedRatioChanged();
                }
            };

            AllRatios = new List<RatioItem> { OneToOneRatio };
            AllRatios.AddRange(PairRatios);
            AllRatios.Add(CustomRatio);

            foreach (var item in AllRatios)
            {
                item.OnSelected = r => SelectedRatio = r;
            }

            // 默认选中 16:9 与 向上对齐
            SelectedRatio = PairRatios[0];
            _selectedAlignMode = AlignModes[0];

            _copyFeedbackTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1.5)
            };
            _copyFeedbackTimer.Tick += (_, _) =>
            {
                _copyFeedbackTimer.Stop();
                IsCopyFeedbackActive = false;
                IsCopyErrorActive = false;
                CopyHintText = DefaultCopyHintText;
            };
        }

        public void Cleanup()
        {
            _copyFeedbackTimer.Stop();
        }

        public bool IsAspectRatioLocked
        {
            get => _isAspectRatioLocked;
            set
            {
                if (_isAspectRatioLocked == value) return;
                _isAspectRatioLocked = value;
                OnPropertyChanged();

                if (_isAspectRatioLocked)
                {
                    OnSelectedRatioChanged();
                }
                else
                {
                    OnUnlockedModeEntered();
                }
            }
        }

        public RatioItem SelectedRatio
        {
            get => _selectedRatio;
            set
            {
                if (value == null || _selectedRatio == value) return;
                _selectedRatio = value;

                foreach (var item in AllRatios)
                {
                    item.SetSelectedSilent(item == value);
                }

                OnPropertyChanged();
                if (IsAspectRatioLocked)
                {
                    OnSelectedRatioChanged();
                }
            }
        }

        public int? Width
        {
            get => _width;
            set
            {
                int? clamped = value.HasValue && value.Value > MaxDimension ? MaxDimension : value;
                if (_width == clamped) return;
                _width = clamped;
                OnPropertyChanged();

                if (!_isUpdating)
                {
                    HandleUserInput(InputSource.Width);
                }
            }
        }

        public int? Height
        {
            get => _height;
            set
            {
                int? clamped = value.HasValue && value.Value > MaxDimension ? MaxDimension : value;
                if (_height == clamped) return;
                _height = clamped;
                OnPropertyChanged();

                if (!_isUpdating)
                {
                    HandleUserInput(InputSource.Height);
                }
            }
        }

        public string MegapixelsRaw
        {
            get => _megapixelsRaw;
            set
            {
                if (_megapixelsRaw == value) return;
                _megapixelsRaw = value;
                OnPropertyChanged();

                if (!_isUpdating)
                {
                    HandleUserInput(InputSource.Megapixels);
                }
            }
        }

        public bool IsMultipleAlignEnabled
        {
            get => _isMultipleAlignEnabled;
            set
            {
                if (_isMultipleAlignEnabled == value) return;
                _isMultipleAlignEnabled = value;
                OnPropertyChanged();
                UpdateResultDisplay();
            }
        }

        public int SelectedMultiple
        {
            get => _selectedMultiple;
            set
            {
                if (_selectedMultiple == value) return;
                _selectedMultiple = value;
                OnPropertyChanged();
                UpdateResultDisplay();
            }
        }

        public AlignModeOption SelectedAlignMode
        {
            get => _selectedAlignMode;
            set
            {
                if (_selectedAlignMode == value) return;
                _selectedAlignMode = value;
                OnPropertyChanged();
                UpdateResultDisplay();
            }
        }

        public string TotalPixelsDisplay
        {
            get => _totalPixelsDisplay;
            set
            {
                if (_totalPixelsDisplay == value) return;
                _totalPixelsDisplay = value;
                OnPropertyChanged();
            }
        }

        public string ResultWidthDisplay
        {
            get => _resultWidthDisplay;
            set
            {
                if (_resultWidthDisplay == value) return;
                _resultWidthDisplay = value;
                OnPropertyChanged();
            }
        }

        public string ResultHeightDisplay
        {
            get => _resultHeightDisplay;
            set
            {
                if (_resultHeightDisplay == value) return;
                _resultHeightDisplay = value;
                OnPropertyChanged();
            }
        }

        public int? ResultWidthValue { get; private set; }
        public int? ResultHeightValue { get; private set; }

        public string CopyHintText
        {
            get => _copyHintText;
            set
            {
                if (_copyHintText == value) return;
                _copyHintText = value;
                OnPropertyChanged();
            }
        }

        public bool IsCopyFeedbackActive
        {
            get => _isCopyFeedbackActive;
            set
            {
                if (_isCopyFeedbackActive == value) return;
                _isCopyFeedbackActive = value;
                OnPropertyChanged();
            }
        }

        public bool IsCopyErrorActive
        {
            get => _isCopyErrorActive;
            set
            {
                if (_isCopyErrorActive == value) return;
                _isCopyErrorActive = value;
                OnPropertyChanged();
            }
        }

        public bool HasResult
        {
            get => _hasResult;
            set
            {
                if (_hasResult == value) return;
                _hasResult = value;
                OnPropertyChanged();
            }
        }

        public double PreviewBoxWidth
        {
            get => _previewBoxWidth;
            set
            {
                if (!double.IsFinite(value)) return;
                if (Math.Abs(_previewBoxWidth - value) > 0.01)
                {
                    _previewBoxWidth = value;
                    OnPropertyChanged();
                }
            }
        }

        public double PreviewBoxHeight
        {
            get => _previewBoxHeight;
            set
            {
                if (!double.IsFinite(value)) return;
                if (Math.Abs(_previewBoxHeight - value) > 0.01)
                {
                    _previewBoxHeight = value;
                    OnPropertyChanged();
                }
            }
        }

        public void CopyResultValue(int? value)
        {
            if (!HasResult || !value.HasValue) return;

            string text = value.Value.ToString(CultureInfo.InvariantCulture);
            _copyFeedbackTimer.Stop();

            try
            {
                Clipboard.SetText(text);
                IsCopyErrorActive = false;
                IsCopyFeedbackActive = true;
                CopyHintText = $"✓ {text}";
            }
            catch
            {
                IsCopyFeedbackActive = false;
                IsCopyErrorActive = true;
                CopyHintText = "复制失败";
            }

            _copyFeedbackTimer.Start();
        }

        private static bool TryParseMegapixels(string raw, out double mp)
        {
            mp = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            string normalized = raw.Replace(',', '.');
            return double.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out mp)
                   && double.IsFinite(mp)
                   && mp > 0;
        }

        private static int ClampDimension(double value)
        {
            if (!double.IsFinite(value) || value <= 1.0) return 1;
            if (value >= MaxDimension) return MaxDimension;
            return Math.Clamp((int)Math.Round(value), 1, MaxDimension);
        }

        private static bool HasValidRatio(RatioItem ratio)
        {
            return ratio != null
                   && double.IsFinite(ratio.WidthRatio) && ratio.WidthRatio > 0
                   && double.IsFinite(ratio.HeightRatio) && ratio.HeightRatio > 0;
        }

        private void RecordRecentInput(InputSource source)
        {
            _lastSource = source;
            _recentInputs.Remove(source);
            _recentInputs.Add(source);
            if (_recentInputs.Count > 2)
            {
                _recentInputs.RemoveAt(0);
            }
        }

        private void HandleUserInput(InputSource source)
        {
            _isUpdating = true;
            RecordRecentInput(source);
            try
            {
                if (IsAspectRatioLocked)
                {
                    switch (source)
                    {
                        case InputSource.Width:
                            CalculateFromWidthLocked();
                            break;
                        case InputSource.Height:
                            CalculateFromHeightLocked();
                            break;
                        case InputSource.Megapixels:
                            CalculateFromMegapixelsLocked();
                            break;
                    }
                }
                else
                {
                    CalculateUnlocked(source);
                }
            }
            finally
            {
                _isUpdating = false;
            }
        }

        private void OnUnlockedModeEntered()
        {
            if (_isUpdating) return;

            _isUpdating = true;
            try
            {
                if (_width.HasValue && _width.Value > 0 && _height.HasValue && _height.Value > 0)
                {
                    double mp = (double)_width.Value * _height.Value / 1_000_000.0;
                    _megapixelsRaw = mp.ToString("0.###", CultureInfo.InvariantCulture);
                    OnPropertyChanged(nameof(MegapixelsRaw));

                    _recentInputs.Clear();
                    _recentInputs.Add(InputSource.Width);
                    _recentInputs.Add(InputSource.Height);
                }

                UpdateResultDisplay();
            }
            finally
            {
                _isUpdating = false;
            }
        }

        private bool IsSourceValid(InputSource source)
        {
            return source switch
            {
                InputSource.Width => _width.HasValue && _width.Value > 0,
                InputSource.Height => _height.HasValue && _height.Value > 0,
                InputSource.Megapixels => TryParseMegapixels(_megapixelsRaw, out _),
                _ => false
            };
        }

        private void CalculateUnlocked(InputSource currentSource)
        {
            if (!IsSourceValid(currentSource))
            {
                UpdateResultDisplay();
                return;
            }

            // 寻找除当前编辑项之外的另一个有效字段，优先取最近编辑过的字段
            InputSource? partnerSource = null;
            for (int i = _recentInputs.Count - 1; i >= 0; i--)
            {
                var candidate = _recentInputs[i];
                if (candidate != currentSource && IsSourceValid(candidate))
                {
                    partnerSource = candidate;
                    break;
                }
            }

            if (partnerSource == null)
            {
                foreach (InputSource candidate in Enum.GetValues<InputSource>())
                {
                    if (candidate != currentSource && IsSourceValid(candidate))
                    {
                        partnerSource = candidate;
                        break;
                    }
                }
            }

            if (partnerSource == null)
            {
                UpdateResultDisplay();
                return;
            }

            // 根据两个已知量计算第三个量
            bool hasW = currentSource == InputSource.Width || partnerSource == InputSource.Width;
            bool hasH = currentSource == InputSource.Height || partnerSource == InputSource.Height;
            bool hasMP = currentSource == InputSource.Megapixels || partnerSource == InputSource.Megapixels;

            if (hasW && hasH && _width.HasValue && _height.HasValue)
            {
                double mp = (double)_width.Value * _height.Value / 1_000_000.0;
                _megapixelsRaw = mp.ToString("0.###", CultureInfo.InvariantCulture);
                OnPropertyChanged(nameof(MegapixelsRaw));
            }
            else if (hasW && hasMP && _width.HasValue && _width.Value > 0 && TryParseMegapixels(_megapixelsRaw, out double mpW))
            {
                int calculatedHeight = ClampDimension(mpW * 1_000_000.0 / _width.Value);
                _height = calculatedHeight;
                OnPropertyChanged(nameof(Height));
            }
            else if (hasH && hasMP && _height.HasValue && _height.Value > 0 && TryParseMegapixels(_megapixelsRaw, out double mpH))
            {
                int calculatedWidth = ClampDimension(mpH * 1_000_000.0 / _height.Value);
                _width = calculatedWidth;
                OnPropertyChanged(nameof(Width));
            }

            UpdateResultDisplay();
        }

        private void OnSelectedRatioChanged()
        {
            if (_isUpdating) return;

            _isUpdating = true;
            try
            {
                switch (_lastSource)
                {
                    case InputSource.Megapixels:
                        if (TryParseMegapixels(_megapixelsRaw, out _))
                        {
                            CalculateFromMegapixelsLocked();
                        }
                        else if (_width.HasValue)
                        {
                            CalculateFromWidthLocked();
                        }
                        break;

                    case InputSource.Height:
                        if (_height.HasValue)
                        {
                            CalculateFromHeightLocked();
                        }
                        else if (_width.HasValue)
                        {
                            CalculateFromWidthLocked();
                        }
                        break;

                    case InputSource.Width:
                    default:
                        if (_width.HasValue)
                        {
                            CalculateFromWidthLocked();
                        }
                        else if (_height.HasValue)
                        {
                            CalculateFromHeightLocked();
                        }
                        else if (TryParseMegapixels(_megapixelsRaw, out _))
                        {
                            CalculateFromMegapixelsLocked();
                        }
                        break;
                }
            }
            finally
            {
                _isUpdating = false;
            }
        }

        private void CalculateFromWidthLocked()
        {
            if (HasValidRatio(SelectedRatio) && _width.HasValue && _width.Value > 0)
            {
                int calculatedHeight = ClampDimension((double)_width.Value * SelectedRatio.HeightRatio / SelectedRatio.WidthRatio);
                _height = calculatedHeight;
                OnPropertyChanged(nameof(Height));

                double mp = (double)_width.Value * calculatedHeight / 1_000_000.0;
                _megapixelsRaw = mp.ToString("0.###", CultureInfo.InvariantCulture);
                OnPropertyChanged(nameof(MegapixelsRaw));
            }
            else if (!_width.HasValue)
            {
                _height = null;
                _megapixelsRaw = string.Empty;
                OnPropertyChanged(nameof(Height));
                OnPropertyChanged(nameof(MegapixelsRaw));
            }

            UpdateResultDisplay();
        }

        private void CalculateFromHeightLocked()
        {
            if (HasValidRatio(SelectedRatio) && _height.HasValue && _height.Value > 0)
            {
                int calculatedWidth = ClampDimension((double)_height.Value * SelectedRatio.WidthRatio / SelectedRatio.HeightRatio);
                _width = calculatedWidth;
                OnPropertyChanged(nameof(Width));

                double mp = (double)calculatedWidth * _height.Value / 1_000_000.0;
                _megapixelsRaw = mp.ToString("0.###", CultureInfo.InvariantCulture);
                OnPropertyChanged(nameof(MegapixelsRaw));
            }
            else if (!_height.HasValue)
            {
                _width = null;
                _megapixelsRaw = string.Empty;
                OnPropertyChanged(nameof(Width));
                OnPropertyChanged(nameof(MegapixelsRaw));
            }

            UpdateResultDisplay();
        }

        private void CalculateFromMegapixelsLocked()
        {
            if (string.IsNullOrWhiteSpace(_megapixelsRaw))
            {
                _width = null;
                _height = null;
                OnPropertyChanged(nameof(Width));
                OnPropertyChanged(nameof(Height));
                UpdateResultDisplay();
                return;
            }

            if (HasValidRatio(SelectedRatio) && TryParseMegapixels(_megapixelsRaw, out double mp))
            {
                double totalPixels = mp * 1_000_000.0;
                double ratio = SelectedRatio.WidthRatio / SelectedRatio.HeightRatio;

                _width = ClampDimension(Math.Sqrt(totalPixels * ratio));
                _height = ClampDimension(Math.Sqrt(totalPixels / ratio));
                OnPropertyChanged(nameof(Width));
                OnPropertyChanged(nameof(Height));
            }

            UpdateResultDisplay();
        }

        private static int AlignValue(int value, int multiple, bool alignUp)
        {
            if (multiple <= 0) return Math.Max(1, value);

            long v = Math.Max(1, value);
            long m = multiple;

            long aligned = alignUp
                ? ((v + m - 1) / m) * m
                : Math.Max(m, (v / m) * m);

            return (int)Math.Clamp(aligned, 1L, int.MaxValue);
        }

        private void UpdateResultDisplay()
        {
            if (_width.HasValue && _height.HasValue && _width.Value > 0 && _height.Value > 0)
            {
                int displayW = _width.Value;
                int displayH = _height.Value;

                if (IsMultipleAlignEnabled && SelectedMultiple > 0 && SelectedAlignMode != null)
                {
                    bool widthUp = SelectedAlignMode.Mode is AlignMode.Up or AlignMode.WidthUpHeightDown;
                    bool heightUp = SelectedAlignMode.Mode is AlignMode.Up or AlignMode.WidthDownHeightUp;

                    displayW = AlignValue(displayW, SelectedMultiple, widthUp);
                    displayH = AlignValue(displayH, SelectedMultiple, heightUp);
                }

                HasResult = true;
                ResultWidthValue = displayW;
                ResultHeightValue = displayH;
                ResultWidthDisplay = $"{displayW} px";
                ResultHeightDisplay = $"{displayH} px";

                long total = (long)displayW * displayH;
                TotalPixelsDisplay = $"总像素 (Total): {total:N0} px";

                double w = displayW;
                double h = displayH;
                if (w >= h)
                {
                    PreviewBoxWidth = PreviewMaxSize;
                    PreviewBoxHeight = Math.Max(4.0, PreviewMaxSize * (h / w));
                }
                else
                {
                    PreviewBoxHeight = PreviewMaxSize;
                    PreviewBoxWidth = Math.Max(4.0, PreviewMaxSize * (w / h));
                }
            }
            else
            {
                HasResult = false;
                ResultWidthValue = null;
                ResultHeightValue = null;
                ResultWidthDisplay = "-";
                ResultHeightDisplay = "-";
                TotalPixelsDisplay = "-";
            }
        }
    }
}