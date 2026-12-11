using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using XTransform.Ide.Services;

namespace XTransform.Ide.Views;

/// <summary>
/// Renders an HTML result with WebView2 under <see cref="HtmlPreviewPolicy"/>: scripts off, no navigation away, no outside requests. The
/// web control is created the first time something is shown, so tabs that never preview cost nothing.
/// </summary>
internal sealed partial class HtmlPreviewView : System.Windows.Controls.UserControl
{
    private const string RuntimeUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";

    private static Task<CoreWebView2Environment>? s_environment;

    private string? _blockedLink;
    private string _html = string.Empty;
    private IReadOnlyList<string> _folders = Array.Empty<string>();
    private readonly List<string> _servedLog = new List<string>();
    private CoreWebView2? _lockedCore;

    /// <summary>Initializes the view.</summary>
    public HtmlPreviewView()
    {
        InitializeComponent();
        // The browser process is released with the view; showing the page again creates a new control.
        Unloaded += (_, _) => ReleaseWeb();
    }

    private WebView2? Web => Host.Child as WebView2;

    private void ReleaseWeb()
    {
        WebView2? web = Web;
        Host.Child = null;
        web?.Dispose();
        _lockedCore = null;
    }

    /// <summary>The page's title once it has loaded (empty before); for tests and the tab tooltip.</summary>
    public string DocumentTitle => Web?.CoreWebView2?.DocumentTitle ?? string.Empty;

    /// <summary>Whether the page has been handed to the web control and has finished loading.</summary>
    public bool IsLoaded2 { get; private set; }

    /// <summary>What the page asked for from the private address and the status it got (<c>200 path</c>, <c>404 path</c>); for tests.</summary>
    internal IReadOnlyList<string> ServedForTest => _servedLog.ToArray();

    /// <summary>The link the preview last refused to follow and may open externally; for tests.</summary>
    internal string? BlockedLinkForTest => _blockedLink;

    /// <summary>Asks the browser to go to an address, as a click on a link would; for tests.</summary>
    /// <param name="uri">The address.</param>
    internal void TryNavigateForTest(string uri) => Web?.CoreWebView2?.Navigate(uri);

    /// <summary>Raised when the preview cannot be shown (no runtime, page too large); the text says why.</summary>
    public event EventHandler<string>? Unavailable;

    /// <summary>Shows a page.</summary>
    /// <param name="html">The serialized HTML.</param>
    /// <param name="localFolders">The folders relative images, styles and fonts may be read from, in order; none to load nothing from disk.</param>
    /// <returns>A task that completes when the page has been handed to the browser, or the preview was reported unavailable.</returns>
    public async Task ShowAsync(string html, IReadOnlyList<string>? localFolders = null)
    {
        IsLoaded2 = false;
        _servedLog.Clear();
        _html = html;
        _folders = localFolders ?? Array.Empty<string>();
        LinkBar.Visibility = Visibility.Collapsed;
        if (html.Length > HtmlPreviewPolicy.MaxPreviewCharacters)
        {
            Fail("The result is too large to preview; use the source view.");
            return;
        }

        try
        {
            CoreWebView2Environment environment = await GetEnvironment();
            WebView2? web = Web;
            if (web is null)
            {
                web = new WebView2();
                Host.Child = web;
            }

            CoreWebView2? core = web.CoreWebView2;
            if (core is null)
            {
                await web.EnsureCoreWebView2Async(environment);
                core = web.CoreWebView2;
            }

            if (core is null)
            {
                throw new InvalidOperationException("The preview browser could not be initialized.");
            }

            if (!ReferenceEquals(_lockedCore, core))
            {
                Lock(core);
                _lockedCore = core;
            }

            Message.Visibility = Visibility.Collapsed;
            // The page comes from a private address (served in Lock) so that its relative addresses have something to resolve against.
            core.Navigate(HtmlPreviewPolicy.PageUrl);
            IsLoaded2 = true;
        }
        catch (ObjectDisposedException)
        {
            // The tab was closed while the browser was starting.
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException or InvalidOperationException or IOException)
        {
            Fail(ex is WebView2RuntimeNotFoundException
                ? "The preview needs the Microsoft Edge WebView2 runtime, which is not installed: " + RuntimeUrl
                : "The preview could not start: " + ex.Message);
        }
    }

