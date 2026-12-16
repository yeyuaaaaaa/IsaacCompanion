using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class WorkshopDownloadChannels
{
    public const string MissingSelection="请先选中一个带工坊 ID 的 Mod";
    public const string Guidance="已复制工坊链接。Steam 正版请直接点“Steam 订阅”；若新 Mod 暂未收录可点站内 Request 提交抓取；下载请认准压缩包切勿运行弹窗 .exe，下完点右上角“导入本地 Mod”。";
    public static string Address(string id,int channel)
    {
        if(!ModInstallerService.WorkshopIdValid(id))throw new ArgumentException(MissingSelection);
        if(channel==0)return "https://catalogue.smods.ru/?s="+id+"&app=250900";
        if(channel==1)return "https://ggntw.com/steam";
        if(channel==2)return "";
        throw new ArgumentOutOfRangeException("channel");
    }
    public static string CopyText(string id,int channel)
    {Address(id,channel);return ModInstallerService.WorkshopUrl(id)+(channel==2?"\r\n工坊 ID："+id:"");}
    internal static bool Execute(string id,int channel,Action<string> clipboard,Action<string> browser,out string message)
    {
        string url=Address(id,channel);bool copied=true;
        try{clipboard(CopyText(id,channel));}
        catch(ExternalException){copied=false;}
        catch(System.Threading.ThreadStateException){copied=false;}
        if(channel==2){message=copied?"已复制工坊链接与 ID："+id:"剪贴板暂被占用，请稍后重试复制工坊链接与 ID。";return copied;}
        try{browser(url);}
        catch(Exception error)
        {
            if(!(error is Win32Exception||error is InvalidOperationException||error is IOException||error is UnauthorizedAccessException||error is System.Security.SecurityException))throw;
            message=(copied?"已复制工坊链接。":"剪贴板暂被占用。")+"无法打开浏览器："+error.Message;return false;
        }
        message=copied?Guidance:"剪贴板暂被占用，工坊 ID："+id+"。请先下载压缩包，再点右上角“导入本地 Mod”。";return true;
    }
}
internal sealed partial class ModManagerPage
{
    readonly DungeonContextMenu downloadMenu=new DungeonContextMenu(),importMenu=new DungeonContextMenu();
    readonly ToolTip modTips=new ToolTip{InitialDelay=300,AutoPopDelay=25000};
    string menuWorkshopId="";
    void SetupImportAndDownloadMenus()
    {
        string[] channels={"Skymods 镜像站直搜（非 Steam 推荐）","GGNetwork 在线解析（备用）","仅复制工坊链接与 ID"};
        for(int i=0;i<channels.Length;i++)
        {int channel=i;downloadMenu.Items.Add(channels[i],null,delegate{if(busy)return;RunDownloadChannel(channel);});}
        importMenu.Items.Add("导入 .zip 压缩包",null,delegate{WithBusy(()=>ImportLocal(false));});
        importMenu.Items.Add("导入已解压文件夹",null,delegate{WithBusy(()=>ImportLocal(true));});
        modTips.SetToolTip(subscribe,"Steam 正版优先：打开当前作品的 Steam 创意工坊页面，订阅后等待 Steam 下载。");
        modTips.SetToolTip(synchronize,"将已订阅且下载完成的本地工坊缓存复制到当前游戏 mods 目录；覆盖更新前会确认。");
        modTips.SetToolTip(downloader,"选中带数字工坊 ID 的作品，再选择镜像搜索、在线解析或仅复制链接；不会自动下载或运行程序。");
        modTips.SetToolTip(import,"导入 ZIP 或已解压文件夹；RAR／7z 请自行解压后选文件夹。支持纯资源包与多个 Mod。");
        status.TextChanged+=delegate{modTips.SetToolTip(status,status.Text);};
        Disposed+=delegate{downloadMenu.Dispose();importMenu.Dispose();modTips.Dispose();};
    }
    bool SelectWorkshopTarget(out ManagedIsaacMod item)
    {
        item=CurrentItem();
        if(item!=null&&ModInstallerService.WorkshopIdValid(item.WorkshopId))return true;
        status.Text=WorkshopDownloadChannels.MissingSelection;return false;
    }
    void ShowDownloadMenu()
    {
        if(busy)return;ManagedIsaacMod item;if(!SelectWorkshopTarget(out item))return;
        menuWorkshopId=item.WorkshopId;downloadMenu.Show(downloader,new Point(0,downloader.Height));
    }
    void ShowImportMenu(){if(!busy)importMenu.Show(import,new Point(0,import.Height));}
    void RunDownloadChannel(int channel)
    {
        if(!ModInstallerService.WorkshopIdValid(menuWorkshopId)){status.Text=WorkshopDownloadChannels.MissingSelection;return;}
        string message;
        WorkshopDownloadChannels.Execute(menuWorkshopId,channel,Clipboard.SetText,link=>Process.Start(new ProcessStartInfo(link){UseShellExecute=true}),out message);
        status.Text=message;
    }
    void OpenSteamSubscription()
    {ManagedIsaacMod item;if(SelectWorkshopTarget(out item))OpenLink("steam://url/CommunityFilePage/"+item.WorkshopId);}
}
