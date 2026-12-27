using System;
using System.IO;
using System.Windows;

namespace GateChecker.Infrastructure;

public static class LanguageManager
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GateChecker",
        "language.txt");

    public static string CurrentLanguage { get; private set; } = "Russian";

    public static void Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return;

            string savedLanguage = File.ReadAllText(SettingsPath).Trim();

            if (savedLanguage is "Russian" or "English")
            {
                SetLanguage(savedLanguage);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public static void SetLanguage(string language)
    {
        if (CurrentLanguage == language)
            return;

        var dictionaries = Application.Current.Resources.MergedDictionaries;

        ResourceDictionary? oldLanguageDictionary = null;

        foreach (var dictionary in dictionaries)
        {
            if (dictionary.Source?.OriginalString.Contains("/Resources/Languages/") == true)
            {
                oldLanguageDictionary = dictionary;
                break;
            }
        }

        if (oldLanguageDictionary != null)
        {
            dictionaries.Remove(oldLanguageDictionary);
        }

        dictionaries.Add(
            new ResourceDictionary
            {
                Source = new Uri(
                    $"/Resources/Languages/{language}.xaml",
                    UriKind.Relative)
            });

        CurrentLanguage = language;
        SaveLanguage(language);
    }

    private static void SaveLanguage(string language)
    {
        try
        {
            string? directory = Path.GetDirectoryName(SettingsPath);
            if (directory == null)
                return;

            Directory.CreateDirectory(directory);
            File.WriteAllText(SettingsPath, language);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
