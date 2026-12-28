namespace PeakShaving.App.Services;

/// <summary>
/// Izbor fajla za otvaranje. ViewModel ne otvara prozore sam, nego traži putanju preko ovog
/// interfejsa: u aplikaciji to je pravi Windows dijalog (FileDialogService), a u testovima
/// lažni dijalog koji vraća unapred zadatu putanju. Tako ViewModel može da se testira bez prozora.
/// </summary>
public interface IFileDialogService
{
    /// <param name="title">Naslov dijaloga.</param>
    /// <param name="filter">Filter tipova fajlova, npr. „CSV fajlovi (*.csv)|*.csv".</param>
    /// <param name="initialDirectory">Folder u kome se dijalog otvara, ili null.</param>
    /// <returns>Izabrana putanja, ili null ako je korisnik odustao.</returns>
    string? OpenFile(string title, string filter, string? initialDirectory);
}
