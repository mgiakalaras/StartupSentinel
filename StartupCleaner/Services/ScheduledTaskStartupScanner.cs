using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using StartupCleaner.Models;

namespace StartupCleaner.Services;

public static class ScheduledTaskStartupScanner
{
    private const int TaskTriggerBoot = 8;
    private const int TaskTriggerLogon = 9;
    private const int TaskActionExec = 0;

    public static IEnumerable<StartupItem> ScanStartupTasks()
    {
        var results = new List<StartupItem>();

        try
        {
            var schedulerType = Type.GetTypeFromProgID("Schedule.Service");
            if (schedulerType == null)
                return results;

            dynamic service = Activator.CreateInstance(schedulerType)!;
            service.Connect();

            dynamic rootFolder = service.GetFolder("\\");
            ScanFolder(rootFolder, results);
        }
        catch (COMException)
        {
            // Task Scheduler may deny access to some systems or folders.
            // Keep scanning failure non-fatal; the classic startup scanners still work.
        }
        catch
        {
            // Keep this scanner best-effort for v0.1.6.
        }

        return results;
    }

    private static void ScanFolder(dynamic folder, List<StartupItem> results)
    {
        try
        {
            foreach (var taskObject in folder.GetTasks(0))
            {
                dynamic task = taskObject;

                string triggerSummary;
                if (!HasStartupTrigger(task, out triggerSummary))
                    continue;

                var taskPath = SafeString(() => task.Path);
                var taskName = SafeString(() => task.Name);
                var folderPath = GetFolderPathFromTaskPath(taskPath);
                var command = GetActionSummary(task);
                var author = GetAuthor(task);
                var publisher = string.IsNullOrWhiteSpace(author) ? CommandInfoService.GetPublisherFromCommand(command) : author;
                var enabled = SafeBool(() => task.Enabled, defaultValue: false);

                results.Add(new StartupItem
                {
                    Name = string.IsNullOrWhiteSpace(taskName) ? taskPath : taskName,
                    Type = StartupItemType.ScheduledTask,
                    SourceLocation = $"Scheduled Task: {taskPath}",
                    Command = string.IsNullOrWhiteSpace(command) ? "No executable action found or action is not accessible." : command,
                    Publisher = string.IsNullOrWhiteSpace(publisher) ? "Unknown" : publisher,
                    Status = enabled ? "Enabled" : "Disabled",
                    RequiresAdmin = IsLikelySystemTask(taskPath, publisher, command),
                    IsMicrosoftOrSystemItem = IsLikelySystemTask(taskPath, publisher, command),
                    IsRemovalSupported = false,
                    ScheduledTaskPath = taskPath,
                    ScheduledTaskFolderPath = folderPath,
                    ScheduledTaskName = taskName,
                    ScheduledTaskTriggerSummary = triggerSummary
                });
            }
        }
        catch
        {
            // Ignore inaccessible tasks in this folder.
        }

        try
        {
            foreach (var subFolderObject in folder.GetFolders(0))
            {
                dynamic subFolder = subFolderObject;
                ScanFolder(subFolder, results);
            }
        }
        catch
        {
            // Ignore inaccessible subfolders.
        }
    }

    private static bool HasStartupTrigger(dynamic task, out string triggerSummary)
    {
        triggerSummary = string.Empty;

        try
        {
            dynamic definition = task.Definition;
            dynamic triggers = definition.Triggers;
            var matches = new List<string>();

            foreach (var triggerObject in triggers)
            {
                dynamic trigger = triggerObject;
                int type = Convert.ToInt32(trigger.Type);

                if (type == TaskTriggerBoot)
                    matches.Add("At system startup");
                else if (type == TaskTriggerLogon)
                    matches.Add("At user logon");
            }

            triggerSummary = string.Join(", ", matches);
            return matches.Count > 0;
        }
        catch
        {
            return false;
        }
    }

    private static string GetActionSummary(dynamic task)
    {
        try
        {
            dynamic definition = task.Definition;
            dynamic actions = definition.Actions;
            var actionSummaries = new List<string>();

            foreach (var actionObject in actions)
            {
                dynamic action = actionObject;
                int type = Convert.ToInt32(action.Type);

                if (type != TaskActionExec)
                {
                    actionSummaries.Add($"Non-executable task action ({type})");
                    continue;
                }

                var path = SafeString(() => action.Path);
                var args = SafeString(() => action.Arguments);

                if (string.IsNullOrWhiteSpace(path))
                    continue;

                actionSummaries.Add(string.IsNullOrWhiteSpace(args) ? path : $"{path} {args}");
            }

            return string.Join(" | ", actionSummaries);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string GetAuthor(dynamic task)
    {
        try
        {
            dynamic definition = task.Definition;
            dynamic registrationInfo = definition.RegistrationInfo;
            return SafeString(() => registrationInfo.Author);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string GetFolderPathFromTaskPath(string taskPath)
    {
        if (string.IsNullOrWhiteSpace(taskPath))
            return "\\";

        var lastSlash = taskPath.LastIndexOf('\\');
        if (lastSlash <= 0)
            return "\\";

        return taskPath[..lastSlash];
    }

    private static bool IsLikelySystemTask(string taskPath, string publisher, string command)
    {
        if (taskPath.StartsWith("\\Microsoft\\", StringComparison.OrdinalIgnoreCase))
            return true;

        return CommandInfoService.IsProbablyMicrosoftOrSystemItem(taskPath, command, publisher);
    }

    private static string SafeString(Func<object?> getter)
    {
        try
        {
            return Convert.ToString(getter()) ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static bool SafeBool(Func<object?> getter, bool defaultValue)
    {
        try
        {
            var value = getter();
            return value is bool b ? b : Convert.ToBoolean(value);
        }
        catch
        {
            return defaultValue;
        }
    }
}
