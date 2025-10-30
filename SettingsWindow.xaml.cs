using System.Windows;
using FocusBubble.Models;

namespace FocusBubble
{
    public partial class SettingsWindow : Window
    {
        public SettingsModel Settings { get; private set; }

        public SettingsWindow(SettingsModel model)
        {
            InitializeComponent();
            Settings = model;
            AdminChk.IsChecked = model.RequireAdminForBlocking;
            DailyTargetBox.Text = model.DailyTargetMinutes.ToString();
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            Settings.RequireAdminForBlocking = AdminChk.IsChecked == true;
            if (int.TryParse(DailyTargetBox.Text, out var t)) Settings.DailyTargetMinutes = t;
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
