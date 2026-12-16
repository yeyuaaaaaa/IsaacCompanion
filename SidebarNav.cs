using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly DungeonButton[] navigation = new DungeonButton[8];
    readonly DungeonButton sidebarSummary = new DungeonButton(), sidebarRoutes = new DungeonButton();

    Control BuildNavigation()
    {
        var rail = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 15,
            Margin = Padding.Empty, Padding = new Padding(8, 5, 8, 8), BackColor = DungeonTheme.Night };
        rail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        int row = 0;
        AddNavHeading(rail, ref row, "本局辅助");
        AddNavPage(rail, ref row, 1, "房间与追踪", Glyph.Stairs, 1);
        AddNavButton(rail, ref row, sidebarSummary, "本局结算", Glyph.Book, () => OpenRunSection(3));
        AddNavPage(rail, ref row, 6, "向导问答", Glyph.Search);
        AddNavHeading(rail, ref row, "全收集");
        AddNavPage(rail, ref row, 2, "成就与图鉴", Glyph.Book);
        AddNavButton(rail, ref row, sidebarRoutes, "路线与标记", Glyph.Pin, () => OpenRunSection(4));
        AddNavPage(rail, ref row, 4, "挑战清单", Glyph.Trophy);
        AddNavHeading(rail, ref row, "单人修改");
        AddNavPage(rail, ref row, 0, "修改与测试", Glyph.Heart);
        AddNavPage(rail, ref row, 3, "给予与搭配", Glyph.Chest);
        AddNavHeading(rail, ref row, "存档与设置");
        AddNavPage(rail, ref row, 7, "Mod 加装", Glyph.Chest);
        AddNavPage(rail, ref row, 5, "存档与偏好", Glyph.Key);
        rail.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        return rail;
    }

    void AddNavPage(TableLayoutPanel rail, ref int row, int index, string text, Glyph icon, int view = -1)
    {
        var button = new DungeonButton();
        navigation[index] = button;
        AddNavButton(rail, ref row, button, text, icon, () => {
            if (view >= 0) OpenRunSection(view);
            else ShowPage(index);
        });
    }

    static void AddNavHeading(TableLayoutPanel rail, ref int row, string text)
    {
        rail.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
        rail.Controls.Add(new Label { Text = text, Font = DungeonTheme.LabelType, ForeColor = DungeonTheme.Important,
            Margin = new Padding(8, 3, 0, 0), TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, row++);
    }

    static void AddNavButton(TableLayoutPanel rail, ref int row, DungeonButton button, string text, Glyph emblem, Action open)
    {
        rail.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        button.Text = text;
        button.Emblem = emblem;
        button.Kind = DungeonButtonKind.Navigation;
        button.Dock = DockStyle.Fill;
        button.Margin = new Padding(0, 0, 0, 2);
        button.Click += delegate { open(); };
        rail.Controls.Add(button, 0, row++);
    }

    void OpenRunSection(int view)
    {
        ShowPage(1);
        SelectRunView(view);
    }

    void RefreshSidebarSelection()
    {
        bool summary = selectedPage == 1 && runView == 3;
        bool routes = selectedPage == 1 && (runView == 2 || runView == 4);
        SetNavSelection(sidebarSummary, summary);
        SetNavSelection(sidebarRoutes, routes);
        for (int i = 0; i < navigation.Length; i++)
            SetNavSelection(navigation[i], selectedPage == i && (i != 1 || (!summary && !routes)));
    }

    static void SetNavSelection(DungeonButton button, bool selected)
    {
        if (button == null || button.IsLit == selected) return;
        button.IsLit = selected;
        button.Invalidate();
    }
}
