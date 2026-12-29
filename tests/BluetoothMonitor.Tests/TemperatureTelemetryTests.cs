using System.Runtime.InteropServices;
using BluetoothMonitor.Models;
using BluetoothMonitor.Services;
using LibreHardwareMonitor.Hardware;

namespace BluetoothMonitor.Tests;

[TestClass]
public sealed class TemperatureTelemetryTests
{
    [TestMethod]
    public void ThermalZoneConversion_HandlesKelvinAndTenthsOfKelvin()
    {
        Assert.AreEqual(27.85f, WindowsThermalZoneTemperatureSource.ConvertKelvinToCelsius(301f)!.Value, 0.01f);
        Assert.AreEqual(27.85f, WindowsThermalZoneTemperatureSource.ConvertTenthsKelvinToCelsius(3010f)!.Value, 0.01f);
        Assert.IsNull(WindowsThermalZoneTemperatureSource.ConvertKelvinToCelsius(0f));
    }

    [TestMethod]
    public async Task TemperatureTelemetryService_Auto_FillsMissingPrimaryCpuFromNativeFallback()
    {
        var service = new TemperatureTelemetryService(
            new FakeTemperatureSource(new TemperatureTelemetrySnapshot(null, 71f, "Primary", DateTimeOffset.Now)),
            new FakeTemperatureSource(new TemperatureTelemetrySnapshot(56f, null, "Thermal zones", DateTimeOffset.Now.AddSeconds(1))),
            new FakeTemperatureSource("Not needed."));

        var snapshot = await service.GetCurrentAsync(new TemperatureTelemetryOptions(
            TemperatureDataSourceMode.Auto,
            TimeSpan.FromSeconds(5)));

        Assert.AreEqual(56f, snapshot.CpuTemperatureCelsius);
        Assert.AreEqual(71f, snapshot.GpuTemperatureCelsius);
        Assert.AreEqual("Primary + Thermal zones", snapshot.SourceName);
        Assert.AreEqual("Thermal zones", snapshot.CpuSourceName);
        Assert.AreEqual("Primary", snapshot.GpuSourceName);
        Assert.IsTrue(snapshot.IsCpuFromThermalZones);
    }

    [TestMethod]
    public async Task TemperatureTelemetryService_Auto_FillsMissingGpuFromDisplayDriver()
    {
        var service = new TemperatureTelemetryService(
            new FakeTemperatureSource(new TemperatureTelemetrySnapshot(48f, null, "Primary", DateTimeOffset.Now)),
            new FakeTemperatureSource("Not needed."),
            new FakeTemperatureSource(new TemperatureTelemetrySnapshot(null, 63f, "Display driver", DateTimeOffset.Now)));

        var snapshot = await service.GetCurrentAsync(TemperatureTelemetryOptions.Default);

        Assert.AreEqual(48f, snapshot.CpuTemperatureCelsius);
        Assert.AreEqual(63f, snapshot.GpuTemperatureCelsius);
        Assert.AreEqual("Display driver", snapshot.GpuSourceName);
        Assert.IsFalse(snapshot.IsCpuFromThermalZones);
    }

    [TestMethod]
    public async Task TemperatureTelemetryService_Auto_UsesFallbacksWhenPrimaryThrows()
    {
        var service = new TemperatureTelemetryService(
            new FakeTemperatureSource(new InvalidOperationException("Broken sensor")),
            new FakeTemperatureSource(new TemperatureTelemetrySnapshot(50f, null, "Thermal zones", DateTimeOffset.Now)),
            new FakeTemperatureSource("No GPU."));

        var snapshot = await service.GetCurrentAsync(TemperatureTelemetryOptions.Default);

        Assert.AreEqual(50f, snapshot.CpuTemperatureCelsius);
        Assert.IsNull(snapshot.GpuTemperatureCelsius);
    }

    [TestMethod]
    public void SelectCpuTemperature_PrefersProcessorThenBestBoardSensor()
    {
        LibreHardwareMonitorTemperatureSource.SensorReading[] board =
        [
            new(HardwareType.SuperIO, "CPU Socket", 60f),
            new(HardwareType.SuperIO, "CPU Core", 52f),
            new(HardwareType.SuperIO, "CPU Package", 127f),
            new(HardwareType.SuperIO, "System", 70f)
        ];
        Assert.AreEqual(52f, LibreHardwareMonitorTemperatureSource.SelectCpuTemperature(board));

        Assert.AreEqual(45f, LibreHardwareMonitorTemperatureSource.SelectCpuTemperature(
        [
            .. board,
            new(HardwareType.Cpu, "CPU Package", 45f),
            new(HardwareType.Cpu, "CPU Core #1 Distance to TjMax", 80f)
        ]));
        Assert.IsNull(LibreHardwareMonitorTemperatureSource.SelectCpuTemperature([]));
    }

    [TestMethod]
    public void SelectGpuTemperature_PrefersCoreAndIgnoresEmptySensors()
    {
        Assert.AreEqual(55f, LibreHardwareMonitorTemperatureSource.SelectGpuTemperature(
        [
            new(HardwareType.GpuNvidia, "GPU Core", 55f),
            new(HardwareType.GpuNvidia, "GPU Hot Spot", 68f)
        ]));
        Assert.AreEqual(68f, LibreHardwareMonitorTemperatureSource.SelectGpuTemperature(
        [
            new(HardwareType.GpuAmd, "GPU Core", 0f),
            new(HardwareType.GpuAmd, "GPU Hot Spot", 68f)
        ]));
        Assert.IsNull(LibreHardwareMonitorTemperatureSource.SelectGpuTemperature(
            [new(HardwareType.Cpu, "GPU Core", 50f)]));
    }

