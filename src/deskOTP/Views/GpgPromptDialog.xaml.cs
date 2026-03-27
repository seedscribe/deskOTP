using System.Windows;

namespace deskOTP.Views;

public partial class GpgPromptDialog : Window
{
    public string PrivateKeyPath => KeyPathBox.Text;
    public string Passphrase => PassphraseInput.Password;

    public GpgPromptDialog()
    {
        InitializeComponent();
        Closed += (_, _) => PassphraseInput.Clear();
    }

    private void OnBrowseKey(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "PGP Private Keys|*.asc;*.gpg;*.pgp;*.key|All Files|*.*",
            Title = "Select PGP Private Key"
        };

        if (dialog.ShowDialog() == true)
        {
            KeyPathBox.Text = dialog.FileName;
        }
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(PrivateKeyPath))
        {
            MessageBox.Show("Please select a private key file.", "Key Required",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        DialogResult = true;
    }
}
