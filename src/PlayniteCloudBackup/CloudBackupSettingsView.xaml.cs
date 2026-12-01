using System.Windows;
using System.Windows.Controls;

namespace PlayniteCloudBackup
{
    public partial class CloudBackupSettingsView : UserControl
    {
        public CloudBackupSettingsView()
        {
            InitializeComponent();
        }

        private void OnTestConnection(object sender, RoutedEventArgs e)
        {
            (DataContext as CloudBackupSettingsViewModel).TestConnection();
        }

        private void OnWebDavPassChanged(object sender, RoutedEventArgs e)
        {
            (DataContext as CloudBackupSettingsViewModel).Settings.WebDavPass = WebDavPassBox.Password;
        }

        private void OnS3SecretChanged(object sender, RoutedEventArgs e)
        {
            (DataContext as CloudBackupSettingsViewModel).Settings.S3SecretKey = S3SecretBox.Password;
        }
    }
}
