using System.IO;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeakShaving.App.Services;
using PeakShaving.Core.Economics;
using PeakShaving.Core.IO;
using PeakShaving.Core.Models;

namespace PeakShaving.App.ViewModels;

/// <summary>
/// ViewModel glavnog prozora: drži parametre koje korisnik menja (sa proverom unosa), učitava
/// fajlove, pokreće simulaciju i poređenje granica i izlaže rezultate prozoru (grafici, tabele).
/// Ne računa ništa: parametre predaje jezgru (SimulationComparison, LimitSweep) i samo formatira
/// rezultate za prikaz. Pravi ga App.xaml.cs; MainWindow ga koristi kao DataContext.
/// </summary>
/// <remarks>
/// Nasleđuje ObservableValidator iz CommunityToolkit.Mvvm. To je ObservableObject (javlja prozoru
/// kada se svojstvo promeni — INotifyPropertyChanged) koji uz to proverava atribute kao [Range] i
/// javlja greške prozoru (INotifyDataErrorInfo), pa WPF sam prikaže poruku pored polja.
/// </remarks>
public sealed partial class MainViewModel : ObservableValidator
{
    // Profil kraći od ovoga ne obuhvata ceo obračunski mesec (najkraći mesec ima 28 dana).
    private static readonly TimeSpan BillingMonth = TimeSpan.FromDays(28);

    // Brojevi u prozoru: decimalna tačka (kao u fajlovima i u poljima za unos) i razmak za hiljade.
    private static readonly NumberFormatInfo DisplayFormat = new() { NumberDecimalSeparator = ".", NumberGroupSeparator = " " };

    private readonly IFileDialogService _dialogs;
    private readonly string _dataDirectory;

    /// <param name="dialogs">Dijalog za izbor fajla (u testovima lažni).</param>
    /// <param name="dataDirectory">Folder data/ sa scenarijima; dijalozi se otvaraju u njemu.</param>
    public MainViewModel(IFileDialogService dialogs, string dataDirectory)
    {
        _dialogs = dialogs;
        _dataDirectory = dataDirectory;

        // Kada se pojavi ili nestane greška u unosu, dugmad se ponovo pitaju da li smeju da rade.
        ErrorsChanged += (_, _) =>
        {
            RunSimulationCommand.NotifyCanExecuteChanged();
            CompareLimitsCommand.NotifyCanExecuteChanged();
        };
    }

