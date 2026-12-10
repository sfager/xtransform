using System;
using System.Linq;
using System.IO;
using System.Text.Json;

namespace XTransform.Ide.Services;

/// <summary>Keeps the settings as JSON in one file, by default <c>%AppData%\XTransform.Ide\settings.json</c>.</summary>
internal sealed class JsonSettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions s_options = new JsonSerializerOptions { WriteIndented = true };

    private readonly string _path;

    /// <summary>Creates the service.</summary>
    /// <param name="path">The settings file.</param>
    public JsonSettingsService(string path) => _path = path;

    /// <summary>The default settings file.</summary>
    public static string DefaultPath => Path.Combine(DefaultFolder, "settings.json");

    /// <summary>The folder holding the settings and the error log.</summary>
    public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XTransform.Ide");

    /// <inheritdoc />
    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new AppSettings();
            }

            AppSettings settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path)) ?? new AppSettings();
            // A hand-edited file may hold nulls; the rest of the IDE can rely on the lists existing.
            settings.RecentFiles ??= new System.Collections.Generic.List<string>();
            settings.XPathHistory ??= new System.Collections.Generic.List<string>();
            settings.SchemaAssignments ??= new System.Collections.Generic.List<SchemaAssignment>();
            settings.SchemaAssignments.RemoveAll(a => a is null || string.IsNullOrWhiteSpace(a.Document) || a.Schemas is null || a.Schemas.Count == 0);
            foreach (SchemaAssignment assignment in settings.SchemaAssignments)
            {
                assignment.Schemas.RemoveAll(string.IsNullOrWhiteSpace);
            }

            settings.SchemaAssignments.RemoveAll(a => a.Schemas.Count == 0);
            settings.BreakpointSets ??= new System.Collections.Generic.List<BreakpointSet>();
            settings.BreakpointSets.RemoveAll(b => b is null || string.IsNullOrWhiteSpace(b.Document) || string.IsNullOrEmpty(b.TextHash) || b.Lines is null);
            foreach (BreakpointSet set in settings.BreakpointSets)
            {
                set.Lines.RemoveAll(line => line < 1);
                set.Conditions ??= new System.Collections.Generic.Dictionary<int, string>();
                foreach (int line in set.Conditions.Where(c => string.IsNullOrWhiteSpace(c.Value) || !set.Lines.Contains(c.Key)).Select(c => c.Key).ToList())
                {
                    set.Conditions.Remove(line);
                }
            }

            settings.BreakpointSets.RemoveAll(b => b.Lines.Count == 0);
            settings.RecentFiles.RemoveAll(string.IsNullOrWhiteSpace);
            settings.XPathHistory.RemoveAll(string.IsNullOrWhiteSpace);
            return settings;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new AppSettings();
        }
    }

    /// <inheritdoc />
    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            // Write beside the file and move it into place, so a crash mid-write never leaves half a settings file.
            string temp = _path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, s_options));
            if (File.Exists(_path))
            {
                File.Replace(temp, _path, null);
            }
            else
            {
                File.Move(temp, _path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not being able to remember a preference is not worth interrupting the user.
        }
    }
}
