using System.Windows;
using System.Windows.Input;

namespace BluetoothMonitor.Views;

public partial class DeviceAliasDialog : Window
{
    public string Alias => AliasTextBox.Text.Trim();

    public DeviceAliasDialog(string deviceName, string currentAlias)
    {
        InitializeComponent();
        DescriptionText.Text = $"Leave it empty to use the original name, {deviceName}.";
        AliasTextBox.Text = currentAlias;
        Loaded += (_, _) =>
        {
            AliasTextBox.Focus();
            AliasTextBox.SelectAll();
        };
    }

    private void Surface_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        AliasTextBox.Clear();
        AliasTextBox.Focus();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