    [TestMethod]
    public void WindowsGpuTemperature_ConvertsTenthsAndMatchesNativeLayout()
    {
        Assert.AreEqual(61.5f, WindowsGpuTemperatureSource.ConvertTenthsCelsius(615)!.Value, 0.01f);
        Assert.IsNull(WindowsGpuTemperatureSource.ConvertTenthsCelsius(0));
        Assert.AreEqual(64, Marshal.SizeOf<WindowsGpuTemperatureSource.AdapterPerfData>());
        Assert.AreEqual(56, Marshal.OffsetOf<WindowsGpuTemperatureSource.AdapterPerfData>(
            nameof(WindowsGpuTemperatureSource.AdapterPerfData.Temperature)).ToInt32());
    }

    [DataTestMethod]
    [DataRow(null, false, false, false, TemperatureSensorAction.InstallPawnIo)]
    [DataRow(null, false, false, true, TemperatureSensorAction.RestartAsAdministrator)]
    [DataRow(null, false, true, true, TemperatureSensorAction.None)]
    [DataRow(40f, true, false, true, TemperatureSensorAction.RestartAsAdministrator)]
    [DataRow(40f, false, true, true, TemperatureSensorAction.None)]
    public void SensorAdvice_SuggestsWhatUnlocksTheCpuSensor(
        float? cpu, bool fromThermalZones, bool elevated, bool pawnIo, TemperatureSensorAction expected)
    {
        var snapshot = new TemperatureTelemetrySnapshot(
            cpu, null, "Fake", DateTimeOffset.Now, "Fake", null, fromThermalZones);

        var advice = TemperatureSensorAdvice.Create(
            snapshot, TemperatureDataSourceMode.Auto, showCpu: true, showGpu: false, elevated, pawnIo);

        Assert.AreEqual(expected, advice.Action);
    }

    [TestMethod]
    public async Task TemperatureTelemetryService_Auto_ThrowsWhenNoSourceSucceeds()
    {
        var service = new TemperatureTelemetryService(
            new FakeTemperatureSource("Primary failed."),
            new FakeTemperatureSource("Thermal zones failed."),
            new FakeTemperatureSource("Display driver failed."));

        await Assert.ThrowsExceptionAsync<TemperatureTelemetryException>(() =>
            service.GetCurrentAsync(new TemperatureTelemetryOptions(
                TemperatureDataSourceMode.Auto,
                TimeSpan.FromSeconds(5))));
    }

    [TestMethod]
    public async Task TemperatureOverlayViewModel_RefreshIfStale_RefreshesAtStartupAndOnlyAfterInterval()
    {
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 6, 28, 10, 0, 0, TimeSpan.Zero));
        var service = new FakeTelemetryService();
        var viewModel = new TemperatureOverlayViewModel(service, clock);
        viewModel.Configure(true, new TemperatureTelemetryOptions(
            TemperatureDataSourceMode.Auto,
            TimeSpan.FromSeconds(5)));

        await viewModel.RefreshIfStaleAsync();
        await viewModel.RefreshIfStaleAsync();
        Assert.AreEqual(1, service.CallCount);
        Assert.AreEqual("55°C", viewModel.CpuText);
        Assert.AreEqual("70°C", viewModel.GpuText);

        clock.Advance(TimeSpan.FromSeconds(5));
        await viewModel.RefreshIfStaleAsync();
        Assert.AreEqual(2, service.CallCount);
    }

    [TestMethod]
    public async Task TemperatureOverlayViewModel_RefreshAsync_ExposesErrorState()
    {
        var service = new FakeTelemetryService
        {
            Error = new TemperatureTelemetryException("Windows thermal zones are unavailable.")
        };
        var viewModel = new TemperatureOverlayViewModel(service);
        viewModel.Configure(true, new TemperatureTelemetryOptions(
            TemperatureDataSourceMode.WindowsThermalZones,
            TimeSpan.FromSeconds(5)));

        await viewModel.RefreshAsync(force: true);

        Assert.IsTrue(viewModel.HasError);
        Assert.AreEqual("Windows thermal zones are unavailable.", viewModel.ErrorMessage);
        Assert.AreEqual("--", viewModel.CpuText);
        Assert.AreEqual("--", viewModel.GpuText);
    }

    private sealed class FakeTemperatureSource : ITemperatureTelemetrySource
    {
        private readonly TemperatureTelemetrySnapshot? _snapshot;
        private readonly string? _error;
        private readonly Exception? _exception;

        public FakeTemperatureSource(TemperatureTelemetrySnapshot snapshot)
        {
            _snapshot = snapshot;
        }

        public FakeTemperatureSource(string error)
        {
            _error = error;
        }

        public FakeTemperatureSource(Exception exception)
        {
            _exception = exception;
        }

        public string SourceName => "Fake";

        public Task<TemperatureTelemetryProbeResult> ProbeAsync(TemperatureTelemetryOptions options, CancellationToken cancellationToken = default)
        {
            if (_exception is not null)
                throw _exception;

            if (_error is not null)
            {
                return Task.FromResult(new TemperatureTelemetryProbeResult(
                    false,
                    null,
                    _error));
            }

            return Task.FromResult(new TemperatureTelemetryProbeResult(
                true,
                _snapshot!,
                null));
        }
    }

    private sealed class FakeTelemetryService : ITemperatureTelemetryService
    {
        public int CallCount { get; private set; }
        public Exception? Error { get; init; }

        public Task<TemperatureTelemetrySnapshot> GetCurrentAsync(TemperatureTelemetryOptions options, CancellationToken cancellationToken = default)
        {
            CallCount++;
            if (Error is not null)
                throw Error;

            return Task.FromResult(new TemperatureTelemetrySnapshot(55f, 70f, "Fake", DateTimeOffset.Now));
        }
    }

    private sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan amount) => _now += amount;
    }
}
