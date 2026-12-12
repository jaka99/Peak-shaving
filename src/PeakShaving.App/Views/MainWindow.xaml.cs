using System.Windows;

namespace PeakShaving.App.Views;

/// <summary>
/// Glavni prozor aplikacije (VIEW u MVVM-u). Po pravilima projekta code-behind sme da
/// sadrži samo crtanje ScottPlot grafika, jer ScottPlot ne podržava binding.
/// U fazi 0 je prazan; grafici se dodaju u fazi 6.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }
}
