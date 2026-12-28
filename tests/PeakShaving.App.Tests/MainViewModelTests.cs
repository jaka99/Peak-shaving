using System.IO;
using PeakShaving.App.ViewModels;

namespace PeakShaving.App.Tests;

/// <summary>
/// Testovi MainViewModel-a: provera unosa, pravljenje parametara iz polja (uz preračunavanje %
/// u kWh), učitavanje fajlova i pokretanje simulacije i poređenja granica nad fajlovima iz data/.
/// Očekivani brojevi su isti kao u testovima scenarija u Core.
/// </summary>
public class MainViewModelTests
{
    private static readonly string DataDirectory = Path.Combine(AppContext.BaseDirectory, "data");

    private readonly FakeFileDialogService _dialogs = new();

    private MainViewModel CreateViewModel() => new(_dialogs, DataDirectory);

    private MainViewModel WithScenario(string fileName)
    {
        var viewModel = CreateViewModel();
        _dialogs.NextPath = Path.Combine(DataDirectory, "scenarios", fileName);
        viewModel.LoadScenarioCommand.Execute(null);
        return viewModel;
    }

    [Fact]
    public void Defaults_AreValid_AndBatteryPercentagesBecomeKwh()
    {
        var viewModel = CreateViewModel();

        Assert.False(viewModel.HasErrors);

        // Podrazumevano: C = 500 kWh, SoC 10 % / 95 % / 95 %  →  50 / 475 / 475 kWh
        var parameters = viewModel.BuildParameters();
        Assert.Equal(500, parameters.Battery.CapacityKwh);
        Assert.Equal(50, parameters.Battery.MinEnergyKwh, precision: 9);
        Assert.Equal(475, parameters.Battery.MaxEnergyKwh, precision: 9);
        Assert.Equal(475, parameters.Battery.InitialEnergyKwh, precision: 9);
        Assert.Equal(1150, parameters.GridLimitKw);
        Assert.Null(parameters.Prices.HourlyEnergyPricesRsdPerKwh);
    }

