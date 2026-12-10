using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using V85Heroes.Core.Models;

namespace V85Heroes.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        var s = AppServices.Settings;
        GroupNameBox.Text = s.GroupName;
        V75Check.IsChecked = s.GameTypes.Contains(GameTypes.V75);
        V85Check.IsChecked = s.GameTypes.Contains(GameTypes.V85);
        V75PriceBox.Text = s.RowPriceFor(GameTypes.V75).ToString("0.00", Formatting.Sv);
        V85PriceBox.Text = s.RowPriceFor(GameTypes.V85).ToString("0.00", Formatting.Sv);
        PollingCheck.IsChecked = s.PollingEnabled;
        DataPathText.Text = "Allt sparas i " + AppServices.Store.Root;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!TryPrice(V75PriceBox.Text, out var v75) || !TryPrice(V85PriceBox.Text, out var v85))
        {
            SavedText.Text = "Radpriset måste vara ett belopp, t.ex. 0,60";
            return;
        }
        var s = AppServices.Settings;
        s.GroupName = string.IsNullOrWhiteSpace(GroupNameBox.Text) ? "V85 Heroes" : GroupNameBox.Text.Trim();
        s.RowPrices[GameTypes.V75] = v75;
        s.RowPrices[GameTypes.V85] = v85;
        s.GameTypes = new List<string>();
        if (V75Check.IsChecked == true) s.GameTypes.Add(GameTypes.V75);
        if (V85Check.IsChecked == true) s.GameTypes.Add(GameTypes.V85);
        s.PollingEnabled = PollingCheck.IsChecked == true;
        AppServices.SaveSettings();
        SavedText.Text = "Sparat " + DateTime.Now.ToString("HH:mm:ss");
    }

    private static bool TryPrice(string text, out decimal value) =>
        decimal.TryParse(text.Replace('.', ','), NumberStyles.Number, Formatting.Sv, out value) && value > 0;

    private void OpenData_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{AppServices.Store.Root}\"") { UseShellExecute = true });
}
