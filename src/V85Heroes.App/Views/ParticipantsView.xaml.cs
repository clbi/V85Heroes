using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using V85Heroes.Core.Models;

namespace V85Heroes.App.Views;

public partial class ParticipantsView : UserControl
{
    public static readonly string[] Palette =
    {
        "#F59E0B", "#38BDF8", "#22C55E", "#EF4444", "#A78BFA", "#EC4899",
        "#14B8A6", "#F97316", "#84CC16", "#6366F1", "#EAB308", "#94A3B8",
    };

    private readonly List<ColorChoice> _colors = Palette.Select(c => new ColorChoice(c)).ToList();
    private Participant? _editing;

    public ParticipantsView()
    {
        InitializeComponent();
        ColorPicker.ItemsSource = _colors;
        ResetForm();
        Render();
    }

    private void Render()
    {
        var people = AppServices.Store.LoadParticipants();
        var withCoupons = AppServices.Store.LoadAllCoupons().Select(c => c.ParticipantId).ToHashSet();
        var couponCounts = AppServices.Store.LoadAllCoupons().GroupBy(c => c.ParticipantId).ToDictionary(g => g.Key, g => g.Count());
        EmptyText.Visibility = people.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        List.ItemsSource = people
            .OrderByDescending(p => p.Active).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => new
            {
                p.Id,
                p.Name,
                Brush = BrushFrom(p.Color),
                Opacity = p.Active ? 1.0 : 0.5,
                Details = string.Join(" · ", new[]
                {
                    p.Active ? null : "Inaktiv",
                    string.IsNullOrWhiteSpace(p.Email) ? null : p.Email,
                    $"{couponCounts.GetValueOrDefault(p.Id)} rader",
                }.Where(s => s is not null)),
                ToggleText = p.Active ? "Inaktivera" : "Aktivera",
                CanDelete = !withCoupons.Contains(p.Id),
            })
            .ToList();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0) { MessageText.Text = "Skriv ett namn."; return; }
        var people = AppServices.Store.LoadParticipants();
        if (people.Any(p => p.Id != _editing?.Id && string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase)))
        {
            MessageText.Text = "Det finns redan en deltagare med det namnet.";
            return;
        }

        var target = _editing is null ? new Participant() : people.First(p => p.Id == _editing.Id);
        target.Name = name;
        target.Email = EmailBox.Text.Trim();
        target.Color = _colors.FirstOrDefault(c => c.IsSelected)?.Hex ?? Palette[0];
        if (_editing is null) people.Add(target);
        AppServices.Store.SaveParticipants(people);
        MessageText.Text = _editing is null ? $"{name} är tillagd." : $"{name} är sparad.";
        ResetForm();
        Render();
        AppServices.NotifyDataChanged();
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        var p = Find(sender);
        if (p is null) return;
        _editing = p;
        NameBox.Text = p.Name;
        EmailBox.Text = p.Email;
        foreach (var c in _colors) c.IsSelected = string.Equals(c.Hex, p.Color, StringComparison.OrdinalIgnoreCase);
        EditTitle.Text = "Ändra " + p.Name;
        SaveButton.Content = "Spara";
        CancelButton.Visibility = Visibility.Visible;
        MessageText.Text = "";
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => ResetForm();

    private void Toggle_Click(object sender, RoutedEventArgs e) => Update(sender, p => p.Active = !p.Active);

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var p = Find(sender);
        if (p is null) return;
        if (MessageBox.Show($"Ta bort {p.Name}?", "V85 Heroes", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var people = AppServices.Store.LoadParticipants().Where(x => x.Id != p.Id);
        AppServices.Store.SaveParticipants(people);
        Render();
        AppServices.NotifyDataChanged();
    }

    private void Update(object sender, Action<Participant> change)
    {
        var id = (sender as FrameworkElement)?.Tag as Guid?;
        var people = AppServices.Store.LoadParticipants();
        var p = people.FirstOrDefault(x => x.Id == id);
        if (p is null) return;
        change(p);
        AppServices.Store.SaveParticipants(people);
        Render();
        AppServices.NotifyDataChanged();
    }

    private static Participant? Find(object sender)
    {
        var id = (sender as FrameworkElement)?.Tag as Guid?;
        return AppServices.Store.LoadParticipants().FirstOrDefault(p => p.Id == id);
    }

    private void ResetForm()
    {
        _editing = null;
        NameBox.Text = "";
        EmailBox.Text = "";
        EditTitle.Text = "Lägg till deltagare";
        SaveButton.Content = "Lägg till";
        CancelButton.Visibility = Visibility.Collapsed;
        // Föreslå en färg som ingen annan har.
        var used = AppServices.Store.LoadParticipants().Select(p => p.Color.ToUpperInvariant()).ToHashSet();
        var next = Palette.FirstOrDefault(c => !used.Contains(c)) ?? Palette[0];
        foreach (var c in _colors) c.IsSelected = c.Hex == next;
    }

    public static Brush BrushFrom(string hex)
    {
        try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }
        catch (FormatException) { return Brushes.Gray; }
    }

    public sealed class ColorChoice : INotifyPropertyChanged
    {
        private bool _isSelected;
        public ColorChoice(string hex) { Hex = hex; Brush = BrushFrom(hex); }
        public string Hex { get; }
        public Brush Brush { get; }
        public bool IsSelected
        {
            get => _isSelected;
            set { if (_isSelected != value) { _isSelected = value; PropertyChanged?.Invoke(this, new(nameof(IsSelected))); } }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
