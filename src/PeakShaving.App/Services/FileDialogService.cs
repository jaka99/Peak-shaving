using System.IO;
using Microsoft.Win32;

namespace PeakShaving.App.Services;

/// <summary>
/// Pravi Windows dijalog za otvaranje fajla (OpenFileDialog). Pravi ga App.xaml.cs i predaje
/// MainViewModel-u; jedino mesto u aplikaciji koje otvara dijalog.
/// </summary>
public sealed class FileDialogService : IFileDialogService
{
    public string? OpenFile(string title, string filter, string? initialDirectory)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = filter,
            InitialDirectory = initialDirectory is not null && Directory.Exists(initialDirectory) ? initialDirectory : "",
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
