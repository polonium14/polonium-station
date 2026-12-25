using System.Globalization;
using System.Text;
using Robust.Shared.ContentPack;
using Robust.Shared.Replays;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Replay;

public sealed partial class ReplayViewerSystem
{
    private static readonly ResPath BookmarkDirectory = new("/replay_bookmarks");
    private const int MaxBookmarkNameLength = 64;

    private readonly List<ReplayBookmark> _bookmarks = new();
    private ResPath? _bookmarkFile;

    public IReadOnlyList<ReplayBookmark> Bookmarks => _bookmarks;

    public event Action? BookmarksChanged;

    private void LoadBookmarks(MappingDataNode metadata)
    {
        _bookmarks.Clear();
        _bookmarkFile = GetBookmarkFile(metadata);

        if (_bookmarkFile is { } file && _res.UserData.Exists(file))
        {
            try
            {
                var duration = GetDuration().TotalSeconds;
                foreach (var line in _res.UserData.ReadAllText(file).Split('\n'))
                {
                    var parts = line.TrimEnd('\r').Split('\t', 2);
                    if (parts.Length != 2
                        || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
                        || !double.IsFinite(seconds)
                        || seconds < 0
                        || seconds > duration)
                        continue;

                    var name = CleanBookmarkName(parts[1]);
                    if (name.Length == 0)
                        name = NextDefaultBookmarkName();

                    _bookmarks.Add(new ReplayBookmark(TimeSpan.FromSeconds(seconds), name));
                }
            }
            catch (Exception e)
            {
                Log.Warning($"Could not read replay bookmarks from {file}: {e}");
            }
        }

        SortBookmarks();
        BookmarksChanged?.Invoke();
    }

    private void ClearBookmarks()
    {
        _bookmarks.Clear();
        _bookmarkFile = null;
        BookmarksChanged?.Invoke();
    }

    public void AddBookmark()
    {
        if (!Active)
            return;

        _bookmarks.Add(new ReplayBookmark(GetCurrentTime(), NextDefaultBookmarkName()));
        SortBookmarks();
        SaveBookmarks();
        BookmarksChanged?.Invoke();
    }

    /// <summary>
    /// Renames a bookmark and returns the name it ends up with. An empty name keeps the old one.
    /// </summary>
    public string RenameBookmark(ReplayBookmark bookmark, string name)
    {
        name = CleanBookmarkName(name);
        if (name.Length == 0 || !_bookmarks.Contains(bookmark) || bookmark.Name == name)
            return bookmark.Name;

        // No change event: the name field already shows the new name, and rebuilding the list would steal its focus.
        bookmark.Name = name;
        SaveBookmarks();
        return name;
    }

    public void RemoveBookmark(ReplayBookmark bookmark)
    {
        if (!_bookmarks.Remove(bookmark))
            return;

        SaveBookmarks();
        BookmarksChanged?.Invoke();
    }

    private string NextDefaultBookmarkName()
    {
        for (var number = _bookmarks.Count + 1; ; number++)
        {
            var name = Loc.GetString("replay-viewer-bookmark-default-name", ("number", number));
            if (!HasBookmarkNamed(name))
                return name;
        }
    }

    private bool HasBookmarkNamed(string name)
    {
        foreach (var bookmark in _bookmarks)
        {
            if (bookmark.Name == name)
                return true;
        }

        return false;
    }

    private void SortBookmarks()
    {
        _bookmarks.Sort((a, b) => a.Time.CompareTo(b.Time));
    }

    private void SaveBookmarks()
    {
        if (_bookmarkFile is not { } file)
            return;

        try
        {
            if (_bookmarks.Count == 0)
            {
                if (_res.UserData.Exists(file))
                    _res.UserData.Delete(file);

                return;
            }

            var text = new StringBuilder();
            foreach (var bookmark in _bookmarks)
            {
                text.Append(bookmark.Time.TotalSeconds.ToString("R", CultureInfo.InvariantCulture))
                    .Append('\t')
                    .Append(bookmark.Name)
                    .Append('\n');
            }

            _res.UserData.CreateDir(BookmarkDirectory);
            _res.UserData.WriteAllText(file, text.ToString());
        }
        catch (Exception e)
        {
            Log.Warning($"Could not save replay bookmarks to {file}: {e}");
        }
    }

    private static string CleanBookmarkName(string name)
    {
        name = name.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ').Trim();
        return name.Length > MaxBookmarkNameLength ? name[..MaxBookmarkNameLength] : name;
    }

    private static ResPath? GetBookmarkFile(MappingDataNode metadata)
    {
        var key = new StringBuilder();
        foreach (var field in new[] { ReplayConstants.MetaKeyName, ReplayConstants.MetaKeyTime })
        {
            if (ReadValue(metadata, field) is not { } value)
                continue;

            if (key.Length > 0)
                key.Append('_');

            foreach (var c in value)
            {
                key.Append(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_');
            }
        }

        if (key.Length == 0)
            return null;

        return BookmarkDirectory / $"{key}.txt";
    }
}

public sealed class ReplayBookmark(TimeSpan time, string name)
{
    public readonly TimeSpan Time = time;
    public string Name = name;
}
