using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    DungeonButton DiagnosticsButton()
    {
        var button=new DungeonButton{Width=235,Height=32};Style(button,"一键体检并导出排错包",Glyph.Book);
        button.Click+=async delegate{
            button.Enabled=false;
            try
            {
                string game=ModGameRoot();
                if(!GameInstallation.Valid(game)){PostActionFeedback("请先在Mod加装页选择游戏目录，再体检环境。");return;}
                var edition=ModGameEdition();string log=ModGameLog();bool connected=linked&&ready&&!restartPending;
                var result=await Task.Run(()=>EnvironmentDiagnostics.Inspect(game,edition,log,connected));
                string output=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Diagnostics");Directory.CreateDirectory(output);
                string file=Path.Combine(output,"IsaacPanel_v"+CompanionRelease.Version+"_排错_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".zip");
                await Task.Run(()=>result.Export(file));
                PostActionFeedback("已导出脱敏排错包："+Path.GetFileName(file));
                if(!IsDisposed)ShowEnvironmentReport(result,file);
            }
            catch(Exception ex){if(!IsDisposed)DarkControls.Notice(this,"环境体检未完成："+EnvironmentDiagnostics.Redact(ex.Message),"环境体检");}
            finally{if(!button.IsDisposed)button.Enabled=true;}
        };
        return button;
    }
    void ShowEnvironmentReport(EnvironmentDiagnostics result,string file)
    {
        using(var dialog=CompanionDialog("环境体检 · 已导出脱敏排错包",680,480))
        {
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(10)};
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
            var report=CompanionText();report.Text=result.Report+"\r\n\r\n排错包位置："+file;report.TabStop=false;
            layout.Controls.Add(report,0,0);
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,FlowDirection=FlowDirection.RightToLeft};
            var close=new DungeonButton{Width=80,Height=32};Style(close,"关闭",Glyph.None);close.Click+=delegate{dialog.Close();};buttons.Controls.Add(close);
            var repair=new DungeonButton{Width=174,Height=32,Enabled=result.CanRepair};Style(repair,"修复开关与内置桥接",Glyph.Key);
            repair.Click+=async delegate{
                if(IsIsaacOpen()){DarkControls.Notice(dialog,"请先保存并正常退出游戏，避免游戏覆盖设置。","修复环境");return;}
                if(!ConfirmRisk(dialog,"修复环境","将启用全局Mod开关并更新／启用内置桥接。其他Mod的启用方案保持原样。"))return;
                repair.Enabled=false;
                try
                {
                    await Task.Run(()=>result.Repair());
                    restartPending=true;RefreshConnectionState();
                    var latest=await Task.Run(()=>EnvironmentDiagnostics.Inspect(result.Game,result.Edition,result.Log,false));
                    report.Text=latest.Report+"\r\n\r\n修复已执行，启动游戏后点连接并复查。";
                    string repaired=Path.Combine(Path.GetDirectoryName(file),Path.GetFileNameWithoutExtension(file)+"_修复后.zip");
                    await Task.Run(()=>latest.Export(repaired));
                }
                catch(Exception ex){report.Text+="\r\n修复未完成："+EnvironmentDiagnostics.Redact(ex.Message);repair.Enabled=true;}
            };
            buttons.Controls.Add(repair);layout.Controls.Add(buttons,0,1);dialog.Controls.Add(layout);
            dialog.Shown+=delegate{report.SelectionStart=0;report.SelectionLength=0;report.DeselectAll();close.Focus();};dialog.ActiveControl=close;dialog.ShowDialog(this);
        }
    }
}
