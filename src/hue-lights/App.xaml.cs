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
    private SettingsStore? store;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        store = new SettingsStore(SettingsStore.DefaultPath);
        Palette.Apply(store.Current.Theme);
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;

        var panel = new MainViewModel(store, new Texts(store.Current.Language), new HueConnector());
        panel.Settings.ThemeChanged += () => Palette.Apply(store.Current.Theme);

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
            Dispatcher.InvokeAsync(() => Palette.Apply(store?.Current.Theme));
        }
    }
}
