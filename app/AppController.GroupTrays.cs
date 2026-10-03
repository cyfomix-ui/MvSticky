using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using MvSticky.Models;
using MvSticky.Services;
using MvSticky.Windows;

namespace MvSticky;

public sealed partial class AppController
{
    private GroupTrayStore? _groupTrayStore;
    private readonly List<GroupTray> _groupTrays = new();
    private readonly Dictionary<Guid, GroupTrayWindow> _groupTrayWindows = new();
    private readonly DispatcherTimer _groupTrayRefreshTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(90) };
    private readonly Dictionary<Guid, Rect> _noteDragTrayBounds = new();
    private readonly Dictionary<Guid, (double Left, double Top)> _trayDragNotePositions = new();
    private HashSet<Guid> _noteDragIds = new();
    private (double Left, double Top) _noteDragStart;
    private (double Left, double Top) _trayDragStart;
    private Guid? _draggingTrayId;
    private bool _groupTraysLoaded;
    private bool _groupTraySaveBlocked;
    private bool _groupTraySaveErrorShown;

    private void LoadGroupTrays()
    {
        _groupTrayStore = new GroupTrayStore(_store.DataDirectory);
        _groupTrayRefreshTimer.Tick += (_, _) => { _groupTrayRefreshTimer.Stop(); RefreshGroupTrays(); };
        try
        {
            _groupTrays.AddRange(_groupTrayStore.Load());
            _groupTraysLoaded = true;
        }
        catch (Exception ex)
        {
            _groupTraySaveBlocked = true;
            System.Windows.MessageBox.Show(ex.Message, "MvSticky", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private IReadOnlyList<(Guid Id, string Title)> GetGroupTrayMenuEntries() => _groupTrays
        .OrderBy(t => t.Title, StringComparer.CurrentCultureIgnoreCase)
        .Select(t => (t.Id, t.Title))
        .ToList();

    private bool TryExecuteGroupTrayCommand(string command)
    {
        if (command == "GroupTrayNew")
        {
            CreateGroupTrayFromSelection();
            return true;
        }
        if (command == "GroupTrayRemove")
        {
            if (_groupTraySaveBlocked) return true;
            RemoveNotesFromOtherTrays(GetSelectedTrayNoteIds());
            SaveGroupTrays();
            RefreshGroupTrays();
            return true;
        }
        if (command.StartsWith("GroupTrayAdd:", StringComparison.Ordinal) &&
            Guid.TryParse(command["GroupTrayAdd:".Length..], out var trayId))
        {
            AddSelectionToGroupTray(trayId);
            return true;
        }
        return false;
    }

    private List<Guid> GetSelectedTrayNoteIds() => _desktopSelectedNoteIds
        .Where(id => _notes.Any(n => n.Id == id) && _windows.TryGetValue(id, out var window) && window.IsVisible)
        .ToList();

    private void CreateGroupTrayFromSelection()
    {
        var ids = GetSelectedTrayNoteIds();
        if (ids.Count < 2 || _groupTraySaveBlocked) return;
        var title = PromptGroupTrayTitle(UiText.T($"グループ {_groupTrays.Count + 1}", $"Group {_groupTrays.Count + 1}"));
        if (title is null) return;
        RemoveNotesFromOtherTrays(ids);
        _groupTrays.Add(new GroupTray { Title = title, NoteIds = ids });
        SaveGroupTrays();
        RefreshGroupTrays();
    }

    private void AddSelectionToGroupTray(Guid trayId)
    {
        var tray = _groupTrays.FirstOrDefault(t => t.Id == trayId);
        var ids = GetSelectedTrayNoteIds();
        if (tray is null || ids.Count < 2 || _groupTraySaveBlocked) return;
        RemoveNotesFromOtherTrays(ids, trayId);
        foreach (var id in ids)
            if (!tray.NoteIds.Contains(id)) tray.NoteIds.Add(id);
        SaveGroupTrays();
        RefreshGroupTrays();
    }

    private void RemoveNotesFromOtherTrays(IEnumerable<Guid> noteIds, Guid? keepTrayId = null)
    {
        var ids = noteIds.ToHashSet();
        foreach (var tray in _groupTrays)
        {
            if (tray.Id == keepTrayId) continue;
            tray.NoteIds.RemoveAll(ids.Contains);
        }
        _groupTrays.RemoveAll(t => t.NoteIds.Count == 0);
    }

    private static string? PromptGroupTrayTitle(string initialTitle)
    {
        using var form = new System.Windows.Forms.Form
        {
            Text = UiText.T("グループトレイのタイトル", "Group tray title"), Width = 430, Height = 160,
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen,
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false,
            BackColor = System.Drawing.Color.FromArgb(28, 28, 32), ForeColor = System.Drawing.Color.White
        };
        var label = new System.Windows.Forms.Label
        {
            Text = UiText.T("タイトル", "Title"), Left = 14, Top = 15, Width = 370
        };
        var box = new System.Windows.Forms.TextBox { Text = initialTitle, Left = 14, Top = 42, Width = 385 };
        var ok = new System.Windows.Forms.Button { Text = "OK", Left = 238, Top = 77, Width = 76, DialogResult = System.Windows.Forms.DialogResult.OK };
        var cancel = new System.Windows.Forms.Button { Text = UiText.T("キャンセル", "Cancel"), Left = 322, Top = 77, Width = 76, DialogResult = System.Windows.Forms.DialogResult.Cancel };
        form.Controls.AddRange(new System.Windows.Forms.Control[] { label, box, ok, cancel });
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        if (form.ShowDialog() != System.Windows.Forms.DialogResult.OK) return null;
        var title = box.Text.Trim();
        return title.Length == 0 ? null : title.Length > 80 ? title[..80] : title;
    }

    private void SaveGroupTrays()
    {
        if (_groupTraySaveBlocked || _groupTrayStore is null) return;
        try
        {
            _groupTrayStore.Save(_groupTrays);
            _groupTraySaveErrorShown = false;
        }
        catch (Exception ex)
        {
            if (_groupTraySaveErrorShown) return;
            _groupTraySaveErrorShown = true;
            System.Windows.MessageBox.Show(UiText.T("グループトレイを保存できませんでした。\n", "Could not save group trays.\n") + ex.Message,
                "MvSticky", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ScheduleGroupTrayRefresh()
    {
        if (!_groupTraysLoaded || _isExiting || _draggingTrayId.HasValue) return;
        _groupTrayRefreshTimer.Stop();
        _groupTrayRefreshTimer.Start();
    }

    private void RefreshGroupTrays()
    {
        if (!_groupTraysLoaded || _isExiting || _draggingTrayId.HasValue) return;
        var available = _notes.Select(n => n.Id).ToHashSet();
        var changed = false;
        foreach (var tray in _groupTrays)
            changed |= tray.NoteIds.RemoveAll(id => !available.Contains(id)) > 0;
        changed |= _groupTrays.RemoveAll(t => t.NoteIds.Count == 0) > 0;
        if (changed) SaveGroupTrays();

        foreach (var removedId in _groupTrayWindows.Keys.Except(_groupTrays.Select(t => t.Id)).ToList())
        {
            _groupTrayWindows[removedId].Close();
            _groupTrayWindows.Remove(removedId);
        }

        foreach (var tray in _groupTrays)
        {
            var bounds = tray.NoteIds
                .Select(id => _windows.TryGetValue(id, out var window) && window.IsVisible && window.WindowState != WindowState.Minimized
                    ? (Rect?)window.GetCurrentDesktopDisplayBounds() : null)
                .Where(r => r.HasValue)
                .Select(r => r!.Value)
                .ToList();
            if (bounds.Count == 0)
            {
                if (_groupTrayWindows.TryGetValue(tray.Id, out var hidden)) hidden.Hide();
                continue;
            }
            if (!_groupTrayWindows.TryGetValue(tray.Id, out var groupWindow))
            {
                groupWindow = new GroupTrayWindow(tray.Id, tray.Title);
                groupWindow.DragStarted += BeginGroupTrayDrag;
                groupWindow.LocationChanged += (_, _) => MoveGroupTrayMembers(groupWindow.TrayId);
                groupWindow.DragCompleted += CompleteGroupTrayDrag;
                groupWindow.RenameRequested += RenameGroupTray;
                groupWindow.TitleAppearanceChangeRequested += ChangeGroupTrayTitleAppearance;
                groupWindow.DeleteRequested += DeleteGroupTray;
                _groupTrayWindows[tray.Id] = groupWindow;
            }
            groupWindow.SetTrayTitle(tray.Title);
            groupWindow.SetTitleAppearance(tray.TitleFontSize, tray.TitleFontColor);
            var titleOffset = groupWindow.TitleBarHeight + 10;
            var frame = new Rect(
                bounds.Min(r => r.Left) - 17,
                bounds.Min(r => r.Top) - titleOffset,
                bounds.Max(r => r.Right) - bounds.Min(r => r.Left) + 34,
                bounds.Max(r => r.Bottom) - bounds.Min(r => r.Top) + titleOffset + 17);
            groupWindow.SetTrayBounds(frame);
            if (!groupWindow.IsVisible) groupWindow.Show();
            groupWindow.SendBehindNotes();
        }
    }

    private void BeginGroupTrayDrag(Guid trayId)
    {
        var tray = _groupTrays.FirstOrDefault(t => t.Id == trayId);
        if (tray is null || !_groupTrayWindows.TryGetValue(trayId, out var window)) return;
        _draggingTrayId = trayId;
        _trayDragStart = (window.Left, window.Top);
        _trayDragNotePositions.Clear();
        foreach (var id in tray.NoteIds)
            if (_windows.TryGetValue(id, out var noteWindow) && noteWindow.IsVisible)
                _trayDragNotePositions[id] = (noteWindow.Left, noteWindow.Top);
    }

    private void MoveGroupTrayMembers(Guid trayId)
    {
        if (_draggingTrayId != trayId || !_groupTrayWindows.TryGetValue(trayId, out var groupWindow)) return;
        var dx = groupWindow.Left - _trayDragStart.Left;
        var dy = groupWindow.Top - _trayDragStart.Top;
        foreach (var (id, start) in _trayDragNotePositions)
        {
            if (!_windows.TryGetValue(id, out var noteWindow)) continue;
            noteWindow.Left = start.Left + dx;
            noteWindow.Top = start.Top + dy;
        }
    }

    private void CompleteGroupTrayDrag(Guid trayId)
    {
        if (_draggingTrayId != trayId) return;
        _draggingTrayId = null;
        foreach (var id in _trayDragNotePositions.Keys)
        {
            if (!_windows.TryGetValue(id, out var window)) continue;
            window.FlushToModel();
            var note = _notes.FirstOrDefault(n => n.Id == id);
            if (note is not null) CaptureNoteHome(note);
        }
        _trayDragNotePositions.Clear();
        RefreshGroupTrays();
        Save();
    }

    private void ChangeGroupTrayTitleAppearance(Guid trayId, int wheelDelta, bool changeColor)
    {
        if (_groupTraySaveBlocked) return;
        var tray = _groupTrays.FirstOrDefault(t => t.Id == trayId);
        if (tray is null) return;
        tray.AdjustTitleAppearance(wheelDelta, changeColor);
        SaveGroupTrays();
        RefreshGroupTrays();
    }

    private void RenameGroupTray(Guid trayId)
    {
        if (_groupTraySaveBlocked) return;
        var tray = _groupTrays.FirstOrDefault(t => t.Id == trayId);
        if (tray is null) return;
        var title = PromptGroupTrayTitle(tray.Title);
        if (title is null) return;
        tray.Title = title;
        SaveGroupTrays();
        RefreshGroupTrays();
    }

    private void DeleteGroupTray(Guid trayId)
    {
        if (_groupTraySaveBlocked) return;
        if (_groupTrays.RemoveAll(t => t.Id == trayId) == 0) return;
        SaveGroupTrays();
        RefreshGroupTrays();
    }

    private void BeginTrayNoteDrag(Guid noteId)
    {
        _noteDragIds = _desktopSelectedNoteIds.Contains(noteId) && _desktopSelectedNoteIds.Count > 1
            ? _desktopSelectedNoteIds.ToHashSet() : new HashSet<Guid> { noteId };
        if (_windows.TryGetValue(noteId, out var window)) _noteDragStart = (window.Left, window.Top);
        _noteDragTrayBounds.Clear();
        foreach (var (id, trayWindow) in _groupTrayWindows)
            if (trayWindow.IsVisible)
                _noteDragTrayBounds[id] = new Rect(trayWindow.Left, trayWindow.Top, trayWindow.Width, trayWindow.Height);
    }

    private void CompleteTrayNoteDrag(Guid noteId)
    {
        if (!_windows.TryGetValue(noteId, out var leader)) return;
        var moved = Math.Abs(leader.Left - _noteDragStart.Left) + Math.Abs(leader.Top - _noteDragStart.Top) > 5;
        if (!moved) return;
        var center = new Point(leader.Left + leader.Width / 2, leader.Top + leader.Height / 2);
        var target = _noteDragTrayBounds.FirstOrDefault(pair => pair.Value.Contains(center)).Key;
        var changed = false;
        if (target != Guid.Empty)
        {
            var tray = _groupTrays.FirstOrDefault(t => t.Id == target);
            if (tray is not null)
            {
                RemoveNotesFromOtherTrays(_noteDragIds, target);
                foreach (var id in _noteDragIds)
                    if (!tray.NoteIds.Contains(id)) { tray.NoteIds.Add(id); changed = true; }
                changed = true;
            }
        }
        else
        {
            foreach (var tray in _groupTrays)
            {
                if (!_noteDragTrayBounds.TryGetValue(tray.Id, out var oldBounds)) continue;
                if (tray.NoteIds.All(_noteDragIds.Contains)) continue;
                foreach (var id in _noteDragIds.Where(tray.NoteIds.Contains).ToList())
                {
                    if (!_windows.TryGetValue(id, out var window)) continue;
                    var noteCenter = new Point(window.Left + window.Width / 2, window.Top + window.Height / 2);
                    if (!oldBounds.Contains(noteCenter)) changed |= tray.NoteIds.Remove(id);
                }
            }
            changed |= _groupTrays.RemoveAll(t => t.NoteIds.Count == 0) > 0;
        }
        _noteDragIds.Clear();
        _noteDragTrayBounds.Clear();
        if (changed) SaveGroupTrays();
        RefreshGroupTrays();
    }

    private void CloseGroupTrayWindows()
    {
        _groupTrayRefreshTimer.Stop();
        foreach (var window in _groupTrayWindows.Values.ToList()) window.Close();
        _groupTrayWindows.Clear();
    }
}