    [Fact]
    public void WithoutProfileAndNetwork_RunIsDisabled()
    {
        var viewModel = CreateViewModel();

        Assert.False(viewModel.RunSimulationCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(nameof(MainViewModel.ChargeEfficiency), 1.2)]
    [InlineData(nameof(MainViewModel.DischargeEfficiency), 0.0)]
    [InlineData(nameof(MainViewModel.BatteryCapacityKwh), 0.0)]
    [InlineData(nameof(MainViewModel.GridLimitKw), -5.0)]
    [InlineData(nameof(MainViewModel.MaxChargePowerKw), -1.0)]
    [InlineData(nameof(MainViewModel.GeneratorNominalPowerKw), -1.0)]
    [InlineData(nameof(MainViewModel.EnergyPriceRsdPerKwh), -1.0)]
    [InlineData(nameof(MainViewModel.MaxStateOfChargePercent), 101.0)]
    public void InvalidValue_ShowsErrorAndDisablesRun(string propertyName, double value)
    {
        var viewModel = WithScenario("1-typical-day.json");
        Assert.True(viewModel.RunSimulationCommand.CanExecute(null));

        typeof(MainViewModel).GetProperty(propertyName)!.SetValue(viewModel, value);

        Assert.True(viewModel.HasErrors);
        Assert.NotEmpty(viewModel.GetErrors(propertyName));
        Assert.False(viewModel.RunSimulationCommand.CanExecute(null));
    }

    [Fact]
    public void MinimumAboveMaximum_IsError_UntilCorrected()
    {
        var viewModel = CreateViewModel();

        // Najveće stanje 9 % je ispod najmanjeg (10 %): greška se javlja na polju za najmanje
        // stanje, iako je menjano drugo polje, i na početnom stanju (95 % nije između 10 i 9 %).
        viewModel.MaxStateOfChargePercent = 9;
        Assert.NotEmpty(viewModel.GetErrors(nameof(MainViewModel.MinStateOfChargePercent)));
        Assert.NotEmpty(viewModel.GetErrors(nameof(MainViewModel.InitialStateOfChargePercent)));

        // Vraćanjem vrednosti nestaju sve greške.
        viewModel.MaxStateOfChargePercent = 95;
        Assert.False(viewModel.HasErrors);
    }

    [Fact]
    public void InitialOutsideLimits_IsError()
    {
        var viewModel = CreateViewModel();

        viewModel.InitialStateOfChargePercent = 5;   // ispod E_min = 10 %

        Assert.NotEmpty(viewModel.GetErrors(nameof(MainViewModel.InitialStateOfChargePercent)));
    }

    [Fact]
    public void LoadScenario_FillsAllFields()
    {
        var viewModel = WithScenario("3-insufficient-battery.json");

        // Scenario 3: C = 200 kWh, E_min = 20, E_max = 190, E₀ = 190 kWh → 10 %, 95 %, 95 %
        Assert.Equal("3. Nedovoljan kapacitet i snaga baterije", viewModel.ScenarioName);
        Assert.Equal(1150, viewModel.GridLimitKw);
        Assert.Equal(200, viewModel.BatteryCapacityKwh);
        Assert.Equal(10, viewModel.MinStateOfChargePercent, precision: 9);
        Assert.Equal(95, viewModel.MaxStateOfChargePercent, precision: 9);
        Assert.Equal(95, viewModel.InitialStateOfChargePercent, precision: 9);
        Assert.Equal(100, viewModel.MaxDischargePowerKw);
        Assert.Equal(100, viewModel.GeneratorNominalPowerKw);
        Assert.NotNull(viewModel.Profile);
        Assert.NotNull(viewModel.Network);
        Assert.Null(viewModel.Tariff);
        Assert.Equal(Path.Combine(DataDirectory, "scenarios"), _dialogs.LastInitialDirectory);
    }

    [Fact]
    public async Task RunScenario1_GivesSameResultAsCore()
    {
        var viewModel = WithScenario("1-typical-day.json");

        await viewModel.RunSimulationCommand.ExecuteAsync(null);

        var summary = viewModel.Result!.Summary;
        Assert.Equal(1292.97, summary.WithoutControl.BillingDemandKw, tolerance: 0.01);
        Assert.Equal(1150.0, summary.WithControl.BillingDemandKw, tolerance: 0.01);
        Assert.NotEmpty(viewModel.Indicators);
        Assert.Single(viewModel.Exceedances);
        Assert.Equal(96, viewModel.DemandIntervals.Count);       // 1 dan = 96 petnaestominutnih intervala

        // Profil od jednog dana: ušteda na snazi je računata kao da taj dan određuje ceo mesec.
        Assert.NotNull(viewModel.ShortProfileNotice);
    }

    [Fact]
    public async Task RunMonthScenario_HasNoShortProfileNotice_AndUsesTariff()
    {
        var viewModel = WithScenario("4-month-close-peaks.json");
        Assert.NotNull(viewModel.Tariff);

        await viewModel.RunSimulationCommand.ExecuteAsync(null);

        Assert.Null(viewModel.ShortProfileNotice);
        Assert.Equal(1, viewModel.Result!.Summary.WithControl.UncoveredExceedanceCount);
    }

    [Fact]
    public async Task ChangedParameter_IsUsedOnNextRun()
    {
        var viewModel = WithScenario("1-typical-day.json");

        viewModel.GridLimitKw = 1200;
        await viewModel.RunSimulationCommand.ExecuteAsync(null);

        Assert.Equal(1200, viewModel.Result!.WithControl.Parameters.GridLimitKw);
        Assert.Equal(1200.0, viewModel.Result.Summary.WithControl.BillingDemandKw, tolerance: 0.01);
    }

    [Fact]
    public async Task CompareLimits_Scenario5_FillsTableInGivenOrder()
    {
        var viewModel = WithScenario("5-limit-sweep.json");
        Assert.Equal("1100; 1150; 1200; 1250; 1300; 1400", viewModel.GridLimitsText);

        await viewModel.CompareLimitsCommand.ExecuteAsync(null);

        Assert.Equal([1100.0, 1150.0, 1200.0, 1250.0, 1300.0, 1400.0], viewModel.SweepPoints.Select(p => p.GridLimitKw));
        Assert.Equal(6, viewModel.SweepRows.Count);

        // Najveća neto ušteda je pri granici 1200 kW (scenario 5).
        var best = viewModel.SweepPoints.MaxBy(p => p.Summary.Savings.NetSavingsRsd)!;
        Assert.Equal(1200.0, best.GridLimitKw);
    }

    [Theory]
    [InlineData("1100; abc")]
    [InlineData("")]
    [InlineData("1100; -5")]
    public void InvalidLimitList_IsError(string text)
    {
        var viewModel = WithScenario("5-limit-sweep.json");

        viewModel.GridLimitsText = text;

        Assert.NotEmpty(viewModel.GetErrors(nameof(MainViewModel.GridLimitsText)));
        Assert.False(viewModel.CompareLimitsCommand.CanExecute(null));
    }

    [Fact]
    public void LimitList_AcceptsSpacesAndDecimalComma()
    {
        var viewModel = CreateViewModel();

        viewModel.GridLimitsText = "1100 ;1150,5;  1200.25";

        Assert.False(viewModel.HasErrors);
        Assert.Equal([1100.0, 1150.5, 1200.25], viewModel.ParseGridLimits());
    }

    [Fact]
    public void CancelledDialog_ChangesNothing()
    {
        var viewModel = WithScenario("1-typical-day.json");
        var profile = viewModel.Profile;

        _dialogs.NextPath = null;
        viewModel.LoadProfileCommand.Execute(null);

        Assert.Same(profile, viewModel.Profile);
    }

    [Fact]
    public void InvalidFile_ShowsMessageAndKeepsPreviousData()
    {
        var viewModel = WithScenario("1-typical-day.json");
        var network = viewModel.Network;

        // Fajl profila nije mreža: čitač prijavi grešku, a prozor je samo prikaže.
        _dialogs.NextPath = Path.Combine(DataDirectory, "profiles", "typical-day.csv");
        viewModel.LoadNetworkCommand.Execute(null);

        Assert.Same(network, viewModel.Network);
        Assert.Contains("Mreža", viewModel.StatusMessage);
    }

    [Fact]
    public void LoadAndClearTariff()
    {
        var viewModel = CreateViewModel();

        _dialogs.NextPath = Path.Combine(DataDirectory, "tariff-two-rate.csv");
        viewModel.LoadTariffCommand.Execute(null);
        Assert.Equal(9.0, viewModel.Tariff![0]);
        Assert.NotNull(viewModel.BuildParameters().Prices.HourlyEnergyPricesRsdPerKwh);

        viewModel.ClearTariffCommand.Execute(null);
        Assert.Null(viewModel.Tariff);
        Assert.Null(viewModel.BuildParameters().Prices.HourlyEnergyPricesRsdPerKwh);
    }
}
