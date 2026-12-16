using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

internal sealed class PreparedModBatch : IDisposable
{
    internal readonly string Temp;
    public readonly PreparedIsaacMod[] Mods;
    bool detached;
    internal PreparedModBatch(string temp,IEnumerable<PreparedIsaacMod> mods){Temp=temp;Mods=mods.ToArray();}
    public PreparedIsaacMod Single()
    {
        if(Mods.Length!=1)throw new InvalidDataException("检测到多个 Mod，请使用本地导入菜单逐个确认导入。");
        detached=true;return Mods[0];
    }
    public void Dispose(){if(!detached)ModInstallerService.CleanTemp(Temp);}
}

internal static partial class ModInstallerService
{
    const string NoModStructure="未检测到有效的以撒 Mod 结构";
    internal static string Canonical(string path)
    {
        string full=Path.GetFullPath(path),root=Path.GetPathRoot(full);
        return full.Length>root.Length?full.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar):full;
    }
    static bool Inside(string path,string parent)
    {return String.Equals(path,parent,IgnoreCase)||path.StartsWith(parent.TrimEnd('\\','/')+Path.DirectorySeparatorChar,IgnoreCase);}
    internal static bool Overlap(string first,string second)
    {first=Canonical(first);second=Canonical(second);return Inside(first,second)||Inside(second,first);}
    public static void ValidateFolderSource(string gameRoot,string source)
    {
        string mods=Canonical(Path.Combine(Game(gameRoot),"mods"));
        source=Canonical(source);
        if(Overlap(source,mods))throw new InvalidDataException("源文件夹与游戏 mods 目录相同或互为父子目录，已拦截以保护原文件。请从独立的下载文件夹导入。");
        SafeDirectory(source,false);
        if(!Directory.Exists(source))throw new DirectoryNotFoundException("选择的 Mod 文件夹不存在。");
    }
    static string ChildPath(string root,string relative)
    {
        string target=Canonical(Path.Combine(root,relative));
        if(!Inside(target,Canonical(root))||String.Equals(target,Canonical(root),IgnoreCase))throw new InvalidDataException("包内路径越出临时目录。");
        return target;
    }
    static string CleanFolderName(string text)
    {
        string name=Regex.Replace(text??"","-(master|main)$","",RegexOptions.IgnoreCase);
        name=String.Concat(name.Select(c=>Char.IsControl(c)||Path.GetInvalidFileNameChars().Contains(c)||c=='/'||c=='\\'?'_':c));
        while(name.Contains(".."))name=name.Replace("..","_");
        name=name.Trim(' ','.','_');if(name.Length>100)name=name.Substring(0,100).TrimEnd(' ','.');
        if(name.Length==0)name="local-mod";
        if(Reserved.IsMatch(name))name="mod_"+name;
        return FolderName(name);
    }
    static string DeploymentName(string preferred,string fallback)
    {
        // A directory tag is a name, never a relative path.
        string candidate=(preferred??"").Trim();
        if(candidate.Length==0||candidate.Contains("..")||candidate.IndexOfAny(new[]{'/','\\',':'})>=0)return CleanFolderName(fallback);
        return CleanFolderName(candidate);
    }
    sealed class ImportRoot {public string Path;public int Rank;}
    static string[] FindImportRoots(string root)
    {
        var pending=new Stack<string>();var found=new List<ImportRoot>();pending.Push(root);int visited=0;
        while(pending.Count>0)
        {
            string path=pending.Pop();if(++visited>EntryLimit)throw new InvalidDataException("Mod 目录数量超限。");
            bool metadata=File.Exists(Path.Combine(path,"metadata.xml")),script=File.Exists(Path.Combine(path,"main.lua"));
            if((metadata||script||new[]{"resources","resources-dlc3","content"}.Any(n=>Directory.Exists(Path.Combine(path,n))))&&RootPayload(path))
                found.Add(new ImportRoot{Path=path,Rank=metadata?0:script?1:2});
            foreach(string child in Directory.EnumerateDirectories(path))
            {
                if((File.GetAttributes(child)&FileAttributes.ReparsePoint)!=0)throw new IOException("Mod 含目录联接或链接。");
                if(new[]{"resources","resources-dlc3","content","__MACOSX",".git",".svn"}.Contains(Path.GetFileName(child),StringComparer.OrdinalIgnoreCase))continue;
                pending.Push(child);
            }
        }
        var selected=new List<string>();
        foreach(var item in found.OrderBy(x=>x.Rank).ThenBy(x=>x.Path.Length))
            if(!selected.Any(p=>Overlap(p,item.Path)))selected.Add(item.Path);
        if(selected.Count==0)throw new InvalidDataException(NoModStructure);
        return selected.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    static string LooseMetadata(string xml,string tag)
    {
        var match=Regex.Match(xml,@"<"+tag+@"\b[^>]*>([\s\S]*?)</"+tag+@"\s*>",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
        if(!match.Success)return "";
        string value=match.Groups[1].Value.Trim();
        if(value.StartsWith("<![CDATA[",StringComparison.Ordinal)&&value.EndsWith("]]>",StringComparison.Ordinal))value=value.Substring(9,value.Length-12);
        return System.Net.WebUtility.HtmlDecode(value);
    }
    static PreparedIsaacMod PrepareImportRoot(string temp,string path,string fallback,string original)
    {
        string file=Path.Combine(path,"metadata.xml"),raw=ReadSmall(file,TextLimit);
        if(raw.IndexOf("<!DOCTYPE",IgnoreCase)>=0||raw.IndexOf("<!ENTITY",IgnoreCase)>=0)throw new InvalidDataException("Mod 元数据包含不支持的 DTD 或实体声明。");
        XElement metadata=null;bool malformed=false;
        if(raw.Length>0)
        {
            try{metadata=ReadModMetadata(path);}catch(XmlException){malformed=true;}catch(InvalidDataException){malformed=true;}
        }
        if(metadata==null)
        {
            metadata=new XElement("metadata");
            foreach(string tag in new[]{"name","directory","id","description","author","version"})
            {string value=LooseMetadata(raw,tag);if(value.Length>0)metadata.Add(new XElement(tag,value));}
        }
        string desired=(string)metadata.Element("directory")??"";
        string folder=DeploymentName(desired,fallback);
        string name=(string)metadata.Element("name");if(String.IsNullOrWhiteSpace(name))name=fallback;
        if(Bridge(folder)||Bridge(name)||Bridge(desired))throw new InvalidDataException("桥接 Mod 由面板的连接按钮维护。");
        metadata.SetElementValue("name",name);metadata.SetElementValue("directory",folder);
        if(malformed)File.WriteAllText(Path.Combine(path,"metadata.import-original.txt"),raw,System.Text.Encoding.UTF8);
        metadata.Save(file);
        var info=Inspect(path,null,true);
        return new PreparedIsaacMod(path,folder,info,temp,original);
    }
    static PreparedModBatch PrepareBatch(string temp,string fallback,string original)
    {
        var roots=FindImportRoots(temp);var packages=new List<PreparedIsaacMod>();var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string root in roots)
        {
            string name=String.Equals(root,temp,IgnoreCase)?fallback:Path.GetFileName(root);
            var item=PrepareImportRoot(temp,root,name,original);
            if(!names.Add(item.Folder))throw new InvalidDataException("包内多个 Mod 使用相同目录名「"+item.Folder+"」，请分开命名后再导入。");
            packages.Add(item);
        }
        return new PreparedModBatch(temp,packages);
    }
    public static PreparedModBatch PrepareFolderBatch(string source,string gameRoot)
    {
        ValidateFolderSource(gameRoot,source);source=Canonical(source);string temp=NewTemp();
        try{CopyTree(source,temp);return PrepareBatch(temp,Path.GetFileName(source),source);}
        catch{CleanTemp(temp);throw;}
    }
    public static PreparedModBatch PrepareZipBatch(string archive)
    {
        string temp=NewTemp();
        try
        {
            ValidateSignature(archive);
            using(var stream=new FileStream(archive,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                string[] names=ModZipEncoding.ReadNames(stream,EntryLimit);
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Read,false,System.Text.Encoding.GetEncoding(936)))
                {
                    if(zip.Entries.Count!=names.Length)throw new InvalidDataException("ZIP 目录与文件数量不一致。");
                    var known=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long size=0;
                    for(int i=0;i<names.Length;i++)
                    {
                        var entry=zip.Entries[i];string relative=RelativeZipPath(names[i]);
                        if(!known.Add(relative))throw new InvalidDataException("包内文件名重复。");
                        int attr=entry.ExternalAttributes;
                        if(((attr>>16)&0xf000)==0xa000||(attr&(int)FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("不支持含符号链接的压缩包。");
                        size+=entry.Length;if(entry.Length<0||entry.Length>Limit||size>Limit)throw new InvalidDataException("包内文件总大小超过 512 MiB。");
                        string target=ChildPath(temp,relative.Replace('/',Path.DirectorySeparatorChar));
                        bool directory=names[i].EndsWith("/")||names[i].EndsWith("\\");
                        if(directory){if(entry.Length!=0)throw new InvalidDataException("ZIP 目录条目包含数据。");Directory.CreateDirectory(target);continue;}
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        using(var input=entry.Open())using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                            if(CopyLimited(input,output,entry.Length)!=entry.Length)throw new InvalidDataException("ZIP 文件长度校验失败。");
                    }
                }
            }
            return PrepareBatch(temp,Path.GetFileNameWithoutExtension(archive),"");
        }
        catch{CleanTemp(temp);throw;}
    }
    public static string InstallTarget(string root,PreparedIsaacMod package)
    {
        string mods=SafeDirectory(Path.Combine(Game(root),"mods"),false);
        string target=Canonical(Path.Combine(mods,FolderName(package.Folder)));
        if(!String.Equals(Path.GetDirectoryName(target),Canonical(mods),IgnoreCase))throw new InvalidDataException("部署目录必须是 mods 下的独立子目录。");
        if(Overlap(package.Temp,target)||!String.IsNullOrEmpty(package.SourceRoot)&&Overlap(package.SourceRoot,target))throw new InvalidDataException("源文件夹与目标部署目录相同或互为父子目录，已拦截以保护原文件。");
        if(package.Info.Protected||Bridge(package.Folder))throw new InvalidDataException("面板桥接 Mod 受保护。");
        SafeDirectory(target,false);return target;
    }
    public static void ValidateBatchTargets(string root,PreparedModBatch batch)
    {foreach(var item in batch.Mods)InstallTarget(root,item);}
}
