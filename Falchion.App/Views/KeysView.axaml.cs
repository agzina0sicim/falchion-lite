using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Falchion.App.ViewModels;
using Path = Avalonia.Controls.Shapes.Path;

namespace Falchion.App.Views;

public sealed partial class KeysView : UserControl
{
    private static readonly Geometry LockGeometry =
        StreamGeometry.Parse("M7 11h10a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2v-6a2 2 0 0 1 2-2z M8.5 11V8a3.5 3.5 0 1 1 7 0v3");

    private readonly Dictionary<KeyCapViewModel, Action> _styleUpdaters = [];
    private readonly List<KeyCapViewModel> _subscribedKeys = [];
    private MainViewModel? _vm;

    private IBrush _bgDefault = Brushes.Transparent;
    private IBrush _bgHover = Brushes.Transparent;
    private IBrush _bgModified = Brushes.Transparent;
    private IBrush _bgDisabled = Brushes.Transparent;
    private IBrush _bgProtected = Brushes.Transparent;
    private IBrush _bgSelected = Brushes.Transparent;

    private IBrush _borderDefault = Brushes.Transparent;
    private IBrush _borderHover = Brushes.Transparent;
    private IBrush _borderModified = Brushes.Transparent;
    private IBrush _borderDisabled = Brushes.Transparent;
    private IBrush _borderProtected = Brushes.Transparent;
    private IBrush _borderSelected = Brushes.Transparent;

    private IBrush _textPrimary = Brushes.Transparent;
    private IBrush _textMuted = Brushes.Transparent;
    private IBrush _textProtected = Brushes.Transparent;
    private IBrush _textAccent = Brushes.Transparent;
    private IBrush _textDanger = Brushes.Transparent;

    public KeysView()
    {
        InitializeComponent();
        RefreshThemeBrushes();
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        ActualThemeVariantChanged += OnActualThemeVariantChanged;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        RefreshThemeBrushes();
        RefreshAllKeyStyles();
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        RefreshThemeBrushes();
        RefreshAllKeyStyles();
    }

