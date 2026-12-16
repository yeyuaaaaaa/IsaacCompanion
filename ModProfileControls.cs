using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class ModManagerPage
{
    readonly ComboBox profilePicker = new DungeonComboBox();
    DungeonButton saveProfile, deleteProfile;
    bool loadingProfiles;
    static string ProfileFile { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mod_profiles.json"); } }
    void AddProfileToolbar(FlowLayoutPanel tools)
    {
        profilePicker.DropDownStyle = ComboBoxStyle.DropDownList;
        profilePicker.AccessibleName = "方案预设";
        profilePicker.Width = 180;
        DarkControls.Input(profilePicker);
        saveProfile = Button("保存当前方案", () => WithBusy(SaveCurrentProfile));
        deleteProfile = Button("删除方案", () => WithBusy(DeleteCurrentProfile));
        tools.SetFlowBreak(checkAll, true);
        tools.Controls.AddRange(new Control[] { profilePicker, saveProfile, deleteProfile });
        profilePicker.SelectedIndexChanged += delegate {
            if (loadingProfiles || profilePicker.SelectedIndex <= 0 || busy) return;
            var profile = profilePicker.SelectedItem as ModProfile;
            if (profile != null) WithBusy(async () => {
                string root = gameRoot();
                await Task.Run(() => ModInstallerService.ApplyProfile(root, profile));
                await AfterChange(root, "已应用「" + profile.Name + "」 · 核心桥接保持启用，请重启游戏。");
            });
        };
    }
    void RenderProfileToolbar()
    {
        if (saveProfile == null) return;
        profilePicker.Visible = saveProfile.Visible = deleteProfile.Visible = view == 2;
        profilePicker.Enabled = saveProfile.Enabled = !busy && hasLocation;
        deleteProfile.Enabled = !busy && profilePicker.SelectedItem is ModProfile;
    }
    void ReloadProfiles(string root)
    {
        loadingProfiles = true;
        try
        {
            string name = (profilePicker.SelectedItem as ModProfile ?? new ModProfile()).Name;
            profilePicker.Items.Clear();
            profilePicker.Items.Add("方案预设 · 选择以应用");
            if (!String.IsNullOrEmpty(root)) profilePicker.Items.AddRange(ModInstallerService.Profiles(ProfileFile, root));
            profilePicker.SelectedIndex = 0;
            for (int i = 1; i < profilePicker.Items.Count; i++)
                if (((ModProfile)profilePicker.Items[i]).Name == name) profilePicker.SelectedIndex = i;
        }
        finally { loadingProfiles = false; }
    }
    async Task SaveCurrentProfile()
    {
        string root = gameRoot();
        if (root == null) return;
        using (var dialog = new DungeonForm { Text = "保存当前 Mod 方案", ClientSize = new Size(405, 122), StartPosition = FormStartPosition.CenterParent, Padding = new Padding(12), MinimizeBox = false, MaximizeBox = false })
        {
            var name = new TextBox { Dock = DockStyle.Top, MaxLength = 60, AccessibleName = "方案名称" };
            StyleText(name);
            name.Text = (profilePicker.SelectedItem as ModProfile ?? new ModProfile { Name = "我的方案" }).Name;
            var confirm = Button("保存", () => dialog.DialogResult = DialogResult.OK);
            confirm.Dock = DockStyle.Bottom;
            dialog.Controls.Add(name); dialog.Controls.Add(confirm); dialog.AcceptButton = confirm;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            string title = name.Text;
            await Task.Run(() => ModInstallerService.SaveProfile(ProfileFile, root, title));
            if (IsDisposed) return;
            ReloadProfiles(root);
            status.Text = "已保存当前方案「" + title + "」。";
        }
    }
    async Task DeleteCurrentProfile()
    {
        var profile = profilePicker.SelectedItem as ModProfile;
        string root = gameRoot();
        if (profile == null || root == null) return;
        if (DarkControls.Notice(this, "删除方案「" + profile.Name + "」？已安装的 Mod 不受影响。", "删除方案", true) != DialogResult.Yes) return;
        await Task.Run(() => ModInstallerService.DeleteProfile(ProfileFile, root, profile.Name));
        if (IsDisposed) return;
        ReloadProfiles(root); status.Text = "已删除方案。";
    }
}
