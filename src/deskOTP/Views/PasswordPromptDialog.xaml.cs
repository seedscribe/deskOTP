using System.Windows;

namespace deskOTP.Views;

public partial class PasswordPromptDialog : Window
{
    public string Password => PasswordInput.Password;

    public PasswordPromptDialog()
    {
        InitializeComponent();
        PasswordInput.Focus();
        Closed += (_, _) => PasswordInput.Clear();
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(Password))
        {
            MessageBox.Show("Please enter a password.", "Password Required",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        DialogResult = true;
    }
}
