using System.Runtime.InteropServices;

namespace BluetoothMonitor.Services;

/// <summary>
/// Reads the GPU temperature that the display driver reports to Windows, the one
/// Task Manager shows. It needs no administrator rights and no extra driver.
/// </summary>
public sealed class WindowsGpuTemperatureSource : ITemperatureTelemetrySource
{
    private const int AdapterPerfDataQuery = 62; // KMTQAITYPE_ADAPTERPERFDATA

    public string SourceName => "Windows display driver";

    public Task<TemperatureTelemetryProbeResult> ProbeAsync(TemperatureTelemetryOptions options, CancellationToken cancellationToken = default)
    {
        try
        {
            var temperature = ReadHottestAdapter();
            return Task.FromResult(temperature is null
                ? new TemperatureTelemetryProbeResult(false, null, "The display driver does not report a GPU temperature to Windows.")
                : new TemperatureTelemetryProbeResult(
                    true,
                    new TemperatureTelemetrySnapshot(null, temperature, SourceName, DateTimeOffset.Now),
                    null));
        }
        catch (Exception exception)
        {
            return Task.FromResult(new TemperatureTelemetryProbeResult(
                false,
                null,
                $"The Windows GPU temperature is unavailable: {exception.Message}"));
        }
    }

    // The driver reports tenths of a degree, and 0 when it has no sensor.
    internal static float? ConvertTenthsCelsius(uint rawValue) =>
        rawValue is > 0 and < 1270 ? rawValue / 10f : null;

    private static float? ReadHottestAdapter()
    {
        var request = new EnumAdapters2();
        if (D3DKMTEnumAdapters2(ref request) != 0 || request.NumAdapters == 0)
            return null;

        var entrySize = Marshal.SizeOf<AdapterInfo>();
        var buffer = Marshal.AllocHGlobal(entrySize * (int)request.NumAdapters);
        try
        {
            request.Adapters = buffer;
            if (D3DKMTEnumAdapters2(ref request) != 0)
                return null;

            float? hottest = null;
            for (var index = 0; index < request.NumAdapters; index++)
            {
                var adapter = Marshal.PtrToStructure<AdapterInfo>(buffer + index * entrySize);
                try
                {
                    if (ReadAdapter(adapter.Handle) is float value && (hottest is null || value > hottest))
                        hottest = value;
                }
                finally
                {
                    var close = new CloseAdapter { Handle = adapter.Handle };
                    _ = D3DKMTCloseAdapter(ref close);
                }
            }

            return hottest;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static float? ReadAdapter(uint handle)
    {
        var size = Marshal.SizeOf<AdapterPerfData>();
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(new AdapterPerfData(), buffer, fDeleteOld: false);
            var query = new QueryAdapterInfo
            {
                Handle = handle,
                Type = AdapterPerfDataQuery,
                PrivateDriverData = buffer,
                PrivateDriverDataSize = (uint)size
            };
            return D3DKMTQueryAdapterInfo(ref query) == 0
                ? ConvertTenthsCelsius(Marshal.PtrToStructure<AdapterPerfData>(buffer).Temperature)
                : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EnumAdapters2
    {
        public uint NumAdapters;
        public IntPtr Adapters;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterInfo
    {
        public uint Handle;
        public uint LuidLowPart;
        public int LuidHighPart;
        public uint NumOfSources;
        public int PrecisePresentRegionsPreferred;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CloseAdapter
    {
        public uint Handle;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct QueryAdapterInfo
    {
        public uint Handle;
        public int Type;
        public IntPtr PrivateDriverData;
        public uint PrivateDriverDataSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AdapterPerfData
    {
        public uint PhysicalAdapterIndex;
        public ulong MemoryFrequency;
        public ulong MaxMemoryFrequency;
        public ulong MaxMemoryFrequencyOC;
        public ulong MemoryBandwidth;
        public ulong PcieBandwidth;
        public uint FanRpm;
        public uint Power;
        public uint Temperature;
        public byte PowerStateOverride;
    }

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTEnumAdapters2(ref EnumAdapters2 request);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTQueryAdapterInfo(ref QueryAdapterInfo query);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTCloseAdapter(ref CloseAdapter close);
}
