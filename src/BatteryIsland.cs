using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Windows.Devices.Power;
using Windows.System.Power;

internal sealed partial class PlayerWindow
{
    private Window batteryBubble;
    private Border batteryBubbleFrame;
    private TextBlock batteryBubbleSummary, batteryBubbleNote;
    private readonly Dictionary<string, TextBlock> batteryReadings = new Dictionary<string, TextBlock>();
    private DispatcherTimer batteryDetailsTimer;
    private bool batteryDetailsPending;

    private double batteryBirthStarted = double.NegativeInfinity;

    private void InitializeBatteryIsland()
    {
        foreach (var badge in new[] { compactBattery, expandedBattery, clockBattery })
        {
            badge.IsHitTestVisible = true; badge.Cursor = Cursors.Hand; badge.Background = Brushes.Transparent;
            var source = badge;
            var open = Control("Battery details", "", delegate { OpenBatteryIsland(source); }, false);
            open.Width = open.Height = Double.NaN; open.Margin = new Thickness(0);
            open.HorizontalAlignment = HorizontalAlignment.Stretch; open.VerticalAlignment = VerticalAlignment.Stretch;
            open.Background = Brushes.Transparent; open.ToolTip = "Open battery details";
            Panel.SetZIndex(open, 2); badge.Children.Add(open);
        }
        Closed += delegate { if (batteryBubble != null) batteryBubble.Close(); };
    }

    private void OpenBatteryIsland(FrameworkElement source)
    {
        if (batteryBubble != null) { batteryBubble.Close(); return; }
        var body = new StackPanel();
        batteryBubbleSummary = Label(28, "#FFFFFF"); batteryBubbleSummary.FontWeight = FontWeights.SemiBold; batteryBubbleSummary.Text = "Reading battery…";
        body.Children.Add(batteryBubbleSummary);
        batteryReadings.Clear();
        foreach (string name in new[] { "Health", "Time remaining", "Time to full", "Full-charge capacity", "Design capacity", "Power rate", "Temperature" })
        {
            var row = new Grid { Margin = new Thickness(0, 7, 0, 7) };
            row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = Label(11, "#BDC2C9"); label.Text = name;
            var value = Label(12, "#FFFFFF"); value.Text = "—"; value.FontWeight = FontWeights.SemiBold; value.TextAlignment = TextAlignment.Right;
            Grid.SetColumn(value, 1); row.Children.Add(label); row.Children.Add(value); body.Children.Add(row); batteryReadings.Add(name, value);
        }
        batteryBubbleNote = Label(10, "#BDC2C9"); batteryBubbleNote.TextWrapping = TextWrapping.Wrap; batteryBubbleNote.Margin = new Thickness(0, 9, 0, 0); body.Children.Add(batteryBubbleNote);
        batteryBubble = CreateToolsBubble("Battery", body, out batteryBubbleFrame);
        batteryBubble.MaxHeight = 600;
        batteryBubble.Closed += delegate
        {

            if (batteryDetailsTimer != null) { batteryDetailsTimer.Stop(); batteryDetailsTimer = null; }
            batteryBubble = null; batteryBubbleFrame = null;
        };
        AttachSideIsland(batteryBubble, batteryBubbleFrame);
        batteryBubble.Loaded += async delegate { await RefreshBatteryDetails(); };
        batteryDetailsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        batteryDetailsTimer.Tick += async delegate { await RefreshBatteryDetails(); };
        batteryDetailsTimer.Start(); batteryBubble.Show();
    }

    private sealed class BatteryDetails
    {
        public bool Present, Preview;
        public string Status = "Unavailable";
        public int Percent = -1;
        public int? Full, Design, Rate;
        public double? RemainingHours, ChargingHours;
    }

