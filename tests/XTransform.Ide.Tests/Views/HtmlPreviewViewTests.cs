using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using NUnit.Framework;
using XTransform.Ide.ViewModels;
using XTransform.Ide.Views;

namespace XTransform.Ide.Tests.Views;

// Needs the WebView2 runtime (Windows 11 and current Windows 10 have it); the tests are skipped where it is missing.
[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class HtmlPreviewViewTests
{
    private Window? _window;

    [TearDown]
    public void TearDown() => _window?.Close();

    private static bool Pump(Func<bool> done, int timeoutMs = 15000)
    {
        DateTime end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < end)
        {
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
            if (done())
            {
                return true;
            }

            Thread.Sleep(25);
        }

        return false;
    }

    private HtmlPreviewView Show(string html, out string? unavailable, System.Collections.Generic.IReadOnlyList<string>? folders = null)
    {
        _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        HtmlPreviewView view = new HtmlPreviewView();
        string? reason = null;
        view.Unavailable += (_, message) => reason = message;
        _window = new Window { Content = view, Width = 600, Height = 400 };
        _window.Show();
        Task task = view.ShowAsync(html, folders);
        Pump(() => task.IsCompleted || reason is not null);
        unavailable = reason;
        return view;
    }

    [Test]
    public void ShowAsync_HtmlWithATitle_LoadsThePage()
    {
        // Arrange / Act
        HtmlPreviewView view = Show("<html><head><title>Hello preview</title></head><body><p>x</p></body></html>", out string? unavailable);
        if (unavailable is not null)
        {
            Assert.Ignore("WebView2 runtime not available: " + unavailable);
        }

        // Assert
        Assert.That(Pump(() => view.DocumentTitle == "Hello preview"), Is.True);
    }


    private static string MakeAssets()
    {
        string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "xt-prev-" + System.IO.Path.GetRandomFileName());
        System.IO.Directory.CreateDirectory(folder);
        System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "site.css"), "body { background: #eef; }");
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "logo.png"), System.Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="));
        return folder;
    }

    private const string PageWithAssets =
        "<html><head><title>assets</title><link rel=\"stylesheet\" href=\"site.css\"/></head><body><img src=\"logo.png\"/>" +
        "<img src=\"../outside/secret.png\"/><img src=\"http://example.com/x.png\"/></body></html>";

    [Test]
    public void ShowAsync_CalledAgainWhileTheBrowserIsStarting_LoadsTheLatestPage()
    {
        // Arrange
        _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        HtmlPreviewView view = new HtmlPreviewView();
        string? reason = null;
        view.Unavailable += (_, message) => reason = message;
        _window = new Window { Content = view, Width = 600, Height = 400 };
        _window.Show();

        // Act: the second call arrives before the first has finished starting the browser.
        Task first = view.ShowAsync("<html><head><title>first</title></head><body/></html>");
        Task second = view.ShowAsync("<html><head><title>second</title></head><body/></html>");
        Pump(() => (first.IsCompleted && second.IsCompleted) || reason is not null);
        if (reason is not null)
        {
            Assert.Ignore("WebView2 runtime not available: " + reason);
        }

        // Assert
        Assert.That(first.IsFaulted || second.IsFaulted, Is.False);
        Assert.That(Pump(() => view.DocumentTitle == "second"), Is.True);
    }

    [Test]
    public void ShowAsync_RelativeImageAndStyle_AreLoadedFromTheFolder()
    {
        // Arrange
        string folder = MakeAssets();
        try
        {
            // Act
            HtmlPreviewView view = Show(PageWithAssets, out string? unavailable, new[] { folder });
            if (unavailable is not null)
            {
                Assert.Ignore("WebView2 runtime not available: " + unavailable);
            }

            // Assert
            Assert.That(Pump(() => view.ServedForTest.Count(s => s.StartsWith("200 ", StringComparison.Ordinal)) >= 2), Is.True);
            Assert.That(view.ServedForTest, Has.Some.EndsWith("/logo.png").And.StartsWith("200"));
            Assert.That(view.ServedForTest, Has.Some.EndsWith("/site.css").And.StartsWith("200"));
            Assert.That(view.ServedForTest.Where(s => s.Contains("secret", StringComparison.Ordinal)), Is.All.StartsWith("404"));
            Assert.That(view.ServedForTest, Has.None.Contain("example.com"));
        }
        finally
        {
            _window?.Close();
            System.IO.Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public void ShowAsync_NoFolders_ServesNoFiles()
    {
        // Arrange
        string folder = MakeAssets();
        try
        {
            // Act
            HtmlPreviewView view = Show(PageWithAssets, out string? unavailable);
            if (unavailable is not null)
            {
                Assert.Ignore("WebView2 runtime not available: " + unavailable);
            }

            // Assert
            Assert.That(Pump(() => view.ServedForTest.Count >= 2), Is.True);
            Assert.That(view.ServedForTest, Is.All.StartsWith("404"));
        }
        finally
        {
            _window?.Close();
            System.IO.Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public void ShowAsync_PageWithAScript_DoesNotRunIt()
    {
        // Arrange / Act
        HtmlPreviewView view = Show("<html><head><title>before</title><script>document.title = 'after';</script></head><body/></html>", out string? unavailable);
        if (unavailable is not null)
        {
            Assert.Ignore("WebView2 runtime not available: " + unavailable);
        }

        // Assert: the title is read once the page has loaded; a script that ran would have changed it.
        Assert.That(Pump(() => view.DocumentTitle.Length > 0), Is.True);
        Pump(() => false, 500);
        Assert.That(view.DocumentTitle, Is.EqualTo("before"));
    }
    [Test]
    public void ShowAsync_TooLarge_ReportsUnavailableWithoutStartingTheBrowser()
    {
        // Arrange / Act
        _ = Show(new string('x', XTransform.Ide.Services.HtmlPreviewPolicy.MaxPreviewCharacters + 1), out string? unavailable);

        // Assert
        Assert.That(unavailable, Does.Contain("too large"));
    }

    [Test]
    public void Navigation_ToAnExternalAddress_IsBlockedAndOffered()
    {
        // Arrange
        HtmlPreviewView view = Show("<html><body><a href=\"https://example.com/\">go</a></body></html>", out string? unavailable);
        if (unavailable is not null)
        {
            Assert.Ignore("WebView2 runtime not available: " + unavailable);
        }

        Assert.That(Pump(() => view.DocumentTitle is not null && view.IsLoaded2), Is.True);

        // Act: the page tries to go somewhere else (the same thing a click on the link does).
        view.TryNavigateForTest("https://example.com/");

        // Assert
        Assert.That(Pump(() => view.BlockedLinkForTest == "https://example.com/"), Is.True);
    }

    [TestCase("html", true)]
    [TestCase("xhtml", true)]
    [TestCase("xml", false)]
    [TestCase("text", false)]
    public void OutputViewModel_Method_CanPreviewOnlyWebPages(string method, bool expected)
    {
        // Arrange / Act
        OutputViewModel output = new OutputViewModel("Result", "x", method);

        // Assert
        Assert.That(output.CanPreview, Is.EqualTo(expected));
        Assert.That(output.ViewMode, Is.EqualTo(OutputViewMode.Source));
    }
}
