using System.Windows;
using System.Windows.Controls;

namespace V85Heroes.App.Views;

/// <summary>Tillfällig sida för funktioner som inte är byggda än.</summary>
public sealed class PlaceholderView : StackPanel
{
    public PlaceholderView(string title, string text)
    {
        Children.Add(new TextBlock { Text = title, Style = (Style)Application.Current.FindResource("H1") });
        Children.Add(new TextBlock { Text = text, Style = (Style)Application.Current.FindResource("Muted"), TextWrapping = TextWrapping.Wrap });
    }
}