    private static Task<CoreWebView2Environment> GetEnvironment()
    {
        // One browser environment for the whole IDE, with its data under the local application data folder (the default place, next to the program, may
        // not be writable).
        s_environment ??= CoreWebView2Environment.CreateAsync(null, Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "XTransform.Ide", "WebView2"));
        return s_environment;
    }

    private void Lock(CoreWebView2 core)
    {
        CoreWebView2Settings settings = core.Settings;
        settings.IsScriptEnabled = false;
        settings.AreDefaultScriptDialogsEnabled = false;
        settings.IsWebMessageEnabled = false;
        settings.AreHostObjectsAllowed = false;
        settings.AreDevToolsEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.IsBuiltInErrorPageEnabled = false;

        core.NavigationStarting += (_, e) =>
        {
            if (!HtmlPreviewPolicy.IsNavigationAllowed(e.Uri))
            {
                e.Cancel = true;
                OfferLink(e.Uri);
            }
        };
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            OfferLink(e.Uri);
        };
        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (_, e) =>
        {
            if (IsPrivateAddress(e.Request.Uri))
            {
                e.Response = Serve(core, e.Request.Uri);
            }
            else if (!HtmlPreviewPolicy.IsResourceAllowed(e.Request.Uri))
            {
                e.Response = core.Environment.CreateWebResourceResponse(null, 403, "Blocked", string.Empty);
            }
        };
    }

    private static bool IsPrivateAddress(string uri) =>
        Uri.TryCreate(uri, UriKind.Absolute, out Uri? parsed) && string.Equals(parsed.Host, HtmlPreviewPolicy.PageHost, StringComparison.OrdinalIgnoreCase);

    // The page itself, or a local file it names; nothing else lives at the private address.
    private CoreWebView2WebResourceResponse Serve(CoreWebView2 core, string uri)
    {
        if (string.Equals(uri, HtmlPreviewPolicy.PageUrl, StringComparison.OrdinalIgnoreCase))
        {
            return core.Environment.CreateWebResourceResponse(
                new MemoryStream(System.Text.Encoding.UTF8.GetBytes(_html)), 200, "OK", "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store");
        }

        string? path = HtmlPreviewPolicy.ResolveLocalFile(_folders, uri);
        string? type = path is null ? null : HtmlPreviewPolicy.MimeTypeOf(path);
        if (path is null || type is null)
        {
            _servedLog.Add("404 " + uri);
            return core.Environment.CreateWebResourceResponse(null, 404, "Not found", string.Empty);
        }

        try
        {
            Stream content = new MemoryStream(File.ReadAllBytes(path));
            _servedLog.Add("200 " + uri);
            return core.Environment.CreateWebResourceResponse(content, 200, "OK", "Content-Type: " + type + "\r\nCache-Control: no-store");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _servedLog.Add("404 " + uri);
            return core.Environment.CreateWebResourceResponse(null, 404, "Not found", string.Empty);
        }
    }

    private void OfferLink(string uri)
    {
        _blockedLink = HtmlPreviewPolicy.CanOpenExternally(uri) ? uri : null;
        LinkText.Text = "Link not followed in the preview: " + uri;
        OpenLinkButton.Visibility = _blockedLink is null ? Visibility.Collapsed : Visibility.Visible;
        LinkBar.Visibility = Visibility.Visible;
    }

    private void OnOpenLink(object sender, RoutedEventArgs e)
    {
        if (_blockedLink is not null)
        {
            Process.Start(new ProcessStartInfo(_blockedLink) { UseShellExecute = true });
        }
    }

    private void Fail(string message)
    {
        Message.Text = message;
        Message.Visibility = Visibility.Visible;
        Unavailable?.Invoke(this, message);
    }
}
