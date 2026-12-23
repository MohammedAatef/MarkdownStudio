using System.IO;
using System.Text.Json;
using MarkdownStudio.App.Services;
using MarkdownStudio.Core.Text;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Serilog;

namespace MarkdownStudio.App.Preview;

/// <summary>
/// Manages the WebView2 preview host: virtual host mapping for offline assets and relative images,
/// live HTML updates, theme switching, two-way scroll sync, interactive task lists, printing and PDF export.
/// </summary>
public sealed class PreviewController
{
    private const string AppAssetsHost = "appassets.markdownstudio.local";
    private const string DocAssetsHost = "docassets.markdownstudio.local";

    private readonly WebView2 _webView;
    private bool _isReady;
    private string? _mappedDocDirectory;
    private PendingRender? _pendingRender;

    public PreviewController(WebView2 webView)
    {
        _webView = webView ?? throw new ArgumentNullException(nameof(webView));
    }

    public event Action<int>? TaskCheckboxToggled;

    public event Action<double>? PreviewScrolled;

    public event Action<string>? LinkActivated;

    public bool IsInitialized => _webView.CoreWebView2 is not null && _isReady;

    public async Task InitializeAsync()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.WebView2UserDataDirectory);
            CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: AppPaths.WebView2UserDataDirectory);

            await _webView.EnsureCoreWebView2Async(env);
            CoreWebView2 core = _webView.CoreWebView2;

            core.Settings.AreDefaultContextMenusEnabled = true;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;

            core.SetVirtualHostNameToFolderMapping(
                AppAssetsHost,
                AppPaths.PreviewDirectory,
                CoreWebView2HostResourceAccessKind.Allow);

            core.WebMessageReceived += OnWebMessageReceived;
            core.Navigate($"https://{AppAssetsHost}/index.html");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to initialize WebView2 preview.");
        }
    }

    public void Render(string html, TextDirection modeDirection, TextDirection resolvedDirection, bool isDarkTheme, string? documentFilePath)
    {
        var payload = new PendingRender(html, modeDirection, resolvedDirection, isDarkTheme, documentFilePath);
        _pendingRender = payload;
        if (!IsInitialized)
        {
            return;
        }

        SendRender(payload);
    }

    public void SetTheme(bool isDarkTheme)
    {
        if (!IsInitialized)
        {
            return;
        }

        PostJson(new
        {
            type = "theme",
            theme = isDarkTheme ? "dark" : "light",
        });
    }

    public void ScrollToRatio(double ratio)
    {
        if (!IsInitialized)
        {
            return;
        }

        PostJson(new
        {
            type = "scroll",
            ratio = Math.Clamp(ratio, 0.0, 1.0),
        });
    }

    public void Print()
    {
        if (!IsInitialized)
        {
            return;
        }

        PostJson(new { type = "print" });
    }

    public async Task<bool> ExportPdfAsync(string destinationPath)
    {
        if (_webView.CoreWebView2 is null)
        {
            return false;
        }

        try
        {
            CoreWebView2PrintSettings settings = _webView.CoreWebView2.Environment.CreatePrintSettings();
            settings.ShouldPrintBackgrounds = true;
            settings.ShouldPrintHeaderAndFooter = false;
            return await _webView.CoreWebView2.PrintToPdfAsync(destinationPath, settings);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "PDF export failed for '{Path}'.", destinationPath);
            return false;
        }
    }

    private void SendRender(PendingRender render)
    {
        string? baseUrl = EnsureDocFolderMapping(render.DocumentFilePath);
        string modeDir = render.ModeDirection switch
        {
            TextDirection.RightToLeft => "rtl",
            TextDirection.LeftToRight => "ltr",
            _ => "auto",
        };
        string resolvedDir = render.ResolvedDirection == TextDirection.RightToLeft ? "rtl" : "ltr";

        PostJson(new
        {
            type = "render",
            html = render.Html,
            modeDir,
            resolvedDir,
            theme = render.IsDarkTheme ? "dark" : "light",
            baseUrl,
        });
    }

    private string? EnsureDocFolderMapping(string? documentFilePath)
    {
        if (_webView.CoreWebView2 is null || string.IsNullOrWhiteSpace(documentFilePath))
        {
            return null;
        }

        string? directory = Path.GetDirectoryName(documentFilePath);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return null;
        }

        if (!string.Equals(_mappedDocDirectory, directory, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    DocAssetsHost,
                    directory,
                    CoreWebView2HostResourceAccessKind.Allow);
                _mappedDocDirectory = directory;
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Could not map document directory '{Dir}'.", directory);
                return null;
            }
        }

        return $"https://{DocAssetsHost}/";
    }

    private void PostJson<T>(T payload)
    {
        try
        {
            string json = JsonSerializer.Serialize(payload);
            _webView.CoreWebView2?.PostWebMessageAsJson(json);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed posting message to WebView2.");
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(e.WebMessageAsJson);
            JsonElement root = doc.RootElement;
            if (!root.TryGetProperty("type", out JsonElement typeProp))
            {
                return;
            }

            switch (typeProp.GetString())
            {
                case "ready":
                    _isReady = true;
                    if (_pendingRender is not null)
                    {
                        SendRender(_pendingRender);
                    }
                    break;

                case "task":
                    if (root.TryGetProperty("index", out JsonElement indexProp) && indexProp.TryGetInt32(out int taskIndex))
                    {
                        TaskCheckboxToggled?.Invoke(taskIndex);
                    }
                    break;

                case "scroll":
                    if (root.TryGetProperty("ratio", out JsonElement ratioProp) && ratioProp.TryGetDouble(out double ratio))
                    {
                        PreviewScrolled?.Invoke(ratio);
                    }
                    break;

                case "link":
                    if (root.TryGetProperty("href", out JsonElement hrefProp) && hrefProp.GetString() is { Length: > 0 } href)
                    {
                        LinkActivated?.Invoke(href);
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Invalid WebMessage received from preview.");
        }
    }

    private sealed record PendingRender(
        string Html,
        TextDirection ModeDirection,
        TextDirection ResolvedDirection,
        bool IsDarkTheme,
        string? DocumentFilePath);
}
