using MongoMigrationTool.Models;
using MongoMigrationTool.Services;
using MongoMigrationTool.Settings;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Forms;

namespace MongoMigrationTool
{
    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<DatabaseMappingItem> _databases = new();
        private readonly MongoBackupService _backupService = new();
        private readonly MongoRestoreService _restoreService = new();
        private CancellationTokenSource? _cts;

        private static readonly string SettingsPath = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MongoMigrationTool", "settings.json");

        public MainWindow()
        {
            InitializeComponent();
            DatabasesGrid.ItemsSource = _databases;
            LoadSettings();
        }

        private void Mode_Changed(object sender, RoutedEventArgs e)
        {
            if (TxtTargetConn == null) return;

            var isRestore = RadioRestore.IsChecked == true;
            TxtTargetConn.IsEnabled = isRestore;
            TxtTargetConn.Foreground = isRestore
                ? System.Windows.Media.Brushes.Black
                : System.Windows.Media.Brushes.Gray;
            GbDatabases.Header = isRestore ? "Databases to Restore" : "Databases to Backup";
            BtnStart.Content = isRestore ? "▶   Start Restore" : "▶   Start Backup";
        }

        private void BrowseFolder_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "Select backup folder",
                SelectedPath = TxtBackupFolder.Text
            };
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                TxtBackupFolder.Text = dialog.SelectedPath;
        }

        private void AddRow_Click(object sender, RoutedEventArgs e)
        {
            _databases.Add(new DatabaseMappingItem());
        }

        private void RemoveRow_Click(object sender, RoutedEventArgs e)
        {
            if (DatabasesGrid.SelectedItem is DatabaseMappingItem selected)
                _databases.Remove(selected);
        }

        private async void Start_Click(object sender, RoutedEventArgs e)
        {
            var settings = BuildSettings();
            if (settings == null) return;

            SaveSettings(settings);
            SetRunning(true);
            TxtLog.Clear();
            _cts = new CancellationTokenSource();

            void Log(string msg)
            {
                var line = $"[{DateTime.Now:HH:mm:ss}]  {msg}";
                Dispatcher.Invoke(() =>
                {
                    TxtLog.AppendText(line + Environment.NewLine);
                    TxtLog.ScrollToEnd();
                    TxtStatus.Text = msg.Length > 60 ? msg[..60] + "..." : msg;
                });
            }

            try
            {
                if (RadioBackup.IsChecked == true)
                    await _backupService.BackupAsync(settings, Log, _cts.Token);
                else
                    await _restoreService.RestoreAsync(settings, Log, _cts.Token);

                TxtStatus.Text = _cts.Token.IsCancellationRequested ? "Cancelled." : "Finished successfully.";
            }
            catch (OperationCanceledException)
            {
                Log("Operation cancelled.");
                TxtStatus.Text = "Cancelled.";
            }
            catch (Exception ex)
            {
                Log($"ERROR: {ex.Message}");
                TxtStatus.Text = "Failed — see log for details.";
            }
            finally
            {
                SetRunning(false);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            _cts?.Cancel();
            TxtStatus.Text = "Cancelling...";
        }

        private MongoMigrationSettings? BuildSettings()
        {
            if (string.IsNullOrWhiteSpace(TxtSourceConn.Text))
            {
                System.Windows.MessageBox.Show("Source connection string is required.", "Validation",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }
            if (RadioRestore.IsChecked == true && string.IsNullOrWhiteSpace(TxtTargetConn.Text))
            {
                System.Windows.MessageBox.Show("Target connection string is required for Restore.", "Validation",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }
            if (string.IsNullOrWhiteSpace(TxtBackupFolder.Text))
            {
                System.Windows.MessageBox.Show("Backup folder path is required.", "Validation",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }
            if (!_databases.Any(d => !string.IsNullOrWhiteSpace(d.SourceDbName)))
            {
                System.Windows.MessageBox.Show("Add at least one database with a Source DB Name.", "Validation",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }

            return new MongoMigrationSettings
            {
                Mode = RadioBackup.IsChecked == true ? "Backup" : "Restore",
                BackupFolderPath = TxtBackupFolder.Text.Trim(),
                SourceConnectionString = TxtSourceConn.Text.Trim(),
                TargetConnectionString = string.IsNullOrWhiteSpace(TxtTargetConn.Text)
                    ? TxtSourceConn.Text.Trim()
                    : TxtTargetConn.Text.Trim(),
                Databases = _databases
                    .Where(d => !string.IsNullOrWhiteSpace(d.SourceDbName))
                    .Select(d => new DatabaseMapping
                    {
                        SourceDbName = d.SourceDbName.Trim(),
                        TargetDbName = d.TargetDbName?.Trim() ?? "",
                        Collections = string.IsNullOrWhiteSpace(d.Collections)
                            ? new List<string>()
                            : d.Collections.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
                    }).ToList()
            };
        }

        private void SetRunning(bool running)
        {
            BtnStart.IsEnabled = !running;
            BtnCancel.IsEnabled = running;
            ProgressBar.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            if (!running) TxtStatus.Text = "Ready.";
        }

        private void SaveSettings(MongoMigrationSettings settings)
        {
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SettingsPath)!);
                File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        private void LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath)) goto defaults;

                var json = File.ReadAllText(SettingsPath);
                var settings = JsonSerializer.Deserialize<MongoMigrationSettings>(json);
                if (settings == null) goto defaults;

                TxtSourceConn.Text = settings.SourceConnectionString;
                TxtTargetConn.Text = settings.TargetConnectionString;
                TxtBackupFolder.Text = settings.BackupFolderPath;
                RadioBackup.IsChecked = settings.Mode != "Restore";
                RadioRestore.IsChecked = settings.Mode == "Restore";

                foreach (var db in settings.Databases)
                {
                    _databases.Add(new DatabaseMappingItem
                    {
                        SourceDbName = db.SourceDbName,
                        TargetDbName = db.TargetDbName,
                        Collections = string.Join(", ", db.Collections)
                    });
                }
                return;
            }
            catch { }

            defaults:
            _databases.Add(new DatabaseMappingItem { SourceDbName = "HotelBeds_Contents" });
            _databases.Add(new DatabaseMappingItem { SourceDbName = "Dida_Contents" });
            _databases.Add(new DatabaseMappingItem { SourceDbName = "Tbo_Contents" });
        }
    }
}