    private static BatteryDetails ReadBatteryDetails(bool allowPreview)
    {
        var data = new BatteryDetails();
        try
        {
            var report = Battery.AggregateBattery.GetReport();
            data.Present = report.Status != BatteryStatus.NotPresent;
            data.Status = report.Status.ToString();
            data.Full = report.FullChargeCapacityInMilliwattHours;
            data.Design = report.DesignCapacityInMilliwattHours;
            data.Rate = report.ChargeRateInMilliwatts;
            int? remaining = report.RemainingCapacityInMilliwattHours;
            if (data.Full > 0 && remaining.HasValue)
            {
                data.Percent = (int)Math.Max(0, Math.Min(100, Math.Round(100.0 * remaining.Value / data.Full.Value)));
                if (report.Status == BatteryStatus.Discharging && data.Rate < 0)
                    data.RemainingHours = remaining.Value / -(double)data.Rate.Value;
                if (report.Status == BatteryStatus.Charging && data.Rate > 0)
                    data.ChargingHours = Math.Max(0, data.Full.Value - remaining.Value) / (double)data.Rate.Value;
            }
            SystemPowerStatus power;
            if (GetSystemPowerStatus(out power))
            {
                if (data.Percent < 0 && data.Present && power.BatteryLifePercent <= 100) data.Percent = power.BatteryLifePercent;
                if (data.Status == "Discharging" && power.BatteryLifeTime != UInt32.MaxValue && power.BatteryLifeTime > 0)
                    data.RemainingHours = power.BatteryLifeTime / 3600.0;
            }
        }
        catch (Exception error) { Debug.WriteLine(error); }
        if (!data.Present && allowPreview)
            return new BatteryDetails { Present = true, Preview = true, Percent = 72, Status = "Discharging", Full = 55200, Design = 60000, Rate = -12000, RemainingHours = 3.312 };
        return data;
    }

    private static string BatteryHours(double? hours)
    {
        if (!hours.HasValue || Double.IsNaN(hours.Value) || Double.IsInfinity(hours.Value) || hours.Value < 0 || hours.Value > 168) return "Unavailable";
        int minutes = (int)Math.Ceiling(hours.Value * 60);
        return minutes < 60 ? "~" + minutes + " min" : "~" + minutes / 60 + "h " + minutes % 60 + "m";
    }

    private async Task RefreshBatteryDetails()
    {
        if (batteryDetailsPending || batteryBubble == null || appClosing) return;
        batteryDetailsPending = true;
        Window requestedBubble = batteryBubble;
        try
        {
            var data = await Task.Run(delegate { return ReadBatteryDetails(batteryPreview); });
            if (appClosing || requestedBubble != batteryBubble) return;
            batteryBubbleSummary.Text = data.Present ? (data.Percent >= 0 ? data.Percent + "%" : "Battery") + " · " + data.Status : "Battery unavailable";
            batteryReadings["Health"].Text = data.Full > 0 && data.Design > 0
                ? Math.Min(100, Math.Round(100.0 * data.Full.Value / data.Design.Value)).ToString("0") + "% of design" : "Unavailable";
            batteryReadings["Time remaining"].Text = !data.Present ? "Unavailable" : data.Status == "Discharging" ? BatteryHours(data.RemainingHours) : "On external power";
            batteryReadings["Time to full"].Text = !data.Present ? "Unavailable" : data.Percent == 100 ? "Full" : data.Status == "Charging" ? BatteryHours(data.ChargingHours) : "Not charging";
            batteryReadings["Full-charge capacity"].Text = data.Full > 0 ? (data.Full.Value / 1000.0).ToString("0.0") + " Wh" : "Unavailable";
            batteryReadings["Design capacity"].Text = data.Design > 0 ? (data.Design.Value / 1000.0).ToString("0.0") + " Wh" : "Unavailable";
            batteryReadings["Power rate"].Text = data.Rate.HasValue && data.Rate.Value != 0 ? (Math.Abs((double)data.Rate.Value) / 1000).ToString("0.0") + " W " + (data.Rate.Value > 0 ? "in" : "out") : "Unavailable";
            batteryReadings["Temperature"].Text = "Unavailable";
            batteryBubbleNote.Text = (data.Preview ? "PREVIEW · Sample readings, not your PC's battery.\n" : "") + "Times vary with use and charging speed. Health is full-charge capacity ÷ design capacity. This Windows battery report does not expose temperature.";
        }
        catch (Exception error) { Debug.WriteLine(error); if (requestedBubble == batteryBubble) batteryBubbleSummary.Text = "Battery readings unavailable"; }
        finally { batteryDetailsPending = false; }
    }

}
