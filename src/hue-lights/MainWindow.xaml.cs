using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using hue_lights.Core.ViewModels;

namespace hue_lights;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    // Zo dicht bij de boven- of onderrand schuift de lijst mee tijdens het slepen.
    private const double ScrollEdge = 40;

    private const double BarRadius = 14;

    private readonly MainViewModel panel;

    private RoomViewModel? pressed;
    private RoomViewModel? dragged;
    private Point pressedAt;

    public MainWindow(MainViewModel panel)
    {
        this.panel = panel;
        InitializeComponent();
        DataContext = panel;
        panel.PropertyChanged += OnPanelChanged;
    }

    private static T Item<T>(object sender) => (T)((FrameworkElement)sender).DataContext;

    private void OnPanelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.SettingsOpen))
        {
            return;
        }

        if (panel.SettingsOpen)
        {
            KeyBox.Password = panel.Settings.Key;
            SettingsScroller.ScrollToTop();
        }

        // Pas na de opmaak is het nieuwe scherm zichtbaar en kan het de focus krijgen.
        Dispatcher.InvokeAsync(() => panel.SettingsOpen ? AddressBox.Focus() : SettingsButton.Focus(), DispatcherPriority.Input);
    }

    private void OnKeyChanged(object sender, RoutedEventArgs e) => panel.Settings.Key = KeyBox.Password;

    // Lampen en stekkers zonder dimfunctie schakelen met een klik op de balk.
    private void OnBarClick(object sender, MouseButtonEventArgs e)
    {
        LightViewModel light = Item<LightViewModel>(sender);
        light.IsOn = !light.IsOn;
    }

    // Een Border knipt zijn inhoud niet af op de ronde hoeken.
    private void OnBarSizeChanged(object sender, SizeChangedEventArgs e) =>
        ((UIElement)sender).Clip = new RectangleGeometry(new Rect(e.NewSize), BarRadius, BarRadius);

    // Slepen kan overal op de balk beginnen; een Slider kan dat zelf alleen vanaf de greep.
    private void OnDimMouseDown(object sender, MouseButtonEventArgs e)
    {
        var slider = (Slider)sender;
        e.Handled = true;
        slider.Focus();

        if (slider.CaptureMouse())
        {
            Item<LightViewModel>(sender).StartDrag();
            DimTo(slider, e);
        }
    }

    private void OnDimMouseMove(object sender, MouseEventArgs e)
    {
        var slider = (Slider)sender;

        if (slider.IsMouseCaptured)
        {
            DimTo(slider, e);
        }
    }

    private void OnDimMouseUp(object sender, MouseButtonEventArgs e) => ((Slider)sender).ReleaseMouseCapture();

    private void OnDimEnded(object sender, MouseEventArgs e)
    {
        // Na opnieuw opbouwen van de lijst hangt de schuif niet meer aan een lamp.
        if (((Slider)sender).DataContext is LightViewModel light)
        {
            light.EndDrag();
        }
    }

    private static void DimTo(Slider slider, MouseEventArgs e) =>
        slider.Value = slider.Minimum + (e.GetPosition(slider).X / slider.ActualWidth * (slider.Maximum - slider.Minimum));

    private void OnMoveUpClick(object sender, RoutedEventArgs e) => panel.MoveRoom(Item<RoomViewModel>(sender), up: true);

    // Met de pijltjestoetsen op de verplaatsknop gaat een kamer omhoog of omlaag.
    private void OnMoveKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down)
        {
            e.Handled = true;
            panel.MoveRoom(Item<RoomViewModel>(sender), e.Key == Key.Up);
            Dispatcher.InvokeAsync(((FrameworkElement)sender).BringIntoView, DispatcherPriority.Background);
        }
    }

    private void OnHeadingMouseDown(object sender, MouseButtonEventArgs e)
    {
        pressed = Item<RoomViewModel>(sender);
        pressedAt = e.GetPosition(this);
    }

    private void OnHeadingMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            pressed = null;

            return;
        }

        Vector moved = e.GetPosition(this) - pressedAt;

        if (pressed is null || dragged is not null
            || (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance))
        {
            return;
        }

        dragged = pressed;
        pressed = null;

        try
        {
            // Afgebroken met Escape of buiten de lijst losgelaten: terug naar de bewaarde volgorde.
            if (DragDrop.DoDragDrop((DependencyObject)sender, dragged.Name, DragDropEffects.Move) == DragDropEffects.None)
            {
                panel.RestoreOrder();
            }
            else
            {
                panel.SaveOrder();
            }
        }
        finally
        {
            dragged = null;
        }
    }

    // De kamer schuift tijdens het slepen al op zijn nieuwe plek.
    private void OnRoomDragOver(object sender, DragEventArgs e)
    {
        if (dragged is not null)
        {
            var section = (FrameworkElement)sender;
            panel.DragRoom(dragged, Item<RoomViewModel>(sender), e.GetPosition(section).Y > section.ActualHeight / 2);
        }
    }

    private void OnListDragOver(object sender, DragEventArgs e)
    {
        e.Effects = dragged is null ? DragDropEffects.None : DragDropEffects.Move;
        e.Handled = true;

        double y = e.GetPosition(LightsScroller).Y;

        if (dragged is not null && y < ScrollEdge)
        {
            LightsScroller.LineUp();
        }
        else if (dragged is not null && y > LightsScroller.ActualHeight - ScrollEdge)
        {
            LightsScroller.LineDown();
        }
    }

    private void OnListDrop(object sender, DragEventArgs e)
    {
        e.Effects = dragged is null ? DragDropEffects.None : DragDropEffects.Move;
        e.Handled = true;
    }
}
