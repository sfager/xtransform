using System.Threading;
using System.Windows;
using NUnit.Framework;
using XTransform.Ide.ViewModels;
using XTransform.Ide.Views;

namespace XTransform.Ide.Tests.Views;

[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class OutputViewChoiceTests
{
    [SetUp]
    public void SetUp() => _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

    [Test]
    public void PreviewButton_UserPicksIt_IsReportedAsAChoice()
    {
        // Arrange
        OutputViewModel output = new OutputViewModel("Result", "<html/>", "html");
        OutputView view = new OutputView { DataContext = output };
        view.Measure(new Size(400, 300));
        view.Arrange(new Rect(0, 0, 400, 300));
        view.UpdateLayout();
        System.Collections.Generic.List<OutputViewMode> chosen = new System.Collections.Generic.List<OutputViewMode>();
        output.ViewModeChosen += (_, mode) => chosen.Add(mode);

        // Act
        view.PreviewButton.IsChecked = true;

        // Assert
        Assert.That(chosen, Is.EqualTo(s_preview));
    }

    [Test]
    public void DataContext_OutputThatStartsAsSource_ShowsTheTextAndNoChoiceIsReported()
    {
        // Arrange
        OutputViewModel output = new OutputViewModel("Result", "<html/>", "html", OutputViewMode.Source);
        int chosen = 0;
        output.ViewModeChosen += (_, _) => chosen++;

        // Act
        OutputView view = new OutputView { DataContext = output };
        view.UpdateLayout();

        // Assert
        Assert.That(chosen, Is.EqualTo(0));
        Assert.That(view.Viewer.Visibility, Is.EqualTo(Visibility.Visible));
    }

    private static readonly OutputViewMode[] s_preview = { OutputViewMode.Preview };
}
