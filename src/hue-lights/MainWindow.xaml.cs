using System.ComponentModel;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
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

    private void OnLightClick(object sender, MouseButtonEventArgs e)
    {
        LightViewModel light = Item<LightViewModel>(sender);
        light.IsOn = !light.IsOn;
    }

    private void OnSliderDragStarted(object sender, DragStartedEventArgs e) => Item<LightViewModel>(sender).StartDrag();

    private void OnSliderDragCompleted(object sender, DragCompletedEventArgs e) => Item<LightViewModel>(sender).EndDrag();

    // Met de pijltjestoetsen op de greep verplaats je een kamer zonder muis.
    private void OnGripKeyDown(object sender, KeyEventArgs e)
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
