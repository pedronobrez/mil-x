namespace MilX.Desktop.Gamepad;

public enum BrowserEntryKind { Place, Parent, Folder, File }

/// <summary>One line of the in-application file browser.</summary>
public sealed record BrowserEntry(BrowserEntryKind Kind, string Name, string Path, bool Selectable)
{
    public string Display => Kind switch
    {
        BrowserEntryKind.Place => "★  " + Name,
        BrowserEntryKind.Parent => "⬑  ..",
        BrowserEntryKind.Folder => (Selectable ? "◆  " : "▸  ") + Name,
        _ => "    " + Name,
    };
}

public enum BrowserPurpose { OpenFiles, OpenFolder, Save }

/// <summary>
/// What the controller's file browser lists. macOS's own open and save panels live outside the
/// application, where the controller cannot reach, so while the controller is being used the
/// dialogs are answered by this browser instead: folders to walk into, the files the dialog asked
/// for, and a few places to jump to. Pure file-system logic, tested without a window.
///
/// A folder whose name matches a pattern (an Agilent or Bruker <c>.d</c>) is a file to choose, not
/// a folder to enter, the way MS data treats it.
/// </summary>
public sealed class FileBrowserModel
{
    private readonly IReadOnlyList<string> _patterns;

    public FileBrowserModel(BrowserPurpose purpose, IReadOnlyList<string> patterns, string? startFolder)
    {
        Purpose = purpose;
        _patterns = patterns.Where(p => !string.IsNullOrWhiteSpace(p) && p != "*" && p != "*.*").ToList();
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Folder = !string.IsNullOrWhiteSpace(startFolder) && Directory.Exists(startFolder) ? Path.GetFullPath(startFolder) : home;
    }

    public BrowserPurpose Purpose { get; }
    public string Folder { get; private set; }

    public IReadOnlyList<BrowserEntry> Entries()
    {
        var list = new List<BrowserEntry>();
        var parent = Directory.GetParent(Folder);
        if (parent is not null) list.Add(new BrowserEntry(BrowserEntryKind.Parent, "..", parent.FullName, false));
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(Folder).OrderBy(d => System.IO.Path.GetFileName(d), StringComparer.OrdinalIgnoreCase))
            {
                var name = System.IO.Path.GetFileName(dir);
                if (name.StartsWith('.')) continue;
                var isData = Purpose == BrowserPurpose.OpenFiles && Matches(name);
                list.Add(new BrowserEntry(BrowserEntryKind.Folder, name, dir, isData));
            }
            if (Purpose != BrowserPurpose.OpenFolder)
            {
                foreach (var file in Directory.EnumerateFiles(Folder).OrderBy(f => System.IO.Path.GetFileName(f), StringComparer.OrdinalIgnoreCase))
                {
                    var name = System.IO.Path.GetFileName(file);
                    if (name.StartsWith('.')) continue;
                    if (Purpose == BrowserPurpose.OpenFiles && _patterns.Count > 0 && !Matches(name)) continue;
                    list.Add(new BrowserEntry(BrowserEntryKind.File, name, file, true));
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            // a folder macOS has not granted is shown empty rather than failing
        }
        catch (IOException)
        {
        }
        foreach (var (name, path) in Places())
        {
            if (Directory.Exists(path) && !string.Equals(path, Folder, StringComparison.Ordinal))
                list.Add(new BrowserEntry(BrowserEntryKind.Place, name, path, false));
        }
        return list;
    }

    private static IEnumerable<(string Name, string Path)> Places()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return ("Home", home);
        yield return ("Desktop", System.IO.Path.Combine(home, "Desktop"));
        yield return ("Documents", System.IO.Path.Combine(home, "Documents"));
        yield return ("Downloads", System.IO.Path.Combine(home, "Downloads"));
        if (OperatingSystem.IsMacOS()) yield return ("Volumes", "/Volumes");
    }

    /// <summary>Walks into a folder (or a place, or up). False for a file.</summary>
    public bool Enter(BrowserEntry entry)
    {
        if (entry.Kind == BrowserEntryKind.File || (entry.Kind == BrowserEntryKind.Folder && entry.Selectable)) return false;
        if (!Directory.Exists(entry.Path)) return false;
        Folder = entry.Path;
        return true;
    }

    public bool Up()
    {
        var parent = Directory.GetParent(Folder);
        if (parent is null) return false;
        Folder = parent.FullName;
        return true;
    }

    /// <summary>Whether a name matches one of the dialog's patterns (<c>*.mzML</c>, <c>*.d</c>…), case ignored.</summary>
    public bool Matches(string name)
    {
        if (_patterns.Count == 0) return true;
        foreach (var p in _patterns)
        {
            if (p.StartsWith("*.", StringComparison.Ordinal))
            {
                if (name.EndsWith(p[1..], StringComparison.OrdinalIgnoreCase)) return true;
            }
            else if (string.Equals(name, p, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The path a save goes to: the typed name in the current folder, with the extension added when missing.</summary>
    public string SavePath(string name, string extension)
    {
        name = name.Trim();
        if (extension.Length > 0 && !name.EndsWith("." + extension, StringComparison.OrdinalIgnoreCase)) name += "." + extension;
        return System.IO.Path.Combine(Folder, name);
    }
}

/// <summary>Editing a text box from an on-screen keyboard: insert at the caret, erase before it.</summary>
public static class TextEditing
{
    public static (string Text, int Caret) Insert(string? text, int caret, string typed)
    {
        text ??= string.Empty;
        caret = Math.Clamp(caret, 0, text.Length);
        return (text.Insert(caret, typed), caret + typed.Length);
    }

    public static (string Text, int Caret) Backspace(string? text, int caret)
    {
        text ??= string.Empty;
        caret = Math.Clamp(caret, 0, text.Length);
        if (caret == 0) return (text, 0);
        return (text.Remove(caret - 1, 1), caret - 1);
    }
}
