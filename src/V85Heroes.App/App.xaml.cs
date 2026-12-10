using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;

namespace V85Heroes.App;

public partial class App : Application
{
    /// <summary>Startas med --smoke-test i CI: öppnar alla sidor och avslutar.</summary>
    public static bool SmokeTest { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        SmokeTest = e.Args.Contains("--smoke-test", StringComparer.OrdinalIgnoreCase);

        var sv = new CultureInfo("sv-SE");
        CultureInfo.DefaultThreadCurrentCulture = sv;
        CultureInfo.DefaultThreadCurrentUICulture = sv;
        Thread.CurrentThread.CurrentCulture = sv;
        Thread.CurrentThread.CurrentUICulture = sv;
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(sv.IetfLanguageTag)));

        DispatcherUnhandledException += OnUnhandled;
        base.OnStartup(e);

        AppServices.Initialize(SmokeTest ? Path.Combine(Path.GetTempPath(), "v85heroes-smoke-" + Guid.NewGuid()) : null);
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log(e.Exception);
        if (SmokeTest)
        {
            Console.Error.WriteLine(e.Exception);
            Shutdown(1);
            return;
        }
        MessageBox.Show("Något gick fel:\n\n" + e.Exception.Message + "\n\nDetaljer finns i data\\error.log.",
            "V85 Heroes", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    public static void Log(Exception ex)
    {
        try
        {
            var dir = AppServices.IsInitialized ? AppServices.Store.Root : AppContext.BaseDirectory;
            File.AppendAllText(Path.Combine(dir, "error.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