    private void OnUnloaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ActualThemeVariantChanged -= OnActualThemeVariantChanged;
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
        DetachKeys();
    }

    private void RefreshThemeBrushes()
    {
        _bgDefault = ResolveBrush("KeyBgBrush", "#FFFFFF");
        _bgHover = ResolveBrush("KeyHoverBgBrush", "#F1F5F9");
        _bgModified = ResolveBrush("KeyRemapBgBrush", "#E5EEFF");
        _bgDisabled = ResolveBrush("KeyDisabledBgBrush", "#FEE2E2");
        _bgProtected = ResolveBrush("KeyProtectedBgBrush", "#E2E6EC");
        _bgSelected = ResolveBrush("KeySelectedBgBrush", "#DBEAFE");

        _borderDefault = ResolveBrush("KeyBorderBrush", "#CFD6E0");
        _borderHover = ResolveBrush("KeyHoverBorderBrush", "#94A3B8");
        _borderModified = ResolveBrush("KeyRemapBorderBrush", "#2563EB");
        _borderDisabled = ResolveBrush("KeyDisabledBorderBrush", "#DC2626");
        _borderProtected = ResolveBrush("KeyProtectedBorderBrush", "#C8D0DC");
        _borderSelected = ResolveBrush("KeySelectedBorderBrush", "#1D4ED8");

        _textPrimary = ResolveBrush("KeyTextBrush", "#14171C");
        _textMuted = ResolveBrush("TextMutedBrush", "#747E8E");
        _textProtected = ResolveBrush("KeyProtectedTextBrush", "#647082");
        _textAccent = ResolveBrush("TextAccentBrush", "#1D4ED8");
        _textDanger = ResolveBrush("DangerTextBrush", "#B91C1C");
    }

    private IBrush ResolveBrush(string key, string fallbackHex)
    {
        var theme = ActualThemeVariant;
        if (this.TryFindResource(key, theme, out var res) && res is IBrush brush)
            return brush;
        if (Application.Current is not null && Application.Current.TryFindResource(key, theme, out var appRes) && appRes is IBrush appBrush)
            return appBrush;
        return new SolidColorBrush(Color.Parse(fallbackHex));
    }

    private void RefreshAllKeyStyles()
    {
        foreach (var updater in _styleUpdaters.Values)
            updater();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        DetachKeys();
        _vm = DataContext as MainViewModel;
        RefreshThemeBrushes();
        BuildKeyboard();
    }

    private void DetachKeys()
    {
        foreach (var k in _subscribedKeys)
            k.PropertyChanged -= OnKeyPropertyChanged;

        _subscribedKeys.Clear();
        _styleUpdaters.Clear();
        KeyboardCanvas.Children.Clear();
    }

    private void BuildKeyboard()
    {
        if (_vm is null)
            return;

        KeyboardCanvas.Width = KeyCapViewModel.TotalWidthUnits * KeyCapViewModel.UnitSize;
        KeyboardCanvas.Height = KeyCapViewModel.TotalHeightUnits * KeyCapViewModel.UnitSize;

        foreach (var key in _vm.Keys)
        {
            Control visual = key.IsIsoEnter ? CreateIsoEnterControl(key) : CreateStandardKeyControl(key);
            Canvas.SetLeft(visual, key.X);
            Canvas.SetTop(visual, key.Y);
            KeyboardCanvas.Children.Add(visual);

            key.PropertyChanged += OnKeyPropertyChanged;
            _subscribedKeys.Add(key);
        }
    }

    private void OnKeyPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not KeyCapViewModel key)
            return;

        if (e.PropertyName is nameof(KeyCapViewModel.IsSelected)
            or nameof(KeyCapViewModel.ShortLabel)
            or nameof(KeyCapViewModel.CurrentTargetCode)
            or nameof(KeyCapViewModel.ToolTipText))
        {
            if (_styleUpdaters.TryGetValue(key, out var updater))
                updater();
        }
    }

    private Control CreateStandardKeyControl(KeyCapViewModel key)
    {
        var label = new TextBlock
        {
            Text = key.ShortLabel,
            FontSize = key.ShortLabel.Length > 4 && key.Label != "Space" ? 10.0 : 11.5,
            FontWeight = FontWeight.Medium,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var subLabel = new TextBlock
        {
            FontSize = 8.5,
            FontWeight = FontWeight.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 4)
        };

        var grid = new Grid();
        grid.Children.Add(label);
        grid.Children.Add(subLabel);

        Path? lockIcon = null;
        if (key.IsProtected)
        {
            lockIcon = new Path
            {
                Data = LockGeometry,
                Width = 9,
                Height = 9,
                Stretch = Stretch.Uniform,
                Stroke = _textProtected,
                StrokeThickness = 1.9,
                StrokeLineCap = PenLineCap.Round,
                StrokeJoin = PenLineJoin.Round,
                Fill = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 5),
                IsHitTestVisible = false
            };
            grid.Children.Add(lockIcon);
        }

        var border = new Border
        {
            Width = key.Width,
            Height = key.Height,
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(1),
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = grid
        };

        var isHovered = false;

        void UpdateStyle()
        {
            var (bg, stroke, thickness, fg, subText, subFg) = ResolveVisualState(key, isHovered);
            border.Background = bg;
            border.BorderBrush = stroke;
            border.BorderThickness = new Thickness(thickness);
            label.Text = key.ShortLabel;
            label.FontSize = key.ShortLabel.Length > 4 && key.Label != "Space" ? 10.0 : 11.5;
            label.Foreground = fg;
            label.Margin = key.IsProtected
                ? new Thickness(0, 0, 0, 9)
                : string.IsNullOrEmpty(subText)
                    ? new Thickness(0)
                    : new Thickness(0, 0, 0, 8);
            subLabel.Text = subText;
            subLabel.Foreground = subFg;
            subLabel.IsVisible = !key.IsProtected && !string.IsNullOrEmpty(subText);
            if (lockIcon is not null)
                lockIcon.Stroke = key.IsSelected ? _textAccent : _textProtected;
            ToolTip.SetTip(border, key.ToolTipText);
        }

        border.PointerEntered += (_, _) => { isHovered = true; UpdateStyle(); };
        border.PointerExited += (_, _) => { isHovered = false; UpdateStyle(); };
        border.PointerPressed += (_, _) => _vm?.SelectKeyCommand.Execute(key);

        _styleUpdaters[key] = UpdateStyle;
        UpdateStyle();
        return border;
    }

    private Control CreateIsoEnterControl(KeyCapViewModel key)
    {
        var geometry = StreamGeometry.Parse("M 0,0 L 74,0 L 74,100 L 13,100 L 13,48 L 0,48 Z");
        var path = new Path
        {
            Data = geometry,
            StrokeJoin = PenLineJoin.Round,
            StrokeLineCap = PenLineCap.Round
        };

        var label = new TextBlock
        {
            Text = "↵",
            TextAlignment = TextAlignment.Center,
            FontSize = 15,
            FontWeight = FontWeight.Medium,
            Margin = new Thickness(18, 30, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false
        };

        var subLabel = new TextBlock
        {
            FontSize = 8.5,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(14, 0, 2, 8),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false
        };

        var container = new Grid
        {
            Width = key.Width,
            Height = key.Height,
            Cursor = new Cursor(StandardCursorType.Hand),
            Children = { path, label, subLabel }
        };

        var isHovered = false;

        void UpdateStyle()
        {
            var (bg, stroke, thickness, fg, subText, subFg) = ResolveVisualState(key, isHovered);
            path.Fill = bg;
            path.Stroke = stroke;
            path.StrokeThickness = thickness;
            label.Foreground = fg;
            subLabel.Text = subText;
            subLabel.Foreground = subFg;
            subLabel.IsVisible = !string.IsNullOrEmpty(subText);
            ToolTip.SetTip(container, key.ToolTipText);
        }

        path.PointerEntered += (_, _) => { isHovered = true; UpdateStyle(); };
        path.PointerExited += (_, _) => { isHovered = false; UpdateStyle(); };
        path.PointerPressed += (_, _) => _vm?.SelectKeyCommand.Execute(key);

        _styleUpdaters[key] = UpdateStyle;
        UpdateStyle();
        return container;
    }

    private (IBrush Bg, IBrush Stroke, double Thickness, IBrush Fg, string SubText, IBrush SubFg)
        ResolveVisualState(KeyCapViewModel key, bool isHovered)
    {
        if (key.IsProtected)
        {
            return (_bgProtected, key.IsSelected ? _borderSelected : _borderProtected,
                key.IsSelected ? 1.5 : 1.0, _textProtected, string.Empty, _textProtected);
        }

        if (key.IsDisabled)
        {
            return (_bgDisabled, key.IsSelected ? _borderSelected : _borderDisabled,
                key.IsSelected ? 1.5 : 1.0, _textDanger, key.TargetShortLabel, _textDanger);
        }

        if (key.IsModified)
        {
            return (key.IsSelected ? _bgSelected : _bgModified, key.IsSelected ? _borderSelected : _borderModified,
                key.IsSelected ? 1.5 : 1.0, _textPrimary, key.TargetShortLabel, _textAccent);
        }

        if (key.IsSelected)
            return (_bgSelected, _borderSelected, 1.5, _textPrimary, string.Empty, _textAccent);

        return (isHovered ? _bgHover : _bgDefault, isHovered ? _borderHover : _borderDefault,
            1.0, _textPrimary, string.Empty, _textMuted);
    }
}