    // ───────────────────────── Parametri ─────────────────────────
    //
    // [ObservableProperty] na polju _gridLimitKw generiše javno svojstvo GridLimitKw: getter vraća
    // polje, a setter ga menja i javlja prozoru (PropertyChanged) da osveži prikaz. Generiše i
    // prazne metode OnGridLimitKwChanged, koje možemo da dopišemo (vidi dole, kod stanja baterije).
    // [NotifyDataErrorInfo] znači: pri svakoj promeni proveri atribute provere ([Range] i sl.)
    // i javi prozoru grešku, koju WPF prikazuje pored polja.

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.001, double.MaxValue, ErrorMessage = "Granica mora biti veća od 0 kW.")]
    private double _gridLimitKw = 1150;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.001, double.MaxValue, ErrorMessage = "Kapacitet mora biti veći od 0 kWh.")]
    private double _batteryCapacityKwh = 500;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.0, 100.0, ErrorMessage = "Stanje napunjenosti mora biti između 0 i 100 %.")]
    [CustomValidation(typeof(MainViewModel), nameof(ValidateMinStateOfCharge))]
    private double _minStateOfChargePercent = 10;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.0, 100.0, ErrorMessage = "Stanje napunjenosti mora biti između 0 i 100 %.")]
    private double _maxStateOfChargePercent = 95;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.0, 100.0, ErrorMessage = "Stanje napunjenosti mora biti između 0 i 100 %.")]
    [CustomValidation(typeof(MainViewModel), nameof(ValidateInitialStateOfCharge))]
    private double _initialStateOfChargePercent = 95;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.0, double.MaxValue, ErrorMessage = "Snaga punjenja ne sme biti negativna.")]
    private double _maxChargePowerKw = 150;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.0, double.MaxValue, ErrorMessage = "Snaga pražnjenja ne sme biti negativna.")]
    private double _maxDischargePowerKw = 250;

    // η mora biti u (0, 1]; [Range] uključuje obe granice, pa je donja granica mali pozitivan broj.
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.0001, 1.0, ErrorMessage = "Stepen korisnosti mora biti veći od 0 i najviše 1.")]
    private double _chargeEfficiency = 0.95;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.0001, 1.0, ErrorMessage = "Stepen korisnosti mora biti veći od 0 i najviše 1.")]
    private double _dischargeEfficiency = 0.95;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.0, double.MaxValue, ErrorMessage = "Snaga agregata ne sme biti negativna.")]
    private double _generatorNominalPowerKw = 300;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.0, double.MaxValue, ErrorMessage = "Cena ne sme biti negativna.")]
    private double _demandPriceRsdPerKwMonth = 1000;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.0, double.MaxValue, ErrorMessage = "Cena ne sme biti negativna.")]
    private double _energyPriceRsdPerKwh = 15;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(0.0, double.MaxValue, ErrorMessage = "Cena ne sme biti negativna.")]
    private double _generatorPriceRsdPerKwh = 40;

    /// <summary>Granice za poređenje, odvojene tačkom-zarezom, npr. „1100; 1150; 1200".</summary>
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [CustomValidation(typeof(MainViewModel), nameof(ValidateGridLimits))]
    private string _gridLimitsText = "1100; 1150; 1200; 1250; 1300";

    // Kada se promeni najveće stanje, ponovo se proveravaju polja čija ispravnost od njega zavisi
    // (najmanje i početno stanje) — inače bi greška ostala prikazana i kada je ispravljena drugim poljem.
    partial void OnMaxStateOfChargePercentChanged(double value)
    {
        ValidateProperty(MinStateOfChargePercent, nameof(MinStateOfChargePercent));
        ValidateProperty(InitialStateOfChargePercent, nameof(InitialStateOfChargePercent));
    }

    partial void OnMinStateOfChargePercentChanged(double value) =>
        ValidateProperty(InitialStateOfChargePercent, nameof(InitialStateOfChargePercent));

    // Provere koje zavise od više polja. [CustomValidation] poziva ove metode; context.ObjectInstance je ovaj ViewModel.
    public static ValidationResult? ValidateMinStateOfCharge(double value, ValidationContext context) =>
        value < ((MainViewModel)context.ObjectInstance).MaxStateOfChargePercent
            ? ValidationResult.Success
            : new ValidationResult("Najmanje stanje mora biti manje od najvećeg.");

    public static ValidationResult? ValidateInitialStateOfCharge(double value, ValidationContext context)
    {
        var viewModel = (MainViewModel)context.ObjectInstance;
        return value >= viewModel.MinStateOfChargePercent && value <= viewModel.MaxStateOfChargePercent
            ? ValidationResult.Success
            : new ValidationResult("Početno stanje mora biti između najmanjeg i najvećeg.");
    }

    public static ValidationResult? ValidateGridLimits(string value, ValidationContext context) =>
        TryParseGridLimits(value) is not null
            ? ValidationResult.Success
            : new ValidationResult("Unesi granice veće od 0, odvojene sa „;\" (npr. 1100; 1150; 1200).");

    // ───────────────────────── Učitani podaci ─────────────────────────

    // [NotifyCanExecuteChangedFor]: kada se svojstvo promeni, dugme „Pokreni" se ponovo pita da li sme da radi.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunSimulationCommand))]
    [NotifyCanExecuteChangedFor(nameof(CompareLimitsCommand))]
    private LoadProfile? _profile;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunSimulationCommand))]
    [NotifyCanExecuteChangedFor(nameof(CompareLimitsCommand))]
    private NetworkModel? _network;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClearTariffCommand))]
    private IReadOnlyList<double>? _tariff;

    [ObservableProperty] private string _scenarioName = "Nijedan scenario nije učitan";
    [ObservableProperty] private string _scenarioDescription = "Učitaj scenario, ili profil i mrežu posebno.";
    [ObservableProperty] private string _profileInfo = "nije učitan";
    [ObservableProperty] private string _networkInfo = "nije učitana";
    [ObservableProperty] private string _tariffInfo = "nema — jedinstvena cena energije";
    [ObservableProperty] private string _statusMessage = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunSimulationCommand))]
    [NotifyCanExecuteChangedFor(nameof(CompareLimitsCommand))]
    private bool _isBusy;

    // ───────────────────────── Rezultati ─────────────────────────

    /// <summary>Rezultat poslednje simulacije; kada se promeni, prozor ponovo crta grafike.</summary>
    [ObservableProperty] private ComparisonResult? _result;

    /// <summary>Petnaestominutni proseci snage iz mreže sa upravljanjem (za grafik).</summary>
    [ObservableProperty] private IReadOnlyList<DemandInterval> _demandIntervals = [];

    /// <summary>Petnaestominutni proseci snage iz mreže bez upravljanja (za grafik).</summary>
    [ObservableProperty] private IReadOnlyList<DemandInterval> _demandIntervalsWithoutControl = [];

    /// <summary>Stanje napunjenosti baterije [%] na kraju svakog koraka sa upravljanjem (za grafik).</summary>
    [ObservableProperty] private IReadOnlyList<double> _stateOfChargeSeriesPercent = [];

    /// <summary>Najmanje i najveće dozvoljeno stanje [%] iz poslednje simulacije (linije na grafiku).</summary>
    [ObservableProperty] private double _resultMinStateOfChargePercent;
    [ObservableProperty] private double _resultMaxStateOfChargePercent;

    [ObservableProperty] private IReadOnlyList<IndicatorRow> _indicators = [];
    [ObservableProperty] private IReadOnlyList<ExceedanceRow> _exceedances = [];

    /// <summary>Napomena za profil kraći od mesec dana: ušteda na snazi je tada računata kao da taj period određuje obračunsku snagu meseca. Inače null.</summary>
    [ObservableProperty] private string? _shortProfileNotice;

    /// <summary>Rezultat poslednjeg poređenja granica; kada se promeni, prozor crta grafik poređenja.</summary>
    [ObservableProperty] private IReadOnlyList<LimitSweepPoint> _sweepPoints = [];
    [ObservableProperty] private IReadOnlyList<LimitRow> _sweepRows = [];

    // ───────────────────────── Učitavanje ─────────────────────────
    //
    // [RelayCommand] na metodi LoadScenario generiše svojstvo LoadScenarioCommand (ICommand), za koje
    // se dugme u XAML-u veže: Command="{Binding LoadScenarioCommand}". Za asinhronu metodu
    // (RunSimulationAsync) generiše RunSimulationCommand koji ne dozvoljava dva istovremena pokretanja.
    // CanExecute = nameof(...) navodi metodu koja kaže da li je dugme dostupno.

    [RelayCommand]
    private void LoadScenario()
    {
        string? path = _dialogs.OpenFile("Učitaj scenario", "Scenario (*.json)|*.json", Path.Combine(_dataDirectory, "scenarios"));
        if (path is null)
            return;

        Scenario scenario;
        try
        {
            scenario = ScenarioReader.ReadFromFile(path);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            StatusMessage = ex.Message;
            return;
        }

        var parameters = scenario.Parameters;
        var battery = parameters.Battery;

        GridLimitKw = parameters.GridLimitKw;
        BatteryCapacityKwh = battery.CapacityKwh;
        // Fajl čuva energije u kWh, a prozor prikazuje stanje napunjenosti u % kapaciteta.
        MinStateOfChargePercent = StateOfCharge.ToPercent(battery.MinEnergyKwh, battery.CapacityKwh);
        MaxStateOfChargePercent = StateOfCharge.ToPercent(battery.MaxEnergyKwh, battery.CapacityKwh);
        InitialStateOfChargePercent = StateOfCharge.ToPercent(battery.InitialEnergyKwh, battery.CapacityKwh);
        MaxChargePowerKw = battery.MaxChargePowerKw;
        MaxDischargePowerKw = battery.MaxDischargePowerKw;
        ChargeEfficiency = battery.ChargeEfficiency;
        DischargeEfficiency = battery.DischargeEfficiency;
        GeneratorNominalPowerKw = parameters.Generator.NominalPowerKw;
        DemandPriceRsdPerKwMonth = parameters.Prices.DemandPriceRsdPerKwMonth;
        EnergyPriceRsdPerKwh = parameters.Prices.EnergyPriceRsdPerKwh;
        GeneratorPriceRsdPerKwh = parameters.Prices.GeneratorPriceRsdPerKwh;
        if (scenario.GridLimitsKw is { } limits)
            GridLimitsText = string.Join("; ", limits.Select(limit => limit.ToString(CultureInfo.InvariantCulture)));

        SetProfile(scenario.Profile);
        SetNetwork(scenario.Network);
        SetTariff(parameters.Prices.HourlyEnergyPricesRsdPerKwh);
        ScenarioName = scenario.Name;
        ScenarioDescription = scenario.Description;

        // Polja su postavljena jedno po jedno, pa se na kraju sve proveri još jednom zajedno.
        ValidateAllProperties();
        ClearResults();
        StatusMessage = $"Učitan scenario: {Path.GetFileName(path)}";
    }

    [RelayCommand]
    private void LoadProfile()
    {
        if (TryLoad("Učitaj profil opterećenja", "Profil (*.csv)|*.csv", Path.Combine(_dataDirectory, "profiles"),
                CsvProfileReader.ReadFromFile, out var profile))
        {
            SetProfile(profile);
            MarkFilesLoadedManually();
        }
    }

    [RelayCommand]
    private void LoadNetwork()
    {
        if (TryLoad("Učitaj mrežu", "Mreža (*.json)|*.json", _dataDirectory, NetworkReader.ReadFromFile, out var network))
        {
            SetNetwork(network);
            MarkFilesLoadedManually();
        }
    }

    [RelayCommand]
    private void LoadTariff()
    {
        if (TryLoad("Učitaj tarifu", "Tarifa (*.csv)|*.csv", _dataDirectory, TariffReader.ReadFromFile, out var tariff))
            SetTariff(tariff);
    }

    [RelayCommand(CanExecute = nameof(CanClearTariff))]
    private void ClearTariff() => SetTariff(null);

    private bool CanClearTariff() => Tariff is not null;

    // Zajednički deo učitavanja: dijalog, čitanje i prikaz greške. Greška u fajlu se samo prikaže;
    // prethodno učitani podaci ostaju.
    private bool TryLoad<T>(string title, string filter, string initialDirectory, Func<string, T> read, out T value)
    {
        value = default!;
        string? path = _dialogs.OpenFile(title, filter, initialDirectory);
        if (path is null)
            return false;

        try
        {
            value = read(path);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            StatusMessage = ex.Message;
            return false;
        }

        ClearResults();
        StatusMessage = $"Učitan fajl: {Path.GetFileName(path)}";
        return true;
    }

    private void SetProfile(LoadProfile profile)
    {
        Profile = profile;
        var samples = profile.Samples;
        ProfileInfo = $"{samples.Count} tačaka, korak {profile.TimeStepHours * 60:0.##} min, " +
                      $"{samples[0].Timestamp:dd.MM.yyyy.} – {samples[^1].Timestamp:dd.MM.yyyy.}";
    }

    private void SetNetwork(NetworkModel network)
    {
        Network = network;
        NetworkInfo = $"{network.Nodes.Count} čvorova, U0 = {Number(network.RootVoltageKv, 1)} kV";
    }

    private void SetTariff(IReadOnlyList<double>? tariff)
    {
        Tariff = tariff;
        TariffInfo = tariff is null
            ? "nema — jedinstvena cena energije"
            : $"po satu, od {Number(tariff.Min(), 2)} do {Number(tariff.Max(), 2)} din/kWh";
    }

    private void MarkFilesLoadedManually()
    {
        ScenarioName = "Ručno učitani fajlovi";
        ScenarioDescription = "Profil, mreža i parametri nisu iz istog scenarija.";
    }

    // ───────────────────────── Parametri za jezgro ─────────────────────────

    /// <summary>Pravi parametre simulacije od vrednosti u poljima; stanje baterije se preračunava iz % u kWh.</summary>
    public SimulationParameters BuildParameters() => new()
    {
        GridLimitKw = GridLimitKw,
        Battery = new BatteryParameters
        {
            CapacityKwh = BatteryCapacityKwh,
            MinEnergyKwh = StateOfCharge.ToEnergyKwh(MinStateOfChargePercent, BatteryCapacityKwh),
            MaxEnergyKwh = StateOfCharge.ToEnergyKwh(MaxStateOfChargePercent, BatteryCapacityKwh),
            InitialEnergyKwh = StateOfCharge.ToEnergyKwh(InitialStateOfChargePercent, BatteryCapacityKwh),
            MaxChargePowerKw = MaxChargePowerKw,
            MaxDischargePowerKw = MaxDischargePowerKw,
            ChargeEfficiency = ChargeEfficiency,
            DischargeEfficiency = DischargeEfficiency,
        },
        Generator = new GeneratorParameters { NominalPowerKw = GeneratorNominalPowerKw },
        Prices = new PriceParameters
        {
            DemandPriceRsdPerKwMonth = DemandPriceRsdPerKwMonth,
            EnergyPriceRsdPerKwh = EnergyPriceRsdPerKwh,
            GeneratorPriceRsdPerKwh = GeneratorPriceRsdPerKwh,
            HourlyEnergyPricesRsdPerKwh = Tariff,
        },
    };

    /// <summary>Granice iz polja za poređenje [kW].</summary>
    /// <exception cref="FormatException">Tekst nije ispravna lista granica.</exception>
    public IReadOnlyList<double> ParseGridLimits() =>
        TryParseGridLimits(GridLimitsText) ?? throw new FormatException("Lista granica nije ispravna.");

    // Granice su odvojene sa „;". Decimalni separator može biti tačka ili zarez (1150.5 ili 1150,5),
    // jer zarez ovde ne može da se pomeša sa separatorom liste. Vraća null ako tekst nije ispravan.
    private static List<double>? TryParseGridLimits(string? text)
    {
        var parts = (text ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return null;

        var limits = new List<double>();
        foreach (string part in parts)
        {
            if (!double.TryParse(part.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double limit)
                || !double.IsFinite(limit) || limit <= 0)
                return null;
            limits.Add(limit);
        }
        return limits;
    }

    // Greške u parametrima simulacije; greška u listi granica ne blokira običnu simulaciju.
    private bool HasParameterErrors =>
        GetErrors(null).Any(error => !error.MemberNames.Contains(nameof(GridLimitsText)));

    // ───────────────────────── Simulacija ─────────────────────────

    private bool CanRunSimulation() => !IsBusy && Profile is not null && Network is not null && !HasParameterErrors;

    private bool CanCompareLimits() => CanRunSimulation() && !GetErrors(nameof(GridLimitsText)).Any();

    [RelayCommand(CanExecute = nameof(CanRunSimulation))]
    private async Task RunSimulationAsync()
    {
        var profile = Profile!;
        var network = Network!;
        var parameters = BuildParameters();

        IsBusy = true;
        StatusMessage = "Simulacija je u toku…";
        try
        {
            // Task.Run: proračun ide u pozadinskoj niti, da prozor ne zamrzne dok traje (mesec = 2880 koraka).
            // Posle await se nastavlja u niti prozora, pa se rezultati smeju postaviti u svojstva.
            var (result, withControl, withoutControl) = await Task.Run(() =>
            {
                var comparison = SimulationComparison.Run(profile, network, parameters);
                return (comparison,
                        DemandCalculator.ComputeIntervalAverages(comparison.WithControl),
                        DemandCalculator.ComputeIntervalAverages(comparison.WithoutControl));
            });

            var battery = parameters.Battery;
            DemandIntervals = withControl;
            DemandIntervalsWithoutControl = withoutControl;
            StateOfChargeSeriesPercent = result.WithControl.Steps
                .Select(step => StateOfCharge.ToPercent(step.BatteryEnergyKwh, battery.CapacityKwh)).ToList();
            ResultMinStateOfChargePercent = StateOfCharge.ToPercent(battery.MinEnergyKwh, battery.CapacityKwh);
            ResultMaxStateOfChargePercent = StateOfCharge.ToPercent(battery.MaxEnergyKwh, battery.CapacityKwh);
            Indicators = CreateIndicatorRows(result.Summary);
            Exceedances = result.Summary.Exceedances.Select(CreateExceedanceRow).ToList();
            ShortProfileNotice = CreateShortProfileNotice(profile);
            Result = result;   // poslednje, jer prozor na ovu promenu crta grafike i čita ostala svojstva
            StatusMessage = $"Simulacija završena: {profile.Samples.Count} koraka, " +
                            $"neto ušteda {Number(result.Summary.Savings.NetSavingsRsd, 0)} din.";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // Npr. tokovi snaga ne konvergiraju jer je opterećenje preveliko za mrežu.
            StatusMessage = $"Simulacija nije uspela: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCompareLimits))]
    private async Task CompareLimitsAsync()
    {
        var profile = Profile!;
        var network = Network!;
        var parameters = BuildParameters();
        var limits = ParseGridLimits();

        IsBusy = true;
        StatusMessage = $"Poređenje {limits.Count} granica je u toku…";
        try
        {
            var points = await Task.Run(() => LimitSweep.Run(profile, network, parameters, limits));

            SweepRows = points.Select(CreateLimitRow).ToList();
            SweepPoints = points;
            var best = points.MaxBy(point => point.Summary.Savings.NetSavingsRsd)!;
            StatusMessage = $"Poređenje završeno. Najveća neto ušteda: {Number(best.Summary.Savings.NetSavingsRsd, 0)} din " +
                            $"pri granici {Number(best.GridLimitKw, 0)} kW.";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            StatusMessage = $"Poređenje nije uspelo: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    // Stari rezultati se brišu kada se učitaju novi podaci, da grafici ne bi prikazivali drugi profil.
    // Pri promeni parametara ostaju, da bi mogli da se uporede sa sledećim pokretanjem (what-if).
    private void ClearResults()
    {
        DemandIntervals = [];
        DemandIntervalsWithoutControl = [];
        StateOfChargeSeriesPercent = [];
        Indicators = [];
        Exceedances = [];
        ShortProfileNotice = null;
        SweepRows = [];
        SweepPoints = [];
        Result = null;
    }

    // ───────────────────────── Formatiranje za prikaz ─────────────────────────

    private static string Number(double value, int decimals) =>
        value.ToString("N" + decimals.ToString(CultureInfo.InvariantCulture), DisplayFormat);

    private static List<IndicatorRow> CreateIndicatorRows(SimulationSummary summary)
    {
        var without = summary.WithoutControl;
        var with = summary.WithControl;
        var savings = summary.Savings;

        IndicatorRow Row(string name, Func<ScenarioIndicators, double> value, int decimals) =>
            new(name, Number(value(without), decimals), Number(value(with), decimals));

        IndicatorRow Count(string name, Func<ScenarioIndicators, int> value) =>
            new(name, value(without).ToString(CultureInfo.InvariantCulture), value(with).ToString(CultureInfo.InvariantCulture));

        return
        [
            Row("Obračunska snaga [kW]", i => i.BillingDemandKw, 2),
            Row("Energija iz mreže [kWh]", i => i.GridEnergyKwh, 1),
            Row("Trošak energije iz mreže [din]", i => i.EnergyCostRsd, 0),
            Count("Broj prekoračenja", i => i.ExceedanceCount),
            Row("Ukupno trajanje prekoračenja [h]", i => i.ExceedanceDurationHours, 2),
            Count("Broj nepokrivenih prekoračenja", i => i.UncoveredExceedanceCount),
            Row("Energija isporučena iz baterije [kWh]", i => i.BatteryDischargedEnergyKwh, 1),
            Row("Energija za punjenje baterije [kWh]", i => i.BatteryChargedEnergyKwh, 1),
            Row("Gubici u bateriji [kWh]", i => i.BatteryLossKwh, 1),
            Row("Energija agregata [kWh]", i => i.GeneratorEnergyKwh, 1),
            Count("Broj angažovanja agregata", i => i.GeneratorStartCount),
            Row("Gubici u vodovima [kWh]", i => i.LineLossKwh, 1),
            new("Trošak obračunske snage [din]", Number(savings.DemandCostWithoutControlRsd, 0), Number(savings.DemandCostWithControlRsd, 0)),
            new("Ušteda na obračunskoj snazi [din]", "", Number(savings.DemandCostSavingsRsd, 0)),
            new("Ušteda na energiji iz mreže [din]", "", Number(savings.EnergyCostSavingsRsd, 0)),
            new("Trošak agregata [din]", "", Number(savings.GeneratorCostRsd, 0)),
            new("NETO UŠTEDA [din]", "", Number(savings.NetSavingsRsd, 0)),
        ];
    }

    private static ExceedanceRow CreateExceedanceRow(ExceedanceEvent exceedance) => new(
        Start: exceedance.Start.ToString("dd.MM.yyyy. HH:mm", CultureInfo.InvariantCulture),
        Duration: $"{Number(exceedance.DurationHours, 2)} h",
        MaxExcess: $"{Number(exceedance.MaxExcessKw, 1)} kW",
        BatteryEnergy: $"{Number(exceedance.BatteryEnergyAtStartKwh, 1)} kWh",
        StateOfCharge: $"{Number(exceedance.BatteryStateOfChargeAtStartPercent, 1)} %",
        Covered: exceedance.IsCovered ? "da" : "NE");

    private static LimitRow CreateLimitRow(LimitSweepPoint point)
    {
        var summary = point.Summary;
        return new LimitRow(
            GridLimit: Number(point.GridLimitKw, 0),
            BillingDemand: Number(summary.WithControl.BillingDemandKw, 1),
            ExceedanceCount: summary.WithoutControl.ExceedanceCount.ToString(CultureInfo.InvariantCulture),
            UncoveredCount: summary.WithControl.UncoveredExceedanceCount.ToString(CultureInfo.InvariantCulture),
            DemandSavings: Number(summary.Savings.DemandCostSavingsRsd, 0),
            EnergySavings: Number(summary.Savings.EnergyCostSavingsRsd, 0),
            GeneratorCost: Number(summary.Savings.GeneratorCostRsd, 0),
            NetSavings: Number(summary.Savings.NetSavingsRsd, 0));
    }

    // Cena obračunske snage je mesečna, a primenjuje se jednom za ceo simulirani period.
    // Za profil kraći od mesec dana to znači: „kao da ovaj period određuje obračunsku snagu celog meseca".
    private static string? CreateShortProfileNotice(LoadProfile profile)
    {
        var duration = TimeSpan.FromHours(profile.Samples.Count * profile.TimeStepHours);
        return duration < BillingMonth
            ? $"Napomena: profil traje {Number(duration.TotalDays, 1)} dana, kraće od obračunskog meseca. Ušteda na " +
              "obračunskoj snazi računata je kao da ovaj period određuje obračunsku snagu celog meseca."
            : null;
    }
}
