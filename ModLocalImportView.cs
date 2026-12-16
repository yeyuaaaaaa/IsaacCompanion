using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class ModManagerPage
{
    string lastInstallCheck="";
    async Task ImportLocal(bool folder)
    {
        string root=gameRoot()??chooseRoot();if(root==null)return;
        string source;
        if(folder)
        {
            using(var dialog=new FolderBrowserDialog{Description="选择已解压的 Mod 文件夹或包含多个 Mod 的文件夹（不要选择游戏 mods 目录）",ShowNewFolderButton=false})
            {if(dialog.ShowDialog(this)!=DialogResult.OK)return;source=dialog.SelectedPath;}
        }
        else
        {
            using(var dialog=new OpenFileDialog{Filter="Mod 压缩包 (*.zip)|*.zip",CheckFileExists=true,Title="选择本地 Mod ZIP（RAR／7z 请先解压，再导入文件夹）"})
            {if(dialog.ShowDialog(this)!=DialogResult.OK)return;source=dialog.FileName;}
        }
        status.Text=folder?"正在复制并检查本地 Mod 文件夹…":"正在检查 ZIP 路径、编码与 Mod 根目录…";
        using(var batch=await Task.Run(()=>folder?ModInstallerService.PrepareFolderBatch(source,root):ModInstallerService.PrepareZipBatch(source)))
        {
            if(IsDisposed)return;
            await Task.Run(()=>ModInstallerService.ValidateBatchTargets(root,batch));
            if(IsDisposed)return;
            if(batch.Mods.Length>1&&DarkControls.Notice(this,"检测到 "+batch.Mods.Length+" 个 Mod，是否全部导入？\r\n\r\n"+
                String.Join("\r\n",batch.Mods.Select(p=>"• "+p.Info.Name+" → "+p.Folder)),"确认批量导入",true)!=DialogResult.Yes)
            {status.Text="已取消批量导入，未修改游戏 Mod。";return;}
            int imported=0,skipped=0;
            foreach(var package in batch.Mods)
            {
                if(IsDisposed)return;
                status.Text="正在导入「"+package.Info.Name+"」（"+(imported+skipped+1)+"/"+batch.Mods.Length+"）…";
                try{if(await Install(root,package,""))imported++;else skipped++;}
                catch(IOException error){throw new IOException("已导入 "+imported+" 个；「"+package.Info.Name+"」未完成。"+error.Message,error);}
            }
            if(IsDisposed)return;
            if(imported>0){view=2;settings.LastModView=2;settings.Changed();RenderList();}
            status.Text=imported==0?"未导入新 Mod（已取消或跳过）。":"已导入 "+imported+" 个 Mod"+(skipped>0?"，跳过 "+skipped+" 个":"")+"。重启游戏，在 MODS 菜单确认启用。"+lastInstallCheck;
        }
    }
}
