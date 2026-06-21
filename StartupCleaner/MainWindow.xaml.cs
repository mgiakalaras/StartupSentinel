using System;
using System.IO;
using System.Linq;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Data;
using StartupCleaner.Helpers;
using StartupCleaner.Models;
using StartupCleaner.Services;

namespace StartupCleaner;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<StartupItem> _items = new();
    private ICollectionView? _itemsView;

    public MainWindow()
    {
        InitializeComponent();
        _itemsView = CollectionViewSource.GetDefaultView(_items);
        _itemsView.Filter = FilterStartupItems;
        StartupGrid.ItemsSource = _itemsView;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Title = $"{AppInfo.DisplayName} {AppInfo.Version}";

        var isAdmin = WindowsAdminHelper.IsRunningAsAdministrator();

        AdminStatusText.Text = isAdmin
            ? "Running as administrator. System-wide startup entries can be removed."
            : "Running as normal user. HKLM/Common Startup entries will need administrator permissions.";

        RunAsAdminButton.IsEnabled = !isAdmin;
        RunAsAdminButton.Content = isAdmin ? "Already admin" : "Restart as admin";

        RefreshStartupItems();
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshStartupItems();
    }

    private void HideSystemItemsCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        RefreshFilteredView();
    }

    private void ShowDisabledOnlyCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        RefreshFilteredView();
    }

    private void ShowScheduledTasksCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        RefreshFilteredView();
    }

    private void RefreshFilteredView()
    {
        // Some CheckBox events can fire during InitializeComponent(), before
        // the ICollectionView and the summary controls have been initialized.
        if (_itemsView is null || SummaryText is null)
            return;

        _itemsView.Refresh();
        UpdateSummary();
    }

    private void RefreshStartupItems()
    {
        try
        {
            _items.Clear();
            foreach (var item in StartupScanner.ScanAll())
                _items.Add(item);

            _itemsView?.Refresh();
            UpdateSummary();
            UpdateDetailsPanel();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Scan failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool FilterStartupItems(object obj)
    {
        if (obj is not StartupItem item)
            return false;

        if (HideSystemItemsCheckBox.IsChecked == true && item.IsMicrosoftOrSystemItem)
            return false;

        if (ShowDisabledOnlyCheckBox.IsChecked == true && !IsDisabledOrCleanupRecord(item))
            return false;

        if (ShowScheduledTasksCheckBox.IsChecked != true && item.Type == StartupItemType.ScheduledTask)
            return false;

        return true;
    }

    private static bool IsDisabledOrCleanupRecord(StartupItem item)
    {
        return item.IsRemovalSupported
               && (item.Type == StartupItemType.StartupApprovedRecord
                   || item.Status.StartsWith("Disabled", StringComparison.OrdinalIgnoreCase));
    }

    private void UpdateSummary()
    {
        var total = _items.Count;
        var disabledOrCleanup = _items.Count(IsDisabledOrCleanupRecord);
        var scheduledTasks = _items.Count(i => i.Type == StartupItemType.ScheduledTask);
        var visible = _itemsView?.Cast<object>().Count() ?? 0;
        SummaryText.Text = $"Showing {visible} of {total} item(s). Disabled / cleanup records: {disabledOrCleanup}. Logon/startup scheduled tasks: {scheduledTasks}.";
    }

    private void RemoveSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        var selectedItems = _items.Where(i => i.IsSelected).ToList();

        if (selectedItems.Count == 0)
        {
            MessageBox.Show(this, "Select one or more startup items first.", "Nothing selected", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var unsupportedItems = selectedItems.Where(i => !i.IsRemovalSupported).ToList();
        var removableItems = selectedItems.Where(i => i.IsRemovalSupported).ToList();

        if (removableItems.Count == 0)
        {
            MessageBox.Show(this,
                "The selected item(s) are currently read-only discovery entries. They cannot be removed in this version.",
                "Nothing removable selected",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var systemCount = removableItems.Count(i => i.IsMicrosoftOrSystemItem);
        var adminCount = removableItems.Count(i => i.RequiresAdmin);
        var stateRecordCount = removableItems.Count(i => i.Type == StartupItemType.StartupApprovedRecord);

        var warning = $"You are about to remove {removableItems.Count} startup item/record(s).\n\n" +
                      "This will NOT uninstall the applications.\n" +
                      "For normal entries it removes the startup registration.\n" +
                      "For state-record-only entries it removes the disabled/leftover Task Manager startup record.\n\n" +
                      $"State-record-only entries selected: {stateRecordCount}\n" +
                      $"Microsoft / system-looking items selected: {systemCount}\n" +
                      $"Admin-required items selected: {adminCount}\n" +
                      $"Read-only discovery entries skipped: {unsupportedItems.Count}\n\n" +
                      "A backup will be created before removal. Continue?";

        var confirm = MessageBox.Show(this, warning, "Confirm removal", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes)
            return;

        var results = removableItems.Select(StartupRemovalService.Remove).ToList();
        var successCount = results.Count(r => r.Success);
        var failed = results.Where(r => !r.Success).ToList();

        RefreshStartupItems();

        if (failed.Count == 0)
        {
            MessageBox.Show(this, $"Removed {successCount} startup item(s).", "Done", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var failedText = string.Join(Environment.NewLine, failed.Select(r => $"- {r.Item.Name}: {r.Message}"));
        MessageBox.Show(this,
            $"Removed {successCount} item(s).\n\nFailed:\n{failedText}",
            "Partial result",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        var backupCount = BackupService.LoadBackups().Count;

        if (backupCount == 0)
        {
            MessageBox.Show(this, "There are no backups to restore.", "Restore", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(this,
            $"Restore all {backupCount} available backup(s)?",
            "Restore backups",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
            return;

        var results = StartupRestoreService.RestoreAllBackups();
        var successCount = results.Count(r => r.Success);
        var failed = results.Where(r => !r.Success).ToList();

        RefreshStartupItems();

        if (failed.Count == 0)
        {
            MessageBox.Show(this, $"Restored {successCount} item(s).", "Restore complete", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var failedText = string.Join(Environment.NewLine, failed.Select(r => $"- {r.Name}: {r.Message}"));
        MessageBox.Show(this,
            $"Restored {successCount} item(s).\n\nFailed:\n{failedText}",
            "Restore partial result",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private void StartupGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        UpdateDetailsPanel();
    }

    private void UpdateDetailsPanel()
    {
        if (StartupGrid.SelectedItem is not StartupItem item)
        {
            SelectedNameText.Text = "No item selected.";
            SelectedSourceText.Text = string.Empty;
            SelectedCommandText.Text = string.Empty;
            SelectedWarningText.Text = string.Empty;
            return;
        }

        SelectedNameText.Text = $"Name: {item.Name} | Status: {item.Status} | Cleanup type: {item.CleanupKindText}";
        SelectedSourceText.Text = $"Source: {item.SourceLocation}";
        SelectedCommandText.Text = $"Command / path: {item.Command}";

        if (item.Type == StartupItemType.StartupApprovedRecord)
            SelectedWarningText.Text = "This is a Task Manager/Settings startup state record only. Removing it cleans a disabled/leftover startup entry from the list, but some modern apps may recreate their startup task later.";
        else if (item.Type == StartupItemType.ScheduledTask)
            SelectedWarningText.Text = $"Read-only discovery entry. Trigger(s): {item.ScheduledTaskTriggerSummary}. Scheduled task removal will be added only after XML backup/restore is tested.";
        else if (item.IsMicrosoftOrSystemItem && item.RequiresAdmin)
            SelectedWarningText.Text = "Warning: this looks like a Microsoft/system item and requires administrator permissions.";
        else if (item.IsMicrosoftOrSystemItem)
            SelectedWarningText.Text = "Warning: this looks like a Microsoft/system item. Remove only if you are sure.";
        else if (item.RequiresAdmin)
            SelectedWarningText.Text = "This item requires administrator permissions to remove.";
        else
            SelectedWarningText.Text = string.Empty;
    }

    private void SelectDisabledButton_Click(object sender, RoutedEventArgs e)
    {
        var count = 0;

        foreach (var item in _items)
        {
            if (item.IsRemovalSupported && IsDisabledOrCleanupRecord(item) && FilterStartupItems(item))
            {
                item.IsSelected = true;
                count++;
            }
        }

        MessageBox.Show(this,
            $"Selected {count} disabled / cleanup record item(s). Review the list before pressing Remove selected.",
            "Select disabled",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void SelectCurrentButton_Click(object sender, RoutedEventArgs e)
    {
        if (StartupGrid.SelectedItem is StartupItem item)
            item.IsSelected = true;
    }

    private void OpenLocationButton_Click(object sender, RoutedEventArgs e)
    {
        if (StartupGrid.SelectedItem is not StartupItem item)
        {
            MessageBox.Show(this, "Select an item first.", "Open location", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string? pathToOpen = null;

        if (!string.IsNullOrWhiteSpace(item.FilePath))
        {
            pathToOpen = Path.GetDirectoryName(item.FilePath);
        }
        else
        {
            var exePath = CommandInfoService.TryExtractExecutablePath(item.Command);
            if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(exePath))
                pathToOpen = Path.GetDirectoryName(exePath);
        }

        if (string.IsNullOrWhiteSpace(pathToOpen) || !Directory.Exists(pathToOpen))
        {
            MessageBox.Show(this, "Could not resolve a valid file location for this item.", "Open location", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = pathToOpen,
            UseShellExecute = true
        });
    }

    private void RunAsAdminButton_Click(object sender, RoutedEventArgs e)
    {
        if (WindowsAdminHelper.IsRunningAsAdministrator())
        {
            MessageBox.Show(this, "The app is already running as administrator.", "Administrator mode", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(this,
            "This will close the current window and reopen the app with administrator permissions." + Environment.NewLine + Environment.NewLine +
            "Windows will show a UAC prompt. Continue?",
            "Restart as administrator",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
            return;

        if (WindowsAdminHelper.TryRestartAsAdministrator(out var errorMessage))
        {
            Application.Current.Shutdown();
            return;
        }

        MessageBox.Show(this, errorMessage, "Could not restart as administrator", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void OpenBackupFolderButton_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(BackupService.AppDataRoot);

        Process.Start(new ProcessStartInfo
        {
            FileName = BackupService.AppDataRoot,
            UseShellExecute = true
        });
    }

    private void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        var aboutWindow = new AboutWindow
        {
            Owner = this
        };

        aboutWindow.ShowDialog();
    }
}

