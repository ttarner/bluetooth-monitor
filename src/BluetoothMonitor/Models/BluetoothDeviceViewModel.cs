using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace BluetoothMonitor.Models;

public sealed class BluetoothDeviceViewModel : INotifyPropertyChanged
{
    private static int s_lowBatteryThresholdPercent = 20;

    private string _name = "Bluetooth device";
    private int? _batteryLevel;
    private bool _isConnected;
    private bool _isCharging;
    private BluetoothDeviceCategory _category;
    private bool _showInOverlay = true;
    private bool _isLowBatteryAttentionActive;
    private int _lowBatteryAttentionSequence;
    private bool _hasExternalBatteryStatus;
    private string _alias = string.Empty;
    private string _batteryWarning = string.Empty;

    public const string HidHideBlockedWarning =
        "Battery blocked by HidHide";
    public const string HidHideBlockedTooltip =
        "HidHide (used by DSX/DS4Windows) hides this controller from Bluetooth Monitor, so its battery " +
        "level cannot be read. Open HidHide Configuration Client and add BluetoothMonitor.exe to the " +
        "allowed applications.";

    public required string Id { get; init; }

    public string Name
    {
        get => _name;
        set => Set(ref _name, value);
    }

    public int? BatteryLevel
    {
        get => _batteryLevel;
        set
        {
            if (Set(ref _batteryLevel, value))
            {
                OnBatteryVisualsChanged();
                UpdateLowBatteryAttentionState();
            }
        }
    }

    public bool IsConnected
    {
        get => _isConnected;
        set
        {
            if (Set(ref _isConnected, value))
                OnPropertyChanged(nameof(DetailText));
        }
    }

    public bool IsCharging
    {
        get => _isCharging;
        set
        {
            if (Set(ref _isCharging, value))
            {
                OnPropertyChanged(nameof(DetailText));
                UpdateLowBatteryAttentionState();
            }
        }
    }

    public BluetoothDeviceCategory Category
    {
        get => _category;
        set => Set(ref _category, value);
    }

    public bool ShowInOverlay
    {
        get => _showInOverlay;
        set
        {
            if (Set(ref _showInOverlay, value))
                OnPropertyChanged(nameof(OverlayVisibilityTooltip));
        }
    }

    public string Alias
    {
        get => _alias;
        set
        {
            var normalized = value?.Trim() ?? string.Empty;
            if (Set(ref _alias, normalized))
            {
                OnPropertyChanged(nameof(HasAlias));
                OnPropertyChanged(nameof(DisplayName));
                OnPropertyChanged(nameof(DetailText));
                OnPropertyChanged(nameof(AliasTooltip));
            }
        }
    }

    /// <summary>Why the battery level cannot be read, or empty when there is no known problem.</summary>
    public string BatteryWarning
    {
        get => _batteryWarning;
        set
        {
            if (Set(ref _batteryWarning, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(HasBatteryWarning));
                OnPropertyChanged(nameof(BatteryWarningTooltip));
                OnPropertyChanged(nameof(DetailText));
            }
        }
    }

    public bool HasBatteryWarning => !string.IsNullOrEmpty(BatteryWarning);
    public string BatteryWarningTooltip => BatteryWarning == HidHideBlockedWarning
        ? HidHideBlockedTooltip
        : BatteryWarning;

    public string BatteryText => BatteryLevel is int value ? $"{value}%" : "—";
    public double BatteryWidth => Math.Max(0, Math.Min(100, BatteryLevel ?? 0));
    public string BatteryColor => BatteryLevel is int level
        ? InterpolateBatteryColor(Math.Clamp(level, 0, 100))
        : "#B5ACCB";
    /// <summary>The line under the name: the original name when renamed, then what the battery is doing.</summary>
    public string DetailText
    {
        get
        {
            var state = !IsConnected ? "Not connected"
                : BatteryLevel is null && !HasBatteryWarning ? "No battery reading"
                : IsCharging ? "Charging"
                : "Connected";
            return HasAlias ? $"{Name}, {char.ToLowerInvariant(state[0])}{state[1..]}" : state;
        }
    }
    public bool IsLowBattery => BatteryLevel is int level
        && level <= s_lowBatteryThresholdPercent
        && !IsCharging;
    public bool HasAlias => !string.IsNullOrWhiteSpace(Alias);
    public string DisplayName => HasAlias ? Alias : Name;
    public string OverlayVisibilityTooltip => ShowInOverlay
        ? "Hide this device from the overlay"
        : "Show this device in the overlay";
    public string AliasTooltip => "Rename this device";
    public int LowBatteryAttentionSequence
    {
        get => _lowBatteryAttentionSequence;
        private set => Set(ref _lowBatteryAttentionSequence, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public static void SetLowBatteryThreshold(int thresholdPercent)
    {
        s_lowBatteryThresholdPercent = Math.Max(0, thresholdPercent);
    }

    public void UpdateBatteryStatus(int? batteryLevel, bool isCharging, bool isExternal = false)
    {
        if (isExternal)
        {
            _hasExternalBatteryStatus = batteryLevel is not null;
        }
        else if (_hasExternalBatteryStatus)
        {
            return;
        }

        var batteryChanged = Set(ref _batteryLevel, batteryLevel, nameof(BatteryLevel));
        if (batteryChanged)
            OnBatteryVisualsChanged();

        if (Set(ref _isCharging, isCharging, nameof(IsCharging)))
            OnPropertyChanged(nameof(DetailText));
        UpdateLowBatteryAttentionState();
    }

    public void ClearExternalBatteryStatus()
    {
        _hasExternalBatteryStatus = false;
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        if (propertyName == nameof(Name))
        {
            OnPropertyChanged(nameof(DisplayName));
            OnPropertyChanged(nameof(DetailText));
        }
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private void UpdateLowBatteryAttentionState()
    {
        if (IsLowBattery)
        {
            if (_isLowBatteryAttentionActive)
                return;

            _isLowBatteryAttentionActive = true;
            LowBatteryAttentionSequence++;
            return;
        }

        _isLowBatteryAttentionActive = false;
    }

    public void ReevaluateLowBatteryAttention() => UpdateLowBatteryAttentionState();

    private void OnBatteryVisualsChanged()
    {
        OnPropertyChanged(nameof(BatteryText));
        OnPropertyChanged(nameof(BatteryWidth));
        OnPropertyChanged(nameof(BatteryColor));
        OnPropertyChanged(nameof(DetailText));
    }

    private static string InterpolateBatteryColor(int level)
    {
        // Smooth red -> amber -> green gradient so every percentage has a
        // color that reflects its level instead of jumping between buckets.
        var low = (R: 255, G: 98, B: 89);
        var middle = (R: 245, G: 184, B: 61);
        var high = (R: 111, G: 208, B: 140);

        var (from, to, amount) = level <= 50
            ? (low, middle, level / 50d)
            : (middle, high, (level - 50) / 50d);

        var red = (int)Math.Round(from.R + (to.R - from.R) * amount);
        var green = (int)Math.Round(from.G + (to.G - from.G) * amount);
        var blue = (int)Math.Round(from.B + (to.B - from.B) * amount);
        return $"#{red:X2}{green:X2}{blue:X2}";
    }
}
