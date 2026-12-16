using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Cloud preferences only resolve timestamp ties: they never suppress local/emulator saves.
internal static class SaveFileLocator
{
    public static string Choose(IEnumerable<string> directories,int slot,IEnumerable<string> preferred=null)
    {
        if(slot<1||slot>3)return null;
        var priorities=new HashSet<string>((preferred??new string[0]).Where(s=>!String.IsNullOrEmpty(s)).Select(Path.GetFullPath),StringComparer.OrdinalIgnoreCase);
        var files=new List<FileInfo>();
        foreach(string dir in directories.Where(s=>!String.IsNullOrEmpty(s)).Distinct(StringComparer.OrdinalIgnoreCase))
        foreach(string prefix in new[]{"rep+","rep_",""})
        {
            try{var file=new FileInfo(Path.Combine(dir,prefix+"persistentgamedata"+slot+".dat"));if(file.Exists)files.Add(file);}
            catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        }
        foreach(var file in files.OrderByDescending(f=>f.LastWriteTimeUtc).ThenByDescending(f=>priorities.Contains(f.DirectoryName)).ThenBy(f=>f.FullName,StringComparer.OrdinalIgnoreCase))
        {
            try{var save=SaveState.Read(file.FullName);if(save.AchievementCount>=600)return file.FullName;}
            catch(InvalidDataException){}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return null;
    }
    public static bool Newer(string candidate,string current)
    {
        if(String.IsNullOrEmpty(candidate))return false;
        if(String.IsNullOrEmpty(current))return true;
        try{return File.GetLastWriteTimeUtc(candidate)>File.GetLastWriteTimeUtc(current);}
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
}
