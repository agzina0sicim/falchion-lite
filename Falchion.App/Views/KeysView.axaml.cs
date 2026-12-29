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
    private static readonly SolidColorBrush BgDefault = new(Color.Parse("#1B1E25"));
    private static readonly SolidColorBrush BgHover = new(Color.Parse("#232730"));
    private static readonly SolidColorBrush BgModified = new(Color.Parse("#132A30"));
    private static readonly SolidColorBrush BgDisabled = new(Color.Parse("#2B1A1D"));
    private static readonly SolidColorBrush BgProtected = new(Color.Parse("#16181D"));
    private static readonly SolidColorBrush BgSelected = new(Color.Parse("#173138"));

    private static readonly SolidColorBrush BorderDefault = new(Color.Parse("#282D37"));
    private static readonly SolidColorBrush BorderHover = new(Color.Parse("#3B4250"));
    private static readonly SolidColorBrush BorderModified = new(Color.Parse("#228B98"));
    private static readonly SolidColorBrush BorderDisabled = new(Color.Parse("#8B3740"));
    private static readonly SolidColorBrush BorderProtected = new(Color.Parse("#20242C"));
    private static readonly SolidColorBrush BorderSelected = new(Color.Parse("#2EC4D6"));

    private static readonly SolidColorBrush TextPrimary = new(Color.Parse("#E4E7EC"));
    private static readonly SolidColorBrush TextMuted = new(Color.Parse("#6B7280"));
    private static readonly SolidColorBrush TextProtected = new(Color.Parse("#565D6A"));
    private static readonly SolidColorBrush TextAccent = new(Color.Parse("#2EC4D6"));
    private static readonly SolidColorBrush TextDanger = new(Color.Parse("#E87979"));

    private static readonly Geometry LockGeometry =
        StreamGeometry.Parse("M7 11h10a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2v-6a2 2 0 0 1 2-2z M8.5 11V8a3.5 3.5 0 1 1 7 0v3");

    private readonly Dictionary<KeyCapViewModel, Action> _styleUpdaters = [];
    private readonly List<KeyCapViewModel> _subscribedKeys = [];
    private MainViewModel? _vm;

    public KeysView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Unloaded += (_, _) => DetachKeys();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        DetachKeys();
        _vm = DataContext as MainViewModel;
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
            FontSize = key.ShortLabel.Length > 4 ? 10.0 : 11.5,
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
                Stroke = TextProtected,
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
            CornerRadius = new CornerRadius(6),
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
                lockIcon.Stroke = key.IsSelected ? TextAccent : TextProtected;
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

    private static (IBrush Bg, IBrush Stroke, double Thickness, IBrush Fg, string SubText, IBrush SubFg)
        ResolveVisualState(KeyCapViewModel key, bool isHovered)
    {
        if (key.IsProtected)
        {
            return (BgProtected, key.IsSelected ? BorderSelected : BorderProtected,
                key.IsSelected ? 1.5 : 1.0, TextProtected, string.Empty, TextProtected);
        }

        if (key.IsDisabled)
        {
            return (BgDisabled, key.IsSelected ? BorderSelected : BorderDisabled,
                key.IsSelected ? 1.5 : 1.0, TextDanger, key.TargetShortLabel, TextDanger);
        }

        if (key.IsModified)
        {
            return (key.IsSelected ? BgSelected : BgModified, key.IsSelected ? BorderSelected : BorderModified,
                key.IsSelected ? 1.5 : 1.0, TextPrimary, key.TargetShortLabel, TextAccent);
        }

        if (key.IsSelected)
            return (BgSelected, BorderSelected, 1.5, TextPrimary, string.Empty, TextAccent);

        return (isHovered ? BgHover : BgDefault, isHovered ? BorderHover : BorderDefault,
            1.0, TextPrimary, string.Empty, TextMuted);
    }
}
