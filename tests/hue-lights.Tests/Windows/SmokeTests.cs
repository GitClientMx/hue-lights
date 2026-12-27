using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using hue_lights.Core;
using hue_lights.Core.ViewModels;

namespace hue_lights.Tests.Windows;

public sealed class SmokeTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("hue-lights-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    /// <summary>Opent het echte venster met de echte resources, op een nagebootst huis.</summary>
    [Fact]
    public async Task WindowComesUpWithLights()
    {
        var result = new TaskCompletionSource();
        var thread = new Thread(() => RunApp(result)) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        await result.Task.WaitAsync(TimeSpan.FromSeconds(60));
    }

    [Theory]
    [InlineData(true, false, Visibility.Visible)]
    [InlineData(false, false, Visibility.Collapsed)]
    [InlineData("tekst", false, Visibility.Visible)]
    [InlineData("", false, Visibility.Collapsed)]
    [InlineData(null, false, Visibility.Collapsed)]
    [InlineData(true, true, Visibility.Collapsed)]
    [InlineData("", true, Visibility.Visible)]
    public void ConverterShowsTrueAndText(object? value, bool inverse, Visibility expected) =>
        Assert.Equal(expected, new VisibleWhenConverter { Inverse = inverse }.Convert(value!, typeof(Visibility), null!, CultureInfo.InvariantCulture));

    private void RunApp(TaskCompletionSource result)
    {
        try
        {
            Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
            App app = CreateAppWithoutStartup(dispatcher);
            app.InitializeComponent();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    await CheckWindow();
                    result.SetResult();
                }
                catch (Exception error)
                {
                    result.SetException(error);
                }
                finally
                {
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
                }
            });
            Dispatcher.Run();
        }
        catch (Exception error)
        {
            result.TrySetException(error);
        }
    }

    // App.OnStartup leest de echte instellingen en verbindt met de echte bridge. De constructor van Application
    // zet die start klaar op de dispatcher; hier halen we hem daar weer af.
    private static App CreateAppWithoutStartup(Dispatcher dispatcher)
    {
        List<DispatcherOperation> posted = [];
        DispatcherHookEventHandler remember = (_, e) => posted.Add(e.Operation);
        dispatcher.Hooks.OperationPosted += remember;
        var app = new App();
        dispatcher.Hooks.OperationPosted -= remember;

        Assert.True(Assert.Single(posted).Abort());

        return app;
    }

    private async Task CheckWindow()
    {
        // De kleur van de tekst komt uit het thema van WPF zelf en moet meewisselen.
        Palette.Apply("dark");
        (Color, Color) dark = (Ground(), ThemeText());
        Palette.Apply("light");
        Assert.NotEqual(dark.Item1, Ground());
        Assert.NotEqual(dark.Item2, ThemeText());

        var store = new SettingsStore(Path.Combine(folder, "settings.json"));
        store.Current.Address = FakeBridge.Address;
        store.Current.Key = "test-key";
        var panel = new MainViewModel(store, new Texts("nl"), new HueConnector(_ => new FakeHouse()));

        // Buiten beeld en zonder focus, zodat de test niet stoort.
        var window = new MainWindow(panel) { Left = -10000, Top = -10000, WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        await panel.LoadAsync();
        panel.Rooms[0].HideCommand.Execute(null);
        window.UpdateLayout();

        Assert.True(window.IsLoaded);
        Assert.Equal("Hue Lampen", window.Title);
        string[] shown = ShownTexts(window);
        Assert.DoesNotContain("Lampen", shown);
        Assert.True(((UIElement)window.FindName("Cats")).IsVisible);
        Assert.Contains("Woonkamer", shown);
        Assert.Contains("Plafondlamp", shown);
        Assert.DoesNotContain("Keuken", shown);
        Assert.DoesNotContain(panel.HiddenTitle, shown);

        // Te laag voor alle lampen, dus met een scrollbar.
        window.Height = window.MinHeight;
        window.UpdateLayout();
        ScrollBar scrollBar = Assert.Single(Descendants(window).OfType<ScrollBar>(), bar => bar.IsVisible);
        Assert.Equal(12, scrollBar.ActualWidth);
        Assert.NotNull(scrollBar.Track);
        ScrollBar.PageDownCommand.Execute(null, scrollBar);
        window.UpdateLayout();
        Assert.True(scrollBar.Value > 0);

        panel.OpenSettingsCommand.Execute(null);
        window.UpdateLayout();
        Assert.True(((UIElement)window.FindName("SettingsScroller")).IsVisible);
        Assert.False(((UIElement)window.FindName("LightsScroller")).IsVisible);
        Assert.Equal("test-key", ((PasswordBox)window.FindName("KeyBox")).Password);
        ((ComboBox)window.FindName("ThemeBox")).SelectedIndex = 2;
        Assert.Equal("dark", store.Current.Theme);
        shown = ShownTexts(window);
        Assert.Contains("Instellingen", shown);
        Assert.False(((UIElement)window.FindName("Cats")).IsVisible);
        Assert.Contains(panel.HiddenTitle, shown);
        Assert.Contains("Keuken", shown);
        Assert.DoesNotContain("Woonkamer", shown);

        panel.Rooms[0].ShowCommand.Execute(null);
        window.UpdateLayout();
        Assert.DoesNotContain("Keuken", ShownTexts(window));

        window.Close();
    }

    private static Color Ground() => ((SolidColorBrush)Application.Current.FindResource("Ground")).Color;

    private static Color ThemeText() => ((SolidColorBrush)Application.Current.FindResource("TextFillColorPrimaryBrush")).Color;

    private static string[] ShownTexts(Window window) =>
        [.. Descendants(window).OfType<TextBlock>().Where(text => text.IsVisible).Select(text => text.Text)];

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            yield return child;

            foreach (DependencyObject deeper in Descendants(child))
            {
                yield return deeper;
            }
        }
    }
}
