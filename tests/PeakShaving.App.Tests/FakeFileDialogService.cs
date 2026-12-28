using PeakShaving.App.Services;

namespace PeakShaving.App.Tests;

/// <summary>
/// Lažni dijalog za testove: umesto da otvori prozor, vraća putanju koju je test unapred zadao
/// (ili null, kao da je korisnik kliknuo „Otkaži"). Pamti i poslednji naslov i početni folder.
/// </summary>
internal sealed class FakeFileDialogService : IFileDialogService
{
    public string? NextPath { get; set; }

    public string? LastInitialDirectory { get; private set; }

    public string? OpenFile(string title, string filter, string? initialDirectory)
    {
        LastInitialDirectory = initialDirectory;
        return NextPath;
    }
}
