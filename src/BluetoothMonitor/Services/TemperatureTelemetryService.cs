using BluetoothMonitor.Models;

namespace BluetoothMonitor.Services;

public sealed record TemperatureTelemetrySnapshot(
    float? CpuTemperatureCelsius,
    float? GpuTemperatureCelsius,
    string SourceName,
    DateTimeOffset ObservedAt,
    string? CpuSourceName = null,
    string? GpuSourceName = null,
    bool IsCpuFromThermalZones = false);

public sealed record TemperatureTelemetryProbeResult(
    bool Success,
    TemperatureTelemetrySnapshot? Snapshot,
    string? ErrorMessage);

public sealed record TemperatureTelemetryOptions(
    TemperatureDataSourceMode SourceMode,
    TimeSpan RefreshInterval)
{
    public static TemperatureTelemetryOptions Default =>
        new(TemperatureDataSourceMode.Auto, TimeSpan.FromSeconds(AppSettings.DefaultTemperatureRefreshSeconds));
}

public interface ITemperatureTelemetryService
{
    Task<TemperatureTelemetrySnapshot> GetCurrentAsync(TemperatureTelemetryOptions options, CancellationToken cancellationToken = default);
}

public interface ITemperatureTelemetrySource
{
    string SourceName { get; }
    Task<TemperatureTelemetryProbeResult> ProbeAsync(TemperatureTelemetryOptions options, CancellationToken cancellationToken = default);
}

public sealed class TemperatureTelemetryService(
    ITemperatureTelemetrySource primarySource,
    ITemperatureTelemetrySource thermalZoneSource,
    ITemperatureTelemetrySource windowsGpuSource) : ITemperatureTelemetryService
{
    public async Task<TemperatureTelemetrySnapshot> GetCurrentAsync(TemperatureTelemetryOptions options, CancellationToken cancellationToken = default)
    {
        var usePrimary = options.SourceMode != TemperatureDataSourceMode.WindowsThermalZones;
        var useWindows = options.SourceMode != TemperatureDataSourceMode.LibreHardwareMonitor;
        var errors = new List<string>();

        var primary = usePrimary ? await ProbeAsync(primarySource, options, errors, cancellationToken) : null;
        var cpuFallback = useWindows && primary?.CpuTemperatureCelsius is null
            ? await ProbeAsync(thermalZoneSource, options, errors, cancellationToken)
            : null;
        var gpuFallback = useWindows && primary?.GpuTemperatureCelsius is null
            ? await ProbeAsync(windowsGpuSource, options, errors, cancellationToken)
            : null;

        TemperatureTelemetrySnapshot[] snapshots = [.. new[] { primary, cpuFallback, gpuFallback }.OfType<TemperatureTelemetrySnapshot>()];
        if (snapshots.Length == 0)
            throw new TemperatureTelemetryException(errors.Count > 0 ? string.Join(" ", errors) : "Temperature refresh failed.");

        var cpu = primary?.CpuTemperatureCelsius is not null ? primary : cpuFallback;
        var gpu = primary?.GpuTemperatureCelsius is not null ? primary : gpuFallback;
        return new TemperatureTelemetrySnapshot(
            cpu?.CpuTemperatureCelsius,
            gpu?.GpuTemperatureCelsius,
            string.Join(" + ", snapshots.Select(snapshot => snapshot.SourceName).Distinct()),
            snapshots.Max(snapshot => snapshot.ObservedAt),
            cpu?.CpuTemperatureCelsius is null ? null : cpu.SourceName,
            gpu?.GpuTemperatureCelsius is null ? null : gpu.SourceName,
            cpuFallback?.CpuTemperatureCelsius is not null);
    }

    private static async Task<TemperatureTelemetrySnapshot?> ProbeAsync(
        ITemperatureTelemetrySource source,
        TemperatureTelemetryOptions options,
        List<string> errors,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await source.ProbeAsync(options, cancellationToken);
            if (result.Success && result.Snapshot is not null)
                return result.Snapshot;

            if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
                errors.Add(result.ErrorMessage);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failing source must not keep the remaining ones from being tried.
            errors.Add($"{source.SourceName} failed: {exception.Message}");
        }

        return null;
    }
}

public sealed class TemperatureTelemetryException(string message) : Exception(message);
