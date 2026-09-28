using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using NightBloom.Localization;
using NightBloom.Models;
using NightBloom.Interop;
using Microsoft.Win32;

namespace NightBloom;

public partial class ProfileDialog : Window, INotifyPropertyChanged
{
    private string? _errorMessage;

    public ProfileDialog(GameProfile profile, IEnumerable<DisplayInfo> displays, bool isNew)
    {
        Profile = profile;
        Displays = new ObservableCollection<DisplayInfo>(displays);
        HeaderTitle = isNew || string.IsNullOrWhiteSpace(profile.DisplayName) ? Loc.T("Profile.New") : Loc.F("Profile.EditTitle", profile.DisplayName);
        SaveText = Loc.T(isNew ? "Profile.Add" : "Profile.Save");
        InitializeComponent();
        DataContext = this;
        SourceInitialized += (_, _) => WindowTheme.EnableDarkTitleBar(this);
        Loaded += (_, _) => { NameBox.Focus(); NameBox.SelectAll(); };
        Profile.PropertyChanged += (_, _) => ErrorMessage = null;
    }

    public GameProfile Profile { get; }
    public string HeaderTitle { get; }
    public string SaveText { get; }
    public ObservableCollection<DisplayInfo> Displays { get; }
    public string? ErrorMessage { get => _errorMessage; private set { _errorMessage = value; OnPropertyChanged(); } }
    public event PropertyChangedEventHandler? PropertyChanged;

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Filter = Loc.T("Picker.Filter"), CheckFileExists = true };
        if (picker.ShowDialog(this) != true) return;
        Profile.ExecutablePath = Path.GetFullPath(picker.FileName);
        if (string.IsNullOrWhiteSpace(Profile.DisplayName)) Profile.DisplayName = Path.GetFileNameWithoutExtension(picker.FileName);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var errors = GameProfileValidator.Validate(Profile);
        if (errors.Count > 0) { ErrorMessage = string.Join(Environment.NewLine, errors); return; }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
}
