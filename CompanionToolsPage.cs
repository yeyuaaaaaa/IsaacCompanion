using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly RoomJournal roomJournal = new RoomJournal();
    readonly DungeonButton compareRoom = new DungeonButton(), markRoom = new DungeonButton(), floorNotes = new DungeonButton();
    readonly DungeonButton compactCompare = new DungeonButton(), compactMark = new DungeonButton(), compactNotes = new DungeonButton();
    readonly DungeonButton unlockChain = new DungeonButton();
    RoomSnapshot reminderRoom;
    SaveState reminderSave;
    string recentMissingRoom, recentMissing, reminderSavePath;
    DateTime recentMissingUntil;

    Control BuildRoomTools(DataGridView grid)
    {
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        body.Controls.Add(grid, 0, 0);
        body.Controls.Add(roomSpin, 0, 1);
        body.Controls.Add(BuildRoomActions(false), 0, 2);
        roomToolsPane = body;
        SetupSpinChain(roomSpin, false);
        grid.SelectionChanged += delegate { RefreshRoomSpin(); };
        return body;
    }

    Control BuildRoomActions(bool compact)
    {
        var row = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty };
        var compare = compact ? compactCompare : compareRoom;
        var mark = compact ? compactMark : markRoom;
        var notes = compact ? compactNotes : floorNotes;
        Style(compare, "道具对比", Glyph.Book);
        Style(mark, "标记房间", Glyph.Pin);
        Style(notes, "本层标记", Glyph.Stairs);
        foreach (var button in new[] { compare, mark, notes })
        {
            button.Size = new Size(compact ? 114 : 135, compact ? 29 : 33);
            button.Enabled = false;
            row.Controls.Add(button);
        }
        compare.Click += delegate {
            var room = ActiveRoom();
            if (room != null && RoomChoices(room).Length >= 2)
                using (var dialog = CreateComparisonDialog(room)) dialog.ShowDialog(this);
        };
        mark.Click += delegate {
            var room = ActiveRoom();
            if (room == null || !room.HasLocation) return;
            var note = roomJournal.Toggle(room);
            if (note != null)
            {
                var missing = room.Ids.Distinct().Where(id => save != null && save.Collected(id) == false)
                    .Select(id => catalog.Items.Find(item => item.Id == id)).Where(item => item != null).ToArray();
                if (missing.Length > 0 && !quietMode.Checked) note.Text = "回来拿「" + String.Join("、", missing.Take(2).Select(item => item.Display)) + "」";
            }
            RefreshRoomActions();
        };
        notes.Click += delegate {
            var room = ActiveRoom();
            if (room == null || !room.HasLocation) return;
            using (var dialog = CreateRoomNotesDialog(room)) dialog.ShowDialog(this);
            RefreshRoomActions();
        };
        return row;
    }

    void ClearRoomTools()
    {
        roomJournal.Clear();
        recentMissing = recentMissingRoom = null;
        reminderRoom = null;
    }

    void RefreshRoomActions()
    {
        var room = ActiveRoom();
        bool located = room != null && room.HasLocation;
        if (reminderSavePath != currentSave)
        {
            reminderSavePath = currentSave;
            roomJournal.ClearReminders();
            recentMissing = recentMissingRoom = null;
            reminderRoom = null;
        }
        if (recentMissingRoom != null && (room == null || room.RoomKey != recentMissingRoom))
            recentMissing = recentMissingRoom = null;
        if (room != reminderRoom || save != reminderSave)
        {
            reminderRoom = room;
            reminderSave = save;
            int[] missing = roomJournal.NewMissing(room, save, catalog);
            if (missing.Length > 0)
            {
                recentMissingRoom = room.RoomKey;
                recentMissing = "发现缺件 · " + String.Join("、", missing.Take(3).Select(id => catalog.Items.Find(item => item.Id == id).Display));
                recentMissingUntil = DateTime.UtcNow.AddSeconds(6);
            }
        }
        bool canCompare = room != null && room.Ids.Distinct().Where(id => id == 0 || catalog.Items.Any(item => item.Id == id)).Take(2).Count() == 2;
        var note = roomJournal.Find(room);
        int count = located ? roomJournal.OnFloor(room).Count() : 0;
        compareRoom.Enabled = compactCompare.Enabled = canCompare;
        markRoom.Enabled = compactMark.Enabled = located;
        markRoom.Text = compactMark.Text = note == null ? "标记房间" : "取消标记";
        floorNotes.Enabled = compactNotes.Enabled = located;
        floorNotes.Text = compactNotes.Text = count == 0 ? "本层标记" : "本层标记 " + count;
    }

    string ActiveMissingReminder(RoomSnapshot room)
    {
        return !quietMode.Checked && room != null && DateTime.UtcNow < recentMissingUntil && room.RoomKey == recentMissingRoom ? recentMissing : null;
    }

    Entry[] RoomChoices(RoomSnapshot room)
    {
        return room.Ids.Distinct().Select(id => id == 0 ? new Entry { Id = 0, Name = "问号道具" }
            : catalog.Items.Find(item => item.Id == id)).Where(item => item != null).ToArray();
    }

    Form CreateComparisonDialog(RoomSnapshot room)
    {
        var items = RoomChoices(room);
        var dialog = CompanionDialog("房间道具对比", 712, 340);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(12, 8, 12, 8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 29));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var heading = new Label { Text = "补图鉴看「收集状态」，冲通关看「效果」和「持有联动」。", Dock = DockStyle.Fill, ForeColor = DungeonTheme.Paper, TextAlign = ContentAlignment.MiddleLeft };
        layout.Controls.Add(heading, 0, 0);
        layout.SetColumnSpan(heading, 2);
        for (int position = 0; position < 2; position++)
        {
            var picker = new DungeonComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = position == 0 ? "左侧道具" : "右侧道具" };
            StyleInput(picker);
            var description = CompanionText();
            foreach (var item in items) picker.Items.Add(item.Display);
            picker.SelectedIndexChanged += delegate {
                var item = items[picker.SelectedIndex];
                if (item.Id == 0) { description.Text = "问号道具\r\n\r\n身份被遮挡。"; return; }
                bool? collected = save == null ? null : save.Collected(item.Id);
                int type;
                if (!liveItemTypes.TryGetValue(item.Id, out type)) type = item.ItemType;
                description.Text = item.Display + "  #" + item.Id + "\r\n收集状态 · " + (collected == true ? "已收集" : collected == false ? "未收集" : "未知")
                    + "\r\n\r\n效果\r\n" + item.Effect + "\r\n\r\n持有联动\r\n" + ItemInteractions.For(item, room.Owned, catalog, type == 3);
            };
            picker.SelectedIndex = position;
            layout.Controls.Add(picker, position, 1);
            layout.Controls.Add(description, position, 2);
        }
        dialog.Controls.Add(layout);
        return dialog;
    }

    Form CreateRoomNotesDialog(RoomSnapshot current)
    {
        var dialog = CompanionDialog("本层房间标记", 630, 340);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 41));
        var list = new ListBox { Dock = DockStyle.Fill, AccessibleName = "本层标记列表" };
        var input = new TextBox { Dock = DockStyle.Fill, MaxLength = 80, AccessibleName = "标记内容" };
        StyleInput(list); StyleInput(input);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        var store = new DungeonButton(); var remove = new DungeonButton();
        Style(store, "保存标记", Glyph.Pin, true);
        Style(remove, "删除标记", Glyph.Cross);
        Action<RoomJournal.Note> populate = selected => {
            list.Items.Clear();
            foreach (var note in roomJournal.OnFloor(current)) list.Items.Add(note);
            if (selected != null && list.Items.Contains(selected)) list.SelectedItem = selected;
            else if (list.Items.Count > 0) list.SelectedIndex = 0;
        };
        list.SelectedIndexChanged += delegate {
            var note = list.SelectedItem as RoomJournal.Note;
            input.Text = note == null ? "" : note.Text;
            input.Enabled = store.Enabled = remove.Enabled = note != null;
        };
        store.Click += delegate {
            var note = list.SelectedItem as RoomJournal.Note;
            if (note == null || input.Text.Trim().Length == 0) return;
            note.Text = input.Text.Trim(); populate(note);
        };
        remove.Click += delegate {
            var note = list.SelectedItem as RoomJournal.Note;
            if (note == null) return;
            roomJournal.Remove(note); populate(null);
        };
        input.Enabled = store.Enabled = remove.Enabled = false;
        populate(roomJournal.Find(current));
        buttons.Controls.Add(store); buttons.Controls.Add(remove);
        layout.Controls.Add(list, 0, 0); layout.Controls.Add(input, 0, 1); layout.Controls.Add(buttons, 0, 2);
        dialog.Controls.Add(layout);
        return dialog;
    }

    void ConfigureUnlockChain()
    {
        Style(unlockChain, "前置链", Glyph.Stairs);
        unlockChain.Size = new Size(95, 31);
        unlockChain.Anchor = AnchorStyles.Right;
        unlockChain.Enabled = false;
        unlockChain.Click += delegate {
            var selected = SelectedLibraryEntry;
            if (selected == null) return;
            using (var dialog = CreateUnlockChainDialog(selected)) dialog.ShowDialog(this);
        };
    }

    Form CreateUnlockChainDialog(Entry selected)
    {
        var dialog = CompanionDialog(selected.Display + " · 解锁前置链", 626, 390);
        var view = CompanionText();
        bool defaultUnlock = false;
        var goal = selected.Item ? GetUnlockAchievement(selected, out defaultUnlock) : selected;
        view.Text = defaultUnlock ? selected.Display + " · 默认解锁" : UnlockChain.Describe(catalog, goal, save);
        dialog.Controls.Add(view);
        return dialog;
    }

    Form CompanionDialog(string title, int width, int height)
    {
        return new DungeonForm { Text = title, ClientSize = new Size(width, height), MinimumSize = new Size(width / 2, height / 2),
            StartPosition = FormStartPosition.CenterParent, BackColor = DungeonTheme.Surface, ForeColor = DungeonTheme.Paper,
            Font = Font, Icon = Icon, ShowInTaskbar = false, MaximizeBox = false, MinimizeBox = false };
    }

    static TextBox CompanionText()
    {
        var box = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
        StyleInput(box);
        return box;
    }
}
