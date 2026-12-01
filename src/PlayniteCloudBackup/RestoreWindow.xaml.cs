using PlayniteCloudBackup.Core;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;

namespace PlayniteCloudBackup
{
    public partial class RestoreWindow : Window
    {
        public CloudBackupEntry Selected { get; private set; }

        public RestoreWindow(IReadOnlyList<CloudBackupEntry> entries)
        {
            InitializeComponent();
            EntriesList.ItemsSource = entries;
            if (entries.Count > 0)
            {
                EntriesList.SelectedIndex = 0;
            }
        }

        private void OnRestore(object sender, RoutedEventArgs e)
        {
            Selected = EntriesList.SelectedItem as CloudBackupEntry;
            DialogResult = Selected != null;
        }

        private void OnEntryDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (EntriesList.SelectedItem != null)
            {
                Selected = EntriesList.SelectedItem as CloudBackupEntry;
                DialogResult = true;
            }
        }
    }
}
