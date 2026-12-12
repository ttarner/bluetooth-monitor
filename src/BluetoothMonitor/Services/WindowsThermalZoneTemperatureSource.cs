using System.Diagnostics;

namespace BluetoothMonitor.Services;

public sealed class WindowsThermalZoneTemperatureSource : ITemperatureTelemetrySource
{
    private const string CategoryName = "Thermal Zone Information";
    // "High Precision Temperature" reports tenths of a Kelvin; the older
    // "Temperature" counter reports whole Kelvin. Prefer the precise one.
    private const string HighPrecisionCounterName = "High Precision Temperature";
    private const string CounterName = "Temperature";

    public string SourceName => "Windows thermal zones";

    public Task<TemperatureTelemetryProbeResult> ProbeAsync(TemperatureTelemetryOptions options, CancellationToken cancellationToken = default)
    {
        try
        {
            var category = new PerformanceCounterCategory(CategoryName);
            var instances = category.GetInstanceNames();
            if (instances.Length == 0)
            {
                return Task.FromResult(new TemperatureTelemetryProbeResult(
                    false,
                    null,
                    "Windows thermal zones are not available on this system."));
            }

            float? maxTemperature = null;
            foreach (var instance in instances)
            {
                cancellationToken.ThrowIfCancellationRequested();
                maxTemperature = MaxTemperature(maxTemperature, ReadZoneCelsius(category, instance));
            }

            if (maxTemperature is null)
            {
                return Task.FromResult(new TemperatureTelemetryProbeResult(
                    false,
                    null,
                    "Windows thermal zones did not return a temperature."));
            }

            return Task.FromResult(new TemperatureTelemetryProbeResult(
                true,
                new TemperatureTelemetrySnapshot(
                    maxTemperature,
                    null,
                    SourceName,
                    DateTimeOffset.Now),
                null));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Task.FromResult(new TemperatureTelemetryProbeResult(
                false,
                null,
                $"Windows thermal zones are unavailable: {exception.Message}"));
        }
    }

    private static float? ReadZoneCelsius(PerformanceCounterCategory category, string instance)
    {
        if (category.CounterExists(HighPrecisionCounterName))
        {
            using var precise = new PerformanceCounter(CategoryName, HighPrecisionCounterName, instance, readOnly: true);
            var celsius = ConvertTenthsKelvinToCelsius(precise.NextValue());
            if (celsius is not null)
                return celsius;
        }

        using var counter = new PerformanceCounter(CategoryName, CounterName, instance, readOnly: true);
        return ConvertKelvinToCelsius(counter.NextValue());
    }

    internal static float? ConvertTenthsKelvinToCelsius(float rawValue) =>
        ConvertKelvinToCelsius(rawValue / 10f);

    internal static float? ConvertKelvinToCelsius(float kelvin)
    {
        if (kelvin <= 0)
            return null;

        var celsius = kelvin - 273.15f;
        return celsius is < -50f or > 150f ? null : celsius;
    }

    private static float? MaxTemperature(float? left, float? right)
    {
        if (left is null)
            return right;

        if (right is null)
            return left;

        return Math.Max(left.Value, right.Value);
    }
}
