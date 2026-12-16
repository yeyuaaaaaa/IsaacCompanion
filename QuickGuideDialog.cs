using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

internal sealed class QuickGuideDialog : DungeonForm
{
    public QuickGuideDialog()
    {
        Text = CompanionRelease.Title + " · 使用教程";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(660, 440);
        MinimumSize = new Size(400, 340);
        BackColor = DungeonTheme.Night;
        Padding = new Padding(14);
        ShowInTaskbar = false;
        var tabs = new TabControl { Dock = DockStyle.Fill, DrawMode = TabDrawMode.OwnerDrawFixed, AccessibleName = "教程章节" };
        tabs.DrawItem += delegate(object sender, DrawItemEventArgs args) {
            using (var fill = new SolidBrush(args.Index == tabs.SelectedIndex ? DungeonTheme.TableSelection : DungeonTheme.Surface)) args.Graphics.FillRectangle(fill, args.Bounds);
            TextRenderer.DrawText(args.Graphics, tabs.TabPages[args.Index].Text, tabs.Font, args.Bounds, DungeonTheme.Linen,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        };
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("quick_guide.txt"))
        using (var reader = new StreamReader(stream, Encoding.UTF8))
        {
            var sections = reader.ReadToEnd().Replace("\r\n", "\n").Split(new[] { "\n---\n" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var section in sections)
            {
                var lines = section.Trim().Split(new[] { '\n' }, 2);
                if (lines.Length != 2) continue;
                var page = new TabPage(lines[0]) { BackColor = DungeonTheme.Night, Padding = new Padding(12) };
                var body = new RichTextBox { Dock = DockStyle.Fill, ForeColor = DungeonTheme.Linen, BackColor = DungeonTheme.Night,
                    BorderStyle = BorderStyle.None, Font = DungeonTheme.LabelType, ReadOnly = true, WordWrap = true,
                    DetectUrls = false, ScrollBars = RichTextBoxScrollBars.Vertical, Text = lines[1].Replace("\n", "\r\n") };
                page.Controls.Add(body);
                tabs.TabPages.Add(page);
            }
        }
        var close = new DungeonButton { Dock = DockStyle.Right, Text = "关闭", Width = 96, DialogResult = DialogResult.Cancel };
        var foot = new Panel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(0, 7, 0, 0) };
        foot.Controls.Add(close);
        Controls.Add(tabs);
        Controls.Add(foot);
        CancelButton = close;
    }
}

internal sealed partial class PanelWindow
{
    Control BuildQuickGuideButton()
    {
        var button = new DungeonButton { Dock = DockStyle.Fill, Margin = new Padding(4, 4, 3, 4) };
        Style(button, "? 使用教程", Glyph.None);
        button.Click += delegate { ShowQuickGuide(); };
        return button;
    }

    void ShowQuickGuide()
    {
        using (var guide = new QuickGuideDialog()) guide.ShowDialog(this);
        if (!userSettings.HasShownQuickGuide)
        {
            userSettings.HasShownQuickGuide = true;
            userSettings.Changed();
            userSettings.Flush();
        }
    }
}
