using System;
using System.Globalization;
using System.Windows.Data;

namespace XTransform.Ide.Views;

/// <summary>True when the value is <see langword="null"/>; used to colour the status red while an error is showing.</summary>
internal sealed class NullToBooleanConverter : IValueConverter
{
    /// <summary>The shared instance.</summary>
    public static NullToBooleanConverter Instance { get; } = new NullToBooleanConverter();

    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is null;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
