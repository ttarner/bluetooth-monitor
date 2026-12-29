using BluetoothMonitor.Models;
using Microsoft.Win32;

namespace BluetoothMonitor.Services;

public enum TemperatureSensorAction
{
    None,
    InstallPawnIo,
    RestartAsAdministrator
}

/// <summary>Explains which sensors are in use and what would unlock a missing one.</summary>
public sealed record TemperatureSensorAdvice(string Message, TemperatureSensorAction Action)
{
    public const string PawnIoUrl = "https://pawnio.eu/";
    private const string PawnIoRegistryKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";

    public static TemperatureSensorAdvice Create(
        TemperatureTelemetrySnapshot? snapshot,
        TemperatureDataSourceMode mode,
        bool showCpu,
        bool showGpu,
        bool isElevated,
        bool isPawnIoInstalled)
    {
        var lines = new List<string>();
        var action = TemperatureSensorAction.None;

        if (showCpu)
        {
            lines.Add(Describe("CPU", snapshot?.CpuTemperatureCelsius, snapshot?.CpuSourceName));

            // Without the driver only the approximate thermal zones are left.
            var isDirect = snapshot?.CpuTemperatureCelsius is not null && !snapshot.IsCpuFromThermalZones;
            if (!isDirect && mode != TemperatureDataSourceMode.WindowsThermalZones)
            {
                if (!isPawnIoInstalled)
                {
                    action = TemperatureSensorAction.InstallPawnIo;
                    lines.Add("Reading the processor's own sensor needs the free PawnIO driver and administrator rights. Install PawnIO, then come back here.");
                }
                else if (!isElevated)
                {
                    action = TemperatureSensorAction.RestartAsAdministrator;
                    lines.Add("Reading the processor's own sensor needs administrator rights.");
                }
                else
                {
                    lines.Add("The driver is installed but gave no reading. If you just installed it, exit and reopen the app as administrator. Otherwise this processor isn't supported yet.");
                }
            }
        }

        if (showGpu)
        {
            lines.Add(Describe("GPU", snapshot?.GpuTemperatureCelsius, snapshot?.GpuSourceName));
            if (snapshot?.GpuTemperatureCelsius is null)
                lines.Add("The graphics driver doesn't report a temperature. Updating it may help; older integrated graphics have no sensor of their own.");
        }

        return new TemperatureSensorAdvice(string.Join(Environment.NewLine, lines), action);
    }

    public static bool IsPawnIoInstalled()
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = machine.OpenSubKey(PawnIoRegistryKey);
            return key is not null;
        }
        catch
        {
            return false;
        }
    }

    private static string Describe(string label, float? celsius, string? source) =>
        celsius is float value ? $"{label}: {Math.Round(value):0}°C from {source}" : $"{label}: no reading";
}
