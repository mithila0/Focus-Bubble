using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using FocusBubble.Models;
using FocusBubble.Services;

namespace FocusBubble
{
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        private readonly SessionService _sessionService;
        private readonly BlockerService _blocker;
        private readonly HostsBlockerService _hosts;
        private CancellationTokenSource? _cts;
        private bool _isPaused = false;

        public ObservableCollection<FocusSession> Sessions { get; } = new();

        public MainWindow()
        {
            InitializeComponent();
            _sessionService = new SessionService();
            _blocker = new BlockerService();
            _hosts = new HostsBlockerService();
            HistoryList.ItemsSource = Sessions;
            LoadHistory();
            UpdateSummary();
        }

        private void LoadHistory()
        {
            var list = _sessionService.LoadAll();
            foreach (var s in list) Sessions.Add(s);
        }

        private void UpdateSummary()
        {
            var totalMin = Sessions.Sum(s => s.DurationMinutes);
            DaySummary.Text = $"Total focused minutes: {totalMin}";
            DayProgressBar.Value = Math.Min(100, (double)totalMin / 180 * 100);
            TotalFocusedText.Text = totalMin.ToString();
            SessionsTodayText.Text = Sessions.Count.ToString();
        }

        private async void StartBtn_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(DurationBox.Text, out var minutes) || minutes <= 0)
            {
                MessageBox.Show("Enter a valid duration in minutes.");
                return;
            }
            StartBtn.IsEnabled = false;
            PauseBtn.IsEnabled = true;
            StopBtn.IsEnabled = true;
            _cts = new CancellationTokenSource();
            _isPaused = false;

            var session = new FocusSession
            {
                Name = string.IsNullOrWhiteSpace(SessionNameBox.Text) ? "Focus Session" : SessionNameBox.Text.Trim(),
                StartTime = DateTime.Now,
                DurationMinutes = minutes,
                BlockingEnabled = EnableAppBlockingChk.IsChecked == true || EnableSiteBlockingChk.IsChecked == true,
                Notes = string.Empty
            };
            Sessions.Insert(0, session);
            _sessionService.Save(session);
            UpdateSummary();
            StatusText.Text = "Session started";

            try
            {
                if (EnableAppBlockingChk.IsChecked == true)
                {
                    foreach (var p in BlacklistList.Items) _blocker.AddToBlacklist(p.ToString() ?? string.Empty);
                    _blocker.StartMonitoring();
                }

                if (EnableSiteBlockingChk.IsChecked == true)
                {
                    foreach (var s in SiteList.Items) _hosts.AddDomain(s.ToString() ?? string.Empty);
                    var ok = _hosts.ApplyHostsBlocking(); // may require admin
                    if (!ok) MessageBox.Show("Website blocking could not be applied (may require admin rights).");
                }

                await RunTimerWithPauseAsync(TimeSpan.FromMinutes(minutes), _cts.Token);
                session.EndTime = DateTime.Now;
                _sessionService.Update(session);
                StatusText.Text = "Session completed";
                MessageBox.Show("Well done — session completed!"); 
            }
            catch (OperationCanceledException)
            {
                StatusText.Text = "Session cancelled";
            }
            finally
            {
                _blocker.StopMonitoring();
                _hosts.RemoveHostsBlocking();
                StartBtn.IsEnabled = true;
                PauseBtn.IsEnabled = false;
                StopBtn.IsEnabled = false;
                UpdateSummary();
            }
        }

        private async Task RunTimerWithPauseAsync(TimeSpan duration, CancellationToken token)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.Elapsed < duration)
            {
                token.ThrowIfCancellationRequested();
                if (_isPaused)
                {
                    await Task.Delay(500, token);
                    continue;
                }
                var percent = Math.Min(100, sw.Elapsed.TotalMilliseconds / duration.TotalMilliseconds * 100);
                Dispatcher.Invoke(() => DayProgressBar.Value = percent);
                await Task.Delay(1000, token);
            }
        }

        private void PauseBtn_Click(object sender, RoutedEventArgs e)
        {
            _isPaused = !_isPaused;
            PauseBtn.Content = _isPaused ? "Resume" : "Pause";
            StatusText.Text = _isPaused ? "Paused" : "Running";
        }

        private void StopBtn_Click(object sender, RoutedEventArgs e)
        {
            _cts?.Cancel();
            StopBtn.IsEnabled = false;
        }

        private void AddBlacklist_Click(object sender, RoutedEventArgs e)
        {
            var t = ProcessBox.Text.Trim();
            if (string.IsNullOrEmpty(t)) return;
            BlacklistList.Items.Add(t);
            ProcessBox.Clear();
        }

        private void AddSite_Click(object sender, RoutedEventArgs e)
        {
            var s = SiteBox.Text.Trim();
            if (string.IsNullOrEmpty(s)) return;
            SiteList.Items.Add(s);
            SiteBox.Clear();
        }

        private void ExportCsv_Click(object sender, RoutedEventArgs e)
        {
            var exporter = new CsvExporter();
            var path = exporter.Export(Sessions);
            MessageBox.Show($"Exported sessions to: {path}");
        }

        private void OpenSettings_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SettingsWindow(_sessionService.LoadSettings());
            if (dlg.ShowDialog() == true)
            {
                _sessionService.SaveSettings(dlg.Settings);
                MessageBox.Show("Settings saved.");
            }
        }

        private void ClearHistory_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Clear all session history?", "Confirm", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            Sessions.Clear();
            _sessionService.ClearAll();
            UpdateSummary();
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
