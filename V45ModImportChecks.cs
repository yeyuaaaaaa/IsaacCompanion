using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal static class V45ModImportChecks
{
    static int checks;
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    static void Check(bool ok,string why){if(!ok)throw new Exception("Mod import hardening: "+why);checks++;}
    static void Failure(Action run,string text="")
    {
        try{run();}
        catch(Exception e){if(!(e is IOException||e is InvalidDataException||e is ArgumentException))throw;Check(text.Length==0||e.Message.Contains(text),"Expected failure: "+text+" / "+e.Message);return;}
        throw new Exception("Expected unsafe import to fail: "+text);
    }
    static void Zip(string path,Encoding encoding,params string[] pairs)
    {
        using(var stream=File.Create(path))using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,false,encoding))
        for(int i=0;i<pairs.Length;i+=2)using(var writer=new StreamWriter(zip.CreateEntry(pairs[i]).Open(),new UTF8Encoding(false)))writer.Write(pairs[i+1]);
    }
    static void ForceZip64(string file)
    {
        byte[] bytes=File.ReadAllBytes(file);int end=bytes.Length-22;
        int count=BitConverter.ToUInt16(bytes,end+10);uint size=BitConverter.ToUInt32(bytes,end+12),offset=BitConverter.ToUInt32(bytes,end+16);
        using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
        {
            writer.Write(bytes,0,end);writer.Write(0x06064b50u);writer.Write(44UL);writer.Write((ushort)45);writer.Write((ushort)45);writer.Write(0u);writer.Write(0u);
            writer.Write((ulong)count);writer.Write((ulong)count);writer.Write((ulong)size);writer.Write((ulong)offset);
            writer.Write(0x07064b50u);writer.Write(0u);writer.Write((ulong)end);writer.Write(1u);
            writer.Write(0x06054b50u);writer.Write((ushort)0);writer.Write((ushort)0);writer.Write(UInt16.MaxValue);writer.Write(UInt16.MaxValue);writer.Write(UInt32.MaxValue);writer.Write(UInt32.MaxValue);writer.Write((ushort)0);
            writer.Flush();File.WriteAllBytes(file,stream.ToArray());
        }
    }
    static void Write(string root,string relative,string content)
    {string path=Path.Combine(root,relative);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,content);}
    public static void Run()
    {
        string temp=Path.Combine(Path.GetTempPath(),"isaac-import-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
        try
        {
            string game=Path.Combine(temp,"game");Write(game,"isaac-ng.exe","");
            string zip=Path.Combine(temp,"纯贴图包.zip"),cleanup;
            Zip(zip,Encoding.UTF8,"resources/gfx/测试.png","fixture");
            using(var package=ModInstallerService.PrepareZip(zip))
            {
                cleanup=package.Temp;Check(File.Exists(Path.Combine(package.Temp,"resources","gfx","测试.png")),"Pure resource ZIP accepted");
                string deployed=ModInstallerService.Install(game,package);
                Check(Path.GetFileName(deployed)=="纯贴图包"&&File.Exists(Path.Combine(deployed,"metadata.xml")),"Loose resource root receives independent directory and metadata");
            }
            Check(!Directory.Exists(cleanup),"Successful prepare temporary directory cleaned");
            zip=Path.Combine(temp,"gbk.zip");
            Zip(zip,Encoding.GetEncoding(936),"中文目录/resources-dlc3/gfx/贴图.png","GBK");
            using(var batch=ModInstallerService.PrepareZipBatch(zip))Check(batch.Mods.Length==1&&File.Exists(Path.Combine(batch.Mods[0].Temp,"resources-dlc3","gfx","贴图.png")),"GBK Chinese filenames survive decoding");
            zip=Path.Combine(temp,"utf8-unmarked.zip");Zip(zip,Encoding.UTF8,"resources/gfx/未标记.png","UTF8");
            var raw=File.ReadAllBytes(zip);for(int i=0;i<raw.Length-10;i++)if(BitConverter.ToUInt32(raw,i)==0x02014b50){raw[i+9]=(byte)(raw[i+9]&~8);}else if(BitConverter.ToUInt32(raw,i)==0x04034b50){raw[i+7]=(byte)(raw[i+7]&~8);}File.WriteAllBytes(zip,raw);
            using(var batch=ModInstallerService.PrepareZipBatch(zip))Check(File.Exists(Path.Combine(batch.Mods[0].Temp,"resources","gfx","未标记.png")),"Unflagged UTF8 supported alongside GBK");
            zip=Path.Combine(temp,"forced-zip64.zip");Zip(zip,Encoding.UTF8,"resources/gfx/zip64.png","fixture");ForceZip64(zip);
            using(var batch=ModInstallerService.PrepareZipBatch(zip))Check(File.Exists(Path.Combine(batch.Mods[0].Temp,"resources","gfx","zip64.png")),"Small ZIP64 archives remain supported within existing size limits");
            zip=Path.Combine(temp,"bundle.zip");
            Zip(zip,Encoding.UTF8,"bundle/a/metadata.xml","<metadata><name>A</name><directory>first-mod</directory></metadata>","bundle/a/main.lua","print('a')","bundle/b/resources/gfx/美化.png","skin","bundle/readme.txt","instructions");
            using(var batch=ModInstallerService.PrepareZipBatch(zip))
            {
                cleanup=batch.Temp;Check(batch.Mods.Length==2,"Multiple sibling Mod roots detected");
                Check(batch.Mods.Any(p=>p.Folder=="first-mod"),"Directory metadata takes priority over wrapper name");
                ModInstallerService.ValidateBatchTargets(game,batch);
                foreach(var package in batch.Mods)Check(Directory.Exists(ModInstallerService.Install(game,package)),"Each bundle Mod deployed separately");
            }
            Check(!Directory.Exists(cleanup),"Bundle staging and wrappers cleaned");
            Failure(()=>{using(var one=ModInstallerService.PrepareZip(zip)){}},"多个 Mod");
            zip=Path.Combine(temp,"broken-xml.zip");
            Zip(zip,Encoding.UTF8,"metadata.xml","<metadata><name>A & B</name><directory>本地Mod&More</directory><description>bad & text</description></metadata>","main.lua","print('ok')");
            using(var p=ModInstallerService.PrepareZip(zip))
            {
                Check(p.Folder=="本地Mod&More"&&p.Info.EnglishName=="A & B","Unescaped ampersand uses regex field fallback");
                Check(File.Exists(Path.Combine(p.Temp,"metadata.import-original.txt")),"Original malformed metadata retained in staging");
                System.Xml.Linq.XDocument.Load(Path.Combine(p.Temp,"metadata.xml"));
            }
            zip=Path.Combine(temp,"safe fallback.zip");Zip(zip,Encoding.UTF8,"metadata.xml","<metadata><name>Safe</name><directory>../../outside</directory></metadata>","main.lua","return");
            using(var p=ModInstallerService.PrepareZip(zip))Check(p.Folder=="safe fallback"&&Path.GetDirectoryName(ModInstallerService.InstallTarget(game,p))==Path.Combine(game,"mods"),"Traversal in metadata cannot choose deployment parent");
            foreach(string path in new[]{"../escape.lua","/root.lua","C:/evil.lua","x/../../evil.lua","x/CON.txt","x/evil:stream"})
            {
                zip=Path.Combine(temp,"unsafe.zip");Zip(zip,Encoding.UTF8,"metadata.xml","<metadata><name>x</name></metadata>","main.lua","return",path,"unsafe");
                Failure(()=>{using(var b=ModInstallerService.PrepareZipBatch(zip)){} });
            }
            zip=Path.Combine(temp,"duplicate.zip");Zip(zip,Encoding.UTF8,"main.lua","return","MAIN.LUA","return");Failure(()=>{using(var b=ModInstallerService.PrepareZipBatch(zip)){}},"重复");
            zip=Path.Combine(temp,"empty.zip");Zip(zip,Encoding.UTF8,"readme.txt","Nothing to install");Failure(()=>{using(var b=ModInstallerService.PrepareZipBatch(zip)){}},"未检测到有效的以撒 Mod 结构");
            zip=Path.Combine(temp,"metadata-only.zip");Zip(zip,Encoding.UTF8,"metadata.xml","<metadata><name>Empty</name></metadata>");Failure(()=>{using(var b=ModInstallerService.PrepareZipBatch(zip)){}},"未检测到有效");
            zip=Path.Combine(temp,"script-only.zip");Zip(zip,Encoding.UTF8,"wrapper/script-main/main.lua","print('script')");using(var p=ModInstallerService.PrepareZip(zip))Check(p.Folder=="script"&&p.Info.EnglishName=="script-main","Script-only roots accepted and wrapper name used");
            zip=Path.Combine(temp,"collision.zip");Zip(zip,Encoding.UTF8,"a/metadata.xml","<metadata><name>A</name><directory>same</directory></metadata>","a/main.lua","return","b/metadata.xml","<metadata><name>B</name><directory>same</directory></metadata>","b/main.lua","return");Failure(()=>{using(var b=ModInstallerService.PrepareZipBatch(zip)){}},"相同目录名");
            zip=Path.Combine(temp,"symlink.zip");using(var stream=File.Create(zip))using(var z=new ZipArchive(stream,ZipArchiveMode.Create)){var e=z.CreateEntry("main.lua");e.ExternalAttributes=unchecked((int)0xa1ff0000);using(var w=new StreamWriter(e.Open()))w.Write("outside");}Failure(()=>{using(var b=ModInstallerService.PrepareZipBatch(zip)){}},"符号链接");
            zip=Path.Combine(temp,"entity.zip");Zip(zip,Encoding.UTF8,"metadata.xml","<!DOCTYPE metadata [<!ENTITY x SYSTEM 'file:///secret'>]><metadata><name>&x;</name></metadata>","main.lua","return");Failure(()=>{using(var b=ModInstallerService.PrepareZipBatch(zip)){}},"DTD");
            string source=Path.Combine(temp,"folder-source");Write(source,"main.lua","print('new')");Write(source,"disable.it","");
            Write(source,"metadata.xml","<metadata><name>Folder</name><directory>update-target</directory></metadata>");
            string sourceMetadata=File.ReadAllText(Path.Combine(source,"metadata.xml"));
            using(var batch=ModInstallerService.PrepareFolderBatch(source,game))
            {
                var p=batch.Mods.Single();string target=ModInstallerService.Install(game,p);
                Check(!File.Exists(Path.Combine(target,"disable.it"))&&File.Exists(Path.Combine(source,"disable.it")),"Import enables target while leaving source untouched");
                Write(target,"obsolete.lua","old-only");Write(target,"main.lua","old version");
                Failure(()=>ModInstallerService.Install(game,p),"确认覆盖");
                Check(File.ReadAllText(Path.Combine(target,"main.lua"))=="old version","Unconfirmed overwrite does not touch installed Mod");
                using(var invalid=new PreparedIsaacMod(Path.Combine(temp,"missing-stage"),p.Folder,p.Info))Failure(()=>ModInstallerService.Install(game,invalid,true),"关闭游戏");
                Check(File.Exists(Path.Combine(target,"obsolete.lua")),"Failed staging preserves old files");
                using(var held=CreateFile(target,0x80000000,3,IntPtr.Zero,3,0x02000000,IntPtr.Zero))
                {
                    Check(!held.IsInvalid,"Fixture directory lock acquired without opening any application");
                    Failure(()=>ModInstallerService.Install(game,p,true),"关闭游戏");
                    Check(File.Exists(Path.Combine(target,"obsolete.lua"))&&File.ReadAllText(Path.Combine(target,"main.lua"))=="old version","Busy target leaves complete old version untouched");
                }
                ModInstallerService.Install(game,p,true);
                Check(!File.Exists(Path.Combine(target,"obsolete.lua"))&&File.ReadAllText(Path.Combine(target,"main.lua"))=="print('new')","Confirmed replacement removes obsolete files and writes prepared version");
                using(var overlap=new PreparedIsaacMod(p.Temp,p.Folder,p.Info,null,target))Failure(()=>ModInstallerService.Install(game,overlap,true),"互为父子");
                Check(File.Exists(Path.Combine(target,"main.lua")),"Self-source check never deletes installed source");
                Failure(()=>{using(var b=ModInstallerService.PrepareFolderBatch(target,game)){}},"父子");
                Failure(()=>{using(var b=ModInstallerService.PrepareFolderBatch(Path.Combine(game,"mods"),game)){}},"父子");
                Failure(()=>{using(var b=ModInstallerService.PrepareFolderBatch(game,game)){}},"父子");
                Failure(()=>{using(var b=ModInstallerService.PrepareFolderBatch(Path.Combine(target,"child"),game)){}},"父子");
            }
            Check(File.Exists(Path.Combine(source,"main.lua"))&&File.ReadAllText(Path.Combine(source,"metadata.xml"))==sourceMetadata,"All folder source files preserved byte-for-byte");
            var before=Directory.GetDirectories(Path.GetTempPath(),"isaac-package-*").ToArray();
            zip=Path.Combine(temp,"empty-again.zip");Zip(zip,Encoding.UTF8,"readme.txt","no mod");Failure(()=>{using(var b=ModInstallerService.PrepareZipBatch(zip)){} });
            Check(Directory.GetDirectories(Path.GetTempPath(),"isaac-package-*").OrderBy(x=>x).SequenceEqual(before.OrderBy(x=>x)),"Failure cleans its system temp extraction directory");
            Check(!Directory.GetDirectories(game,".isaac-install-*").Any(),"No deployment stage remains");
            CheckChannels();CheckMenus();
            Console.WriteLine("Mod import paths, encoding, bundle, overwrite, menu and clipboard checks passed: "+checks);
        }
        finally{Directory.Delete(temp,true);}
    }
    static void CheckChannels()
    {
        string id="836319872",copied="",opened="",message;
        WorkshopDownloadChannels.Execute(id,0,s=>copied=s,s=>opened=s,out message);
        Check(copied==ModInstallerService.WorkshopUrl(id)&&opened=="https://catalogue.smods.ru/?s="+id+"&app=250900"&&message==WorkshopDownloadChannels.Guidance,"Mirror search uses numeric ID and first copies full workshop URL");
        WorkshopDownloadChannels.Execute(id,1,s=>copied=s,s=>opened=s,out message);Check(opened=="https://ggntw.com/steam","Backup channel routes correctly");
        opened="";WorkshopDownloadChannels.Execute(id,2,s=>copied=s,s=>opened=s,out message);Check(opened==""&&copied.Contains("工坊 ID："+id)&&message.Contains("已复制"),"Copy-only channel never opens browser");
        WorkshopDownloadChannels.Execute(id,0,s=>{throw new ExternalException("busy");},s=>opened=s,out message);Check(message.Contains("占用"),"Occupied clipboard cannot crash or claim copy success");
        WorkshopDownloadChannels.Execute(id,0,s=>copied=s,s=>{throw new Win32Exception("no browser");},out message);Check(message.Contains("无法打开浏览器")&&copied.Length>0,"External launcher failure degrades safely after copy");
        foreach(string invalid in new[]{"","0","123abc","../123","99999999999999999999"})Failure(()=>WorkshopDownloadChannels.Address(invalid,0),"工坊 ID");
    }
    static void CheckMenus()
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        using(var settings=new UserSettings(null))using(var panel=new ModManagerPage(()=>null,()=>null,()=>null,()=>IsaacEdition.Unknown,()=>false,settings,s=>{}))
        {
            foreach(string field in new[]{"downloadMenu","importMenu"})
            {
                var menu=(ContextMenuStrip)typeof(ModManagerPage).GetField(field,flags).GetValue(panel);
                var renderer=menu.Renderer as ToolStripProfessionalRenderer;
                Check(renderer is DungeonMenuRenderer&&renderer.ColorTable.ToolStripDropDownBackground==DungeonTheme.Night&&renderer.ColorTable.ImageMarginGradientBegin==DungeonTheme.Night&&renderer.ColorTable.ImageMarginGradientEnd==DungeonTheme.Night,"Both menus use custom dark renderer including image gutter");
                Check(menu.Items.Count==(field=="downloadMenu"?3:2),"Expected menu choices");
            }
            var tips=(ToolTip)typeof(ModManagerPage).GetField("modTips",flags).GetValue(panel);
            foreach(string field in new[]{"subscribe","synchronize","downloader","import"})Check(tips.GetToolTip((Control)typeof(ModManagerPage).GetField(field,flags).GetValue(panel)).Length>10,"Chinese tooltip: "+field);
            var list=(ListBox)typeof(ModManagerPage).GetField("list",flags).GetValue(panel);list.Items.Clear();
            typeof(ModManagerPage).GetMethod("ShowDownloadMenu",flags).Invoke(panel,null);
            var status=(Label)typeof(ModManagerPage).GetField("status",flags).GetValue(panel);Check(status.Text==WorkshopDownloadChannels.MissingSelection,"No selected ID gives status only without showing menu");
            list.Items.Add(new ManagedIsaacMod{EnglishName="Invalid",WorkshopId="abc"});list.SelectedIndex=0;
            typeof(ModManagerPage).GetMethod("ShowDownloadMenu",flags).Invoke(panel,null);Check(status.Text==WorkshopDownloadChannels.MissingSelection,"Invalid selected ID does not open an empty URL");
            var button=(DungeonButton)typeof(ModManagerPage).GetField("downloader",flags).GetValue(panel);
            Check(button.Width>=TextRenderer.MeasureText(button.Text,DungeonTheme.RailType).Width+19,"Dropdown button text fits actual dungeon painter");
            Check(panel.FindForm()==null&&!((ContextMenuStrip)typeof(ModManagerPage).GetField("downloadMenu",flags).GetValue(panel)).Visible&&!((ContextMenuStrip)typeof(ModManagerPage).GetField("importMenu",flags).GetValue(panel)).Visible,"Menu checks never show a form or popup");
        }
    }
}
