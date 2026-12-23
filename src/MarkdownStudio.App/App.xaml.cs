using System.Globalization;
using System.IO;
using System.Windows;
using MarkdownStudio.App.Services;
using MarkdownStudio.App.ViewModels;
using Serilog;

namespace MarkdownStudio.App;

public partial class App : Application
{
    public App()
    {
        Directory.CreateDirectory(AppPaths.LogsDirectory);
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(AppPaths.LogsDirectory, "markdownstudio-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                flushToDiskInterval: TimeSpan.FromSeconds(1),
                formatProvider: CultureInfo.InvariantCulture)
            .CreateLogger();

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "Unhandled UI exception.");
            Log.CloseAndFlush();
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                Log.Fatal(ex, "Unhandled domain exception.");
                Log.CloseAndFlush();
            }
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error(args.Exception, "Unobserved task exception.");
            args.SetObserved();
        };
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            Log.Information("Markdown Studio starting up.");

            var viewModel = new MainViewModel();
            Log.Information("MainViewModel created.");
            var window = new MainWindow(viewModel);
            Log.Information("MainWindow constructed.");
            MainWindow = window;
            window.Show();
            Log.Information("MainWindow shown.");

            await viewModel.InitializeAsync(e.Args);
            Log.Information("Markdown Studio startup complete. Active tab: {Title}", viewModel.ActiveDocument?.Title);
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Startup failed.");
            Log.CloseAndFlush();
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Information("Markdown Studio shutting down.");
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
