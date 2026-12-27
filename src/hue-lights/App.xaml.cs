using System.Windows;
using hue_lights.Core;
using hue_lights.Core.ViewModels;
using Microsoft.Win32;

namespace hue_lights;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Palette.Apply(Palette.IsDark);
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;

        var store = new SettingsStore(SettingsStore.DefaultPath);
        var panel = new MainViewModel(store, new Texts(store.Current.Language), new HueConnector());

        new MainWindow(panel).Show();
        _ = panel.LoadAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        base.OnExit(e);
    }

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General)
        {
            Dispatcher.InvokeAsync(() => Palette.Apply(Palette.IsDark));
        }
    }
}
