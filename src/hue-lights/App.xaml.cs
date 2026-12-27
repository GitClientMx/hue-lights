using System.Windows;
using hue_lights.Core;
using hue_lights.Core.ViewModels;

namespace hue_lights;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var store = new SettingsStore(SettingsStore.DefaultPath);
        var panel = new MainViewModel(store, new Texts(store.Current.Language), new HueConnector());

        new MainWindow(panel).Show();
        _ = panel.LoadAsync();
    }
}
