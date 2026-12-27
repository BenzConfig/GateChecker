using System;
using System.IO;

namespace GateChecker.Infrastructure;

public enum HomePageType
{
    ComponentComposition,
    SulfurComposition
}

public static class HomePagePreference
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GateChecker",
        "home-page.txt");

    public static HomePageType CurrentPage { get; private set; } =
        HomePageType.ComponentComposition;

    public static void Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return;

            string value = File.ReadAllText(SettingsPath).Trim();

            if (Enum.TryParse(value, out HomePageType page))
            {
                CurrentPage = page;
            }
        }
        catch (IOException)
        {
            CurrentPage = HomePageType.ComponentComposition;
        }
        catch (UnauthorizedAccessException)
        {
            CurrentPage = HomePageType.ComponentComposition;
        }
    }

    public static bool Save(HomePageType page)
    {
        try
        {
            string? directory = Path.GetDirectoryName(SettingsPath);

            if (directory == null)
                return false;

            Directory.CreateDirectory(directory);
            File.WriteAllText(SettingsPath, page.ToString());

            CurrentPage = page;

            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}