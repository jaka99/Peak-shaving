using System.ComponentModel;
using System.Windows;
using PeakShaving.App.ViewModels;
using PeakShaving.Core.Models;
using ScottPlot;
using ScottPlot.WPF;

namespace PeakShaving.App.Views;

/// <summary>
/// Glavni prozor aplikacije (VIEW u MVVM-u). Raspored i povezivanje su u MainWindow.xaml.
/// Po pravilima projekta ovaj code-behind sadrži samo crtanje ScottPlot grafika, jer ScottPlot
/// ne podržava binding: kada ViewModel promeni Result ili SweepPoints, grafici se ponovo nacrtaju
/// od podataka koje je ViewModel već pripremio. Ovde se ništa ne računa.
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;

        DrawResult();
        DrawSweep();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Result))
            DrawResult();
        else if (e.PropertyName == nameof(MainViewModel.SweepPoints))
            DrawSweep();
    }

    private void DrawResult()
    {
        var result = _viewModel.Result;
        if (result is null)
        {
            foreach (var control in new[] { PowerPlot, BatteryPlot, VoltagePlot, LossPlot })
            {
                Reset(control, "Pokreni simulaciju da bi se prikazali rezultati.", "", "");
                control.Refresh();
            }
            return;
        }

        var withControl = result.WithControl.Steps;
        var withoutControl = result.WithoutControl.Steps;
        double[] times = withControl.Select(s => s.Timestamp.ToOADate()).ToArray();

        DrawPower(result, times);
        DrawBattery(withControl, times);
        DrawVoltages(withControl, times);
        DrawLosses(withoutControl, withControl, times);
    }

    // Kartica 1: opterećenje, snaga iz mreže bez i sa upravljanjem, petnaestominutni proseci i granica.
    private void DrawPower(ComparisonResult result, double[] times)
    {
        var plot = Reset(PowerPlot, "Opterećenje i snaga preuzeta iz mreže", "Snaga [kW]", "Vreme");

        AddLine(plot, times, result.WithControl.Steps.Select(s => s.LoadKw), "Opterećenje", Colors.Gray, 1);
        AddLine(plot, times, result.WithoutControl.Steps.Select(s => s.GridPowerKw), "Snaga iz mreže bez upravljanja", Colors.Orange, 1);
        AddLine(plot, times, result.WithControl.Steps.Select(s => s.GridPowerKw), "Snaga iz mreže sa upravljanjem", Colors.RoyalBlue, 1.5f);
        AddIntervalAverages(plot, _viewModel.DemandIntervals, "15-min prosek sa upravljanjem", Colors.DarkBlue);

        var limit = plot.Add.HorizontalLine(result.WithControl.Parameters.GridLimitKw);
        limit.LegendText = "Granica";
        limit.Color = Colors.Red;
        limit.LinePattern = LinePattern.Dashed;
        limit.LineWidth = 2;

        Finish(PowerPlot, dateAxis: true);
    }

    // Kartica 2: stanje napunjenosti baterije [%] (leva osa) i snaga agregata [kW] (desna osa).
    private void DrawBattery(IReadOnlyList<SimulationStep> steps, double[] times)
    {
        var plot = Reset(BatteryPlot, "Stanje napunjenosti baterije i snaga agregata", "Stanje napunjenosti [%]", "Vreme");

        AddLine(plot, times, _viewModel.StateOfChargeSeriesPercent, "Stanje napunjenosti [%]", Colors.SeaGreen, 1.5f);
        foreach (var (value, text) in new[] { (_viewModel.ResultMinStateOfChargePercent, "Najmanje stanje"), (_viewModel.ResultMaxStateOfChargePercent, "Najveće stanje") })
        {
            var line = plot.Add.HorizontalLine(value);
            line.LegendText = text;
            line.Color = Colors.SeaGreen.WithAlpha(0.5);
            line.LinePattern = LinePattern.Dotted;
        }

        var generator = AddLine(plot, times, steps.Select(s => s.GeneratorPowerKw), "Snaga agregata [kW]", Colors.Crimson, 1.5f);
        generator.Axes.YAxis = plot.Axes.Right;
        plot.Axes.Right.Label.Text = "Snaga agregata [kW]";

        Finish(BatteryPlot, dateAxis: true);
    }

    // Kartica 3: napon svakog čvora [kV] sa upravljanjem.
    private void DrawVoltages(IReadOnlyList<SimulationStep> steps, double[] times)
    {
        var plot = Reset(VoltagePlot, "Naponi čvorova (sa upravljanjem)", "Napon [kV]", "Vreme");

        foreach (var node in _viewModel.Network?.Nodes ?? [])
            AddLine(plot, times, steps.Select(s => s.NodeVoltagesKv[node.Id]), $"{node.Id} — {node.Name}", null, 1);

        Finish(VoltagePlot, dateAxis: true);
    }

    // Kartica 4: ukupni gubici aktivne snage u vodovima [kW], bez i sa upravljanjem.
    private void DrawLosses(IReadOnlyList<SimulationStep> withoutControl, IReadOnlyList<SimulationStep> withControl, double[] times)
    {
        var plot = Reset(LossPlot, "Gubici aktivne snage u vodovima", "Gubici [kW]", "Vreme");

        AddLine(plot, times, withoutControl.Select(s => s.LineLossKw), "Bez upravljanja", Colors.Orange, 1);
        AddLine(plot, times, withControl.Select(s => s.LineLossKw), "Sa upravljanjem", Colors.RoyalBlue, 1);

        Finish(LossPlot, dateAxis: true);
    }

    // Kartica 5: neto ušteda i ušteda na snazi za svaku granicu iz poređenja.
    private void DrawSweep()
    {
        var points = _viewModel.SweepPoints;
        var plot = Reset(SweepPlot, points.Count == 0 ? "Unesi granice i klikni „Uporedi granice\"." : "Ušteda u zavisnosti od granice",
                         "Ušteda [din]", "Granica [kW]");
        if (points.Count == 0)
        {
            SweepPlot.Refresh();
            return;
        }

        double[] limits = points.Select(p => p.GridLimitKw).ToArray();
        foreach (var (values, text, color) in new[]
                 {
                     (points.Select(p => p.Summary.Savings.NetSavingsRsd), "Neto ušteda", Colors.RoyalBlue),
                     (points.Select(p => p.Summary.Savings.DemandCostSavingsRsd), "Ušteda na obračunskoj snazi", Colors.Gray),
                 })
        {
            var line = plot.Add.Scatter(limits, values.ToArray());
            line.LegendText = text;
            line.Color = color;
            line.MarkerSize = 8;
            line.LineWidth = 2;
        }

        Finish(SweepPlot, dateAxis: false);
    }

    // ───────────── pomoćne metode za crtanje ─────────────

    // Briše grafik i postavlja naslov i nazive osa.
    private static Plot Reset(WpfPlot control, string title, string yLabel, string xLabel)
    {
        var plot = control.Plot;
        plot.Clear();
        plot.Axes.Right.Label.Text = "";
        plot.Title(title);
        plot.YLabel(yLabel);
        plot.XLabel(xLabel);
        // Font koji ima i slova č, ć, š, ž, đ.
        plot.Font.Automatic();
        return plot;
    }

    private static ScottPlot.Plottables.Scatter AddLine(Plot plot, double[] times, IEnumerable<double> values, string text, Color? color, float width)
    {
        var line = plot.Add.Scatter(times, values.ToArray());
        line.LegendText = text;
        line.MarkerSize = 0;
        line.LineWidth = width;
        if (color is { } c)
            line.Color = c;
        return line;
    }

    // Petnaestominutni proseci kao stepenasta linija: vrednost važi od početka do kraja intervala.
    // Zato se na kraj dodaje još jedna tačka (kraj poslednjeg intervala) sa istom vrednošću.
    private static void AddIntervalAverages(Plot plot, IReadOnlyList<DemandInterval> intervals, string text, Color color)
    {
        if (intervals.Count == 0)
            return;

        var xs = intervals.Select(i => i.Start.ToOADate()).Append(intervals[^1].Start.AddMinutes(15).ToOADate()).ToArray();
        var ys = intervals.Select(i => i.AveragePowerKw).Append(intervals[^1].AveragePowerKw).ToArray();

        var steps = plot.Add.Scatter(xs, ys);
        steps.ConnectStyle = ConnectStyle.StepHorizontal;
        steps.LegendText = text;
        steps.Color = color;
        steps.MarkerSize = 0;
        steps.LineWidth = 2;
    }

    // Oznake na osama: brojevi sa razmakom za hiljade i decimalnom tačkom (1 150, 9.82), datumi kao 17.03. 13:00.
    private static readonly System.Globalization.NumberFormatInfo AxisNumberFormat =
        new() { NumberDecimalSeparator = ".", NumberGroupSeparator = " " };

    private static string FormatAxisNumber(double value) => value.ToString("#,##0.###", AxisNumberFormat);

    private static void Finish(WpfPlot control, bool dateAxis)
    {
        var plot = control.Plot;
        plot.Axes.Left.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic { LabelFormatter = FormatAxisNumber };
        plot.Axes.Right.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic { LabelFormatter = FormatAxisNumber };
        if (dateAxis)
        {
            var axis = plot.Axes.DateTimeTicksBottom();
            if (axis.TickGenerator is ScottPlot.TickGenerators.DateTimeAutomatic dates)
                dates.LabelFormatter = time => time.ToString("dd.MM.\nHH:mm", System.Globalization.CultureInfo.InvariantCulture);
        }
        else
        {
            plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic { LabelFormatter = FormatAxisNumber };
        }
        plot.ShowLegend(Alignment.UpperRight);
        plot.Axes.AutoScale();
        control.Refresh();
    }
}
