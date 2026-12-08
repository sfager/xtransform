using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Fakes;

/// <summary>An in-memory file system.</summary>
internal sealed class FakeFileService : IFileService
{
    public Dictionary<string, FileContent> Files { get; } = new Dictionary<string, FileContent>(StringComparer.OrdinalIgnoreCase);

    public List<string> Writes { get; } = new List<string>();

    public bool FailWrites { get; set; }

    public FileContent Read(string path) =>
        Files.TryGetValue(path, out FileContent? content) ? content : throw new FileNotFoundException("No such file", path);

    public void Write(string path, string text, Encoding encoding)
    {
        if (FailWrites)
        {
            throw new IOException("Disk full");
        }

        Files[path] = new FileContent(text, encoding);
        Writes.Add(path);
    }
}

/// <summary>Returns the paths the test queued, or null (cancelled) when none is left.</summary>
internal sealed class FakeFileDialogService : IFileDialogService
{
    public Queue<string?> OpenAnswers { get; } = new Queue<string?>();

    public Queue<string?> SaveAnswers { get; } = new Queue<string?>();

    public string? LastSuggestedName { get; private set; }

    public string? PickOpenFile() => OpenAnswers.Count > 0 ? OpenAnswers.Dequeue() : null;

    public string? PickSaveFile(string suggestedName)
    {
        LastSuggestedName = suggestedName;
        return SaveAnswers.Count > 0 ? SaveAnswers.Dequeue() : null;
    }
}

/// <summary>Records what the user was told and answers save prompts with a preset choice.</summary>
internal sealed class FakeMessageService : IMessageService
{
    public SaveChoice Choice { get; set; } = SaveChoice.Cancel;

    public List<string> Prompts { get; } = new List<string>();

    public List<string> Errors { get; } = new List<string>();

    public SaveChoice ConfirmSave(string documentName)
    {
        Prompts.Add(documentName);
        return Choice;
    }

    public void ShowError(string title, string message) => Errors.Add(title);
}
