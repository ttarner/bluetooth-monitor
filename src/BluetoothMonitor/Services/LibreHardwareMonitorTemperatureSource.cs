using LibreHardwareMonitor.Hardware;

namespace BluetoothMonitor.Services;

public sealed class LibreHardwareMonitorTemperatureSource : ITemperatureTelemetrySource, IDisposable
{
    internal readonly record struct SensorReading(HardwareType HardwareType, string Name, float Celsius);

    // Board sensors that describe the CPU, best first. Names vary by vendor, so
    // any other sensor mentioning the CPU is still accepted after these.
    private static readonly string[] BoardCpuSensorNames = ["CPU Package", "CPU Core", "CPU (PECI)", "CPU"];
    private static readonly string[] GpuSensorNames = ["GPU Core", "GPU Hot Spot"];

    // The overlay and the settings page can both ask for a reading, and the
    // library is not safe to update from two threads.
    private readonly object _gate = new();
    private readonly Computer _computer = new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsMotherboardEnabled = true
    };

    private bool _hardwareMonitorOpen;
    private bool _disposed;

    public string SourceName => "LibreHardwareMonitor";

    public Task<TemperatureTelemetryProbeResult> ProbeAsync(TemperatureTelemetryOptions options, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!TryOpenHardwareMonitor())
            {
                return Task.FromResult(new TemperatureTelemetryProbeResult(
                    false,
                    null,
                    "LibreHardwareMonitor could not open the local sensor stack."));
            }

            var readings = new List<SensorReading>();
            foreach (var hardware in _computer.Hardware)
                CollectReadings(hardware, readings);

            return Task.FromResult(new TemperatureTelemetryProbeResult(
                true,
                new TemperatureTelemetrySnapshot(
                    SelectCpuTemperature(readings),
                    SelectGpuTemperature(readings),
                    SourceName,
                    DateTimeOffset.Now),
                null));
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            _disposed = true;
            _computer.Close();
        }
    }

    private bool TryOpenHardwareMonitor()
    {
        if (_disposed)
            return false;

        if (_hardwareMonitorOpen)
            return true;

        try
        {
            _computer.Open();
            _hardwareMonitorOpen = true;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void CollectReadings(IHardware hardware, List<SensorReading> readings)
    {
        try
        {
            hardware.Update();
            foreach (var sensor in hardware.Sensors)
            {
                if (sensor.SensorType == SensorType.Temperature && sensor.Value is float value)
                    readings.Add(new SensorReading(hardware.HardwareType, sensor.Name, value));
            }
        }
        catch
        {
            // One failing device must not hide the readings of the others.
        }

        foreach (var subHardware in hardware.SubHardware)
            CollectReadings(subHardware, readings);
    }

    internal static float? SelectCpuTemperature(IEnumerable<SensorReading> readings)
    {
        var plausible = readings.Where(IsPlausible).ToList();
        var cpu = plausible
            .Where(reading => reading.HardwareType == HardwareType.Cpu
                && !reading.Name.Contains("Distance to TjMax", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (cpu.Count > 0)
            return cpu.Max(reading => reading.Celsius);

        var board = plausible
            .Where(reading => reading.HardwareType is HardwareType.Motherboard or HardwareType.SuperIO or HardwareType.EmbeddedController
                && reading.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase)
                && !reading.Name.Contains("PWM", StringComparison.OrdinalIgnoreCase)
                && !reading.Name.Contains("VRM", StringComparison.OrdinalIgnoreCase))
            .ToList();
        return HottestOfFirstMatch(board, BoardCpuSensorNames)
            ?? (board.Count > 0 ? board.Max(reading => reading.Celsius) : null);
    }

    internal static float? SelectGpuTemperature(IEnumerable<SensorReading> readings) =>
        HottestOfFirstMatch(
            readings.Where(reading => IsPlausible(reading)
                && reading.HardwareType is HardwareType.GpuAmd or HardwareType.GpuIntel or HardwareType.GpuNvidia).ToList(),
            GpuSensorNames);

    private static float? HottestOfFirstMatch(List<SensorReading> readings, string[] namesByPreference)
    {
        foreach (var name in namesByPreference)
        {
            var matches = readings.Where(reading => reading.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count > 0)
                return matches.Max(reading => reading.Celsius);
        }

        return null;
    }

    // Unconnected board sensors and sleeping GPUs typically report 0 or 127.
    private static bool IsPlausible(SensorReading reading) => reading.Celsius is > 0f and < 127f;
}
