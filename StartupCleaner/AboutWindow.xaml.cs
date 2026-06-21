using System;
using System.Diagnostics;
using System.Windows;
using StartupCleaner.Services;

namespace StartupCleaner;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();

        AppNameText.Text = AppInfo.DisplayName;
        VersionText.Text = $"Version {AppInfo.Version}";
        ProjectSummaryText.Text = AppInfo.ProjectSummary;
        AuthorNameText.Text = $"{AppInfo.AuthorDisplayName} / {AppInfo.AuthorGreekName}";
        AuthorRoleText.Text = AppInfo.AuthorRole;
        AuthorBioText.Text = AppInfo.AuthorBio;
        SupportTextBlock.Text = AppInfo.SupportText;
    }

    private void GitHubProfileButton_Click(object sender, RoutedEventArgs e)
    {
        OpenUrl(AppInfo.GitHubProfileUrl);
    }

    private void ProjectButton_Click(object sender, RoutedEventArgs e)
    {
        OpenUrl(AppInfo.ProjectUrl);
    }

    private void IssuesButton_Click(object sender, RoutedEventArgs e)
    {
        OpenUrl(AppInfo.IssuesUrl);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                ex.Message,
                "Could not open link",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}
