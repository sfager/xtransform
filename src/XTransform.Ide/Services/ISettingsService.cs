namespace XTransform.Ide.Services;

/// <summary>Loads and saves <see cref="AppSettings"/>.</summary>
internal interface ISettingsService
{
    /// <summary>Reads the settings. A missing or damaged file gives the defaults; this never throws.</summary>
    /// <returns>The settings.</returns>
    public AppSettings Load();

    /// <summary>Writes the settings. A failure to write is swallowed: losing a preference must not stop the IDE closing.</summary>
    /// <param name="settings">The settings.</param>
    public void Save(AppSettings settings);
}
