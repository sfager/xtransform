using System.Collections.Generic;
using NUnit.Framework;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class MainViewModelTests
{
    [Test]
    public void Constructor_NewInstance_StatusIsReady()
    {
        // Arrange / Act
        MainViewModel viewModel = new MainViewModel();

        // Assert
        Assert.That(viewModel.Status, Is.EqualTo("Ready"));
        Assert.That(viewModel.Title, Is.EqualTo("XTransform IDE"));
    }

    [Test]
    public void Status_Changed_RaisesPropertyChanged()
    {
        // Arrange
        MainViewModel viewModel = new MainViewModel();
        List<string?> raised = new List<string?>();
        viewModel.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        // Act
        viewModel.Status = "Working";

        // Assert
        Assert.That(raised, Is.EqualTo(new[] { nameof(MainViewModel.Status) }));
    }
}
