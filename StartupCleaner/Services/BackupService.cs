using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using StartupCleaner.Models;

namespace StartupCleaner.Services;

public static class BackupService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string AppDataRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        AppInfo.AppDataFolderName);

    public static string BackupDirectory => Path.Combine(AppDataRoot, "Backups");
    public static string QuarantineDirectory => Path.Combine(AppDataRoot, "Quarantine");
    public static string RestoredBackupDirectory => Path.Combine(AppDataRoot, "RestoredBackups");

    public static string CreateBackup(StartupItem item, string? quarantinedFilePath = null)
    {
        Directory.CreateDirectory(BackupDirectory);

        var backup = new RemovedStartupItemBackup
        {
            Name = item.Name,
            Type = item.Type,
            SourceLocation = item.SourceLocation,
            Command = item.Command,
            Publisher = item.Publisher,
            Status = item.Status,
            RegistryHive = item.RegistryHive,
            RegistryPath = item.RegistryPath,
            RegistryValueName = item.RegistryValueName,
            RegistryValueKind = item.RegistryValueKind?.ToString(),
            StartupApprovedHive = item.StartupApprovedHive,
            StartupApprovedPath = item.StartupApprovedPath,
            StartupApprovedValueName = item.StartupApprovedValueName,
            StartupApprovedValueData = item.StartupApprovedValueData,
            OriginalFilePath = item.FilePath,
            QuarantinedFilePath = quarantinedFilePath
        };

        var safeName = MakeSafeFileName(item.Name);
        var backupFile = Path.Combine(
            BackupDirectory,
            $"{DateTime.Now:yyyyMMdd_HHmmss}_{safeName}_{backup.Id}.json");

        File.WriteAllText(backupFile, JsonSerializer.Serialize(backup, JsonOptions));
        return backupFile;
    }

    public static List<(string FilePath, RemovedStartupItemBackup Backup)> LoadBackups()
    {
        Directory.CreateDirectory(BackupDirectory);

        var backups = new List<(string FilePath, RemovedStartupItemBackup Backup)>();

        foreach (var file in Directory.EnumerateFiles(BackupDirectory, "*.json"))
        {
            try
            {
                var json = File.ReadAllText(file);
                var backup = JsonSerializer.Deserialize<RemovedStartupItemBackup>(json, JsonOptions);
                if (backup != null)
                    backups.Add((file, backup));
            }
            catch
            {
                // Ignore unreadable backup files; a production app should log this.
            }
        }

        return backups
            .OrderByDescending(x => x.Backup.RemovedAtUtc)
            .ToList();
    }

    public static void MarkBackupAsRestored(string backupFilePath)
    {
        Directory.CreateDirectory(RestoredBackupDirectory);
        var destination = Path.Combine(RestoredBackupDirectory, Path.GetFileName(backupFilePath));

        if (File.Exists(destination))
            destination = Path.Combine(RestoredBackupDirectory, $"{Path.GetFileNameWithoutExtension(backupFilePath)}_{Guid.NewGuid():N}.json");

        File.Move(backupFilePath, destination);
    }

    public static string GetUniqueQuarantinePath(string originalFilePath)
    {
        Directory.CreateDirectory(QuarantineDirectory);
        var timestampFolder = Path.Combine(QuarantineDirectory, DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(timestampFolder);

        var fileName = Path.GetFileName(originalFilePath);
        var destination = Path.Combine(timestampFolder, fileName);

        if (!File.Exists(destination))
            return destination;

        return Path.Combine(timestampFolder, $"{Path.GetFileNameWithoutExtension(fileName)}_{Guid.NewGuid():N}{Path.GetExtension(fileName)}");
    }

    private static string MakeSafeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');

        return string.IsNullOrWhiteSpace(name) ? "startup-item" : name;
    }
}
