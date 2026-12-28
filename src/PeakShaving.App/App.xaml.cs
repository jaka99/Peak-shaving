using System.IO;
using System.Windows;
using PeakShaving.App.Services;
using PeakShaving.App.ViewModels;
using PeakShaving.App.Views;

namespace PeakShaving.App;

/// <summary>
/// Ulazna tačka WPF aplikacije. Pri pokretanju pravi ViewModel (sa pravim dijalogom za fajlove i
/// folderom data/ koji se pri buildu kopira uz aplikaciju) i otvara glavni prozor sa njim.
/// Ovo je jedino mesto gde se delovi aplikacije povezuju.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string dataDirectory = Path.Combine(AppContext.BaseDirectory, "data");
        var viewModel = new MainViewModel(new FileDialogService(), dataDirectory);
        new MainWindow(viewModel).Show();
    }
}
