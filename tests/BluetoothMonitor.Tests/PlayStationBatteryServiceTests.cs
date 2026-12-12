using BluetoothMonitor.Services;

namespace BluetoothMonitor.Tests;

[TestClass]
public sealed class PlayStationBatteryServiceTests
{
    [TestMethod]
    public void ParseDualShock4Status_MapsBluetoothBatteryBucket()
    {
        var report = new byte[78];
        report[0] = 0x11;
        report[32] = 0x07;

        var status = PlayStationBatteryService.ParseDualShock4Status(report);

        Assert.IsNotNull(status);
        Assert.AreEqual(PlayStationControllerKind.DualShock4, status.ControllerKind);
        Assert.AreEqual(75, status.BatteryLevel);
        Assert.IsFalse(status.IsCharging);
    }

    [TestMethod]
    public void ParseDualSenseStatus_MapsBluetoothBatteryAndCharging()
    {
        var report = new byte[78];
        report[0] = 0x31;
        report[54] = 0x26;

        var status = PlayStationBatteryService.ParseDualSenseStatus(report);

        Assert.IsNotNull(status);
        Assert.AreEqual(PlayStationControllerKind.DualSense, status.ControllerKind);
        Assert.AreEqual(65, status.BatteryLevel);
        Assert.IsTrue(status.IsCharging);
    }

    [TestMethod]
    public void ParseDualSenseStatus_UsesShiftedBluetoothOffsetWhenNeeded()
    {
        var report = new byte[78];
        report[0] = 0x31;
        report[54] = 0x00;
        report[55] = 0x28;

        var status = PlayStationBatteryService.ParseDualSenseStatus(report);

        Assert.IsNotNull(status);
        Assert.AreEqual(85, status.BatteryLevel);
        Assert.IsTrue(status.IsCharging);
    }

    [TestMethod]
    public void ParseDualSenseStatus_MapsEmptyBatteryBucketToZero()
    {
        var report = new byte[64];
        report[0] = 0x01;
        report[53] = 0x00;

        var status = PlayStationBatteryService.ParseDualSenseStatus(report);

        Assert.IsNotNull(status);
        Assert.AreEqual(0, status.BatteryLevel);
        Assert.IsFalse(status.IsCharging);
    }

    [TestMethod]
    [DataRow(@"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002054c_pid&09cc#8&3d8f4b8&f&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", PlayStationControllerKind.DualShock4)]
    [DataRow(@"\\?\hid#vid_054c&pid_0ce6&mi_03#7&1&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", PlayStationControllerKind.DualSense)]
    [DataRow(@"\\?\hid#vid_045e&pid_028e#1&2&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", PlayStationControllerKind.Unknown)]
    public void TryGetControllerKindFromPath_RecognizesUsbAndBluetoothPaths(string path, PlayStationControllerKind expected)
    {
        Assert.IsTrue(PlayStationBatteryService.TryGetControllerKindFromPath(path, out var kind));
        Assert.AreEqual(expected, kind);
    }

    [TestMethod]
    public void BatteryWarning_ExposesHidHideGuidance()
    {
        var device = new BluetoothMonitor.Models.BluetoothDeviceViewModel { Id = "ds4" };
        Assert.IsFalse(device.HasBatteryWarning);

        device.BatteryWarning = BluetoothMonitor.Models.BluetoothDeviceViewModel.HidHideBlockedWarning;

        Assert.IsTrue(device.HasBatteryWarning);
        StringAssert.Contains(device.BatteryWarningTooltip, "HidHide Configuration Client");

        device.BatteryWarning = "";
        Assert.IsFalse(device.HasBatteryWarning);
    }
}
