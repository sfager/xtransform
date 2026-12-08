using System.Threading;
using System.Windows;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Views;

namespace XTransform.Ide.Tests.Views;

[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class MainWindowPlacementTests
{
    [SetUp]
    public void SetUp() => _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

    [Test]
    public void ApplyPlacement_OnScreen_IsAppliedAndCapturedBack()
    {
        // Arrange
        MainWindow window = new MainWindow();
        double left = SystemParameters.VirtualScreenLeft + 40;
        double top = SystemParameters.VirtualScreenTop + 40;

        // Act
        window.ApplyPlacement(new WindowSettings { Left = left, Top = top, Width = 800, Height = 500 });
        WindowSettings captured = window.CapturePlacement();

        // Assert
        Assert.That((captured.Left, captured.Top, captured.Width, captured.Height, captured.Maximized), Is.EqualTo((left, top, 800d, 500d, false)));
    }

    [Test]
    public void ApplyPlacement_OffEveryScreen_KeepsTheDefaultPlace()
    {
        // Arrange (a monitor that has since been unplugged)
        MainWindow window = new MainWindow();
        double width = window.Width;

        // Act
        window.ApplyPlacement(new WindowSettings { Left = 90000, Top = 90000, Width = 800, Height = 500 });

        // Assert
        Assert.That(window.Width, Is.EqualTo(width));
        Assert.That(window.Left, Is.Not.EqualTo(90000d));
    }

    [Test]
    public void ApplyPlacement_TinyOrMissing_IsIgnored()
    {
        // Arrange
        MainWindow window = new MainWindow();
        double width = window.Width;

        // Act
        window.ApplyPlacement(null);
        window.ApplyPlacement(new WindowSettings { Left = 0, Top = 0, Width = 10, Height = 10 });

        // Assert
        Assert.That(window.Width, Is.EqualTo(width));
    }

    [Test]
    public void ApplyPlacement_Maximized_MaximizesAndCapturesRestoreBounds()
    {
        // Arrange
        MainWindow window = new MainWindow();
        double left = SystemParameters.VirtualScreenLeft + 30;
        double top = SystemParameters.VirtualScreenTop + 30;

        // Act
        window.ApplyPlacement(new WindowSettings { Left = left, Top = top, Width = 700, Height = 450, Maximized = true });
        WindowSettings captured = window.CapturePlacement();

        // Assert
        Assert.That(window.WindowState, Is.EqualTo(WindowState.Maximized));
        Assert.That(captured.Maximized, Is.True);
    }
}
