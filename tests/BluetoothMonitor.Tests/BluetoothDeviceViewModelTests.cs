using BluetoothMonitor.Models;

namespace BluetoothMonitor.Tests;

[TestClass]
public sealed class BluetoothDeviceViewModelTests
{
    [TestMethod]
    public void DetailText_DescribesBatteryStateAndOriginalName()
    {
        var device = new BluetoothDeviceViewModel { Id = "1", Name = "Controller", IsConnected = true };
        Assert.AreEqual("No battery reading", device.DetailText);

        device.UpdateBatteryStatus(50, isCharging: false);
        Assert.AreEqual("Connected", device.DetailText);

        device.UpdateBatteryStatus(50, isCharging: true);
        Assert.AreEqual("Charging", device.DetailText);

        device.Alias = "Couch pad";
        Assert.AreEqual("Controller, charging", device.DetailText);
    }

    [TestMethod]
    public void IsLowBattery_IgnoresChargingAndUnknownLevels()
    {
        BluetoothDeviceViewModel.SetLowBatteryThreshold(20);
        var device = new BluetoothDeviceViewModel { Id = "1", IsConnected = true };
        Assert.IsFalse(device.IsLowBattery);

        device.UpdateBatteryStatus(20, isCharging: false);
        Assert.IsTrue(device.IsLowBattery);

        device.UpdateBatteryStatus(20, isCharging: true);
        Assert.IsFalse(device.IsLowBattery);
    }
}
