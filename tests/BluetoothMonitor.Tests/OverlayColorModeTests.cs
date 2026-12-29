using System.Text.Json;
using BluetoothMonitor.Models;
using BluetoothMonitor.Services;

namespace BluetoothMonitor.Tests;

[TestClass]
public sealed class OverlayColorModeTests
{
    [TestMethod]
    public void AppSettings_SavedBeforeColorModeExisted_UsesColor()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("{}")!;

        Assert.AreEqual(OverlayColorMode.Color, settings.OverlayColorMode);
    }

    [TestMethod]
    public void AppSettings_Normalize_ReplacesUnknownColorMode()
    {
        var settings = new AppSettings { OverlayColorMode = (OverlayColorMode)42 };

        settings.Normalize();

        Assert.AreEqual(OverlayColorMode.Color, settings.OverlayColorMode);
    }

    [TestMethod]
    public void AppSettings_Normalize_KeepsWhiteMode()
    {
        var settings = new AppSettings { OverlayColorMode = OverlayColorMode.White };

        settings.Normalize();

        Assert.AreEqual(OverlayColorMode.White, settings.OverlayColorMode);
    }
}
