using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

internal sealed class SaveReloadSnapshot
{
    public readonly string Path;
    public readonly SaveState State;
    public readonly DateTime WriteTimeUtc;
    public readonly long Size;
    public readonly int Generation,Publication;
    public SaveReloadSnapshot(string path,SaveState state,DateTime stamp,long size,int generation,int publication)
    {Path=path;State=state;WriteTimeUtc=stamp;Size=size;Generation=generation;Publication=publication;}
}

// File events are hints; polling and the accepted stamp remain independent of failed reads.
internal sealed class SaveReloadMonitor : IDisposable
{
    struct Stamp
    {
        public bool Exists;
        public DateTime Time;
        public long Size;
        public static Stamp Read(string path)
        {
            var file=new FileInfo(path);file.Refresh();
            return file.Exists?new Stamp{Exists=true,Time=file.LastWriteTimeUtc,Size=file.Length}:new Stamp();
        }
        public bool Same(Stamp other){return Exists==other.Exists&&Time==other.Time&&Size==other.Size;}
    }
    readonly object sync=new object();
    readonly Timer poll,debounce;
    readonly int debounceMilliseconds,retryMilliseconds;
    readonly bool useWatcher;
    readonly Func<string,SaveState> read;
    readonly Action<string> log;
    FileSystemWatcher watcher;
    string target;
    int generation,change,publication;
    Stamp observed,accepted;
    SaveState lastState;
    bool hasObserved,hasAccepted,dirty,reading,readFailed,disposed;
    DateTime due;
    public event Action<SaveReloadSnapshot> Reloaded;

    public SaveReloadMonitor(Action<string> log=null,int pollMilliseconds=2500,int debounceMilliseconds=600,int retryMilliseconds=200,bool useWatcher=true,Func<string,SaveState> read=null)
    {
        if(pollMilliseconds<1||debounceMilliseconds<1||retryMilliseconds<1)throw new ArgumentOutOfRangeException("interval");
        this.log=log??SaveReloadDiagnostics.Write;this.read=read??SaveState.Read;
        this.debounceMilliseconds=debounceMilliseconds;this.retryMilliseconds=retryMilliseconds;this.useWatcher=useWatcher;
        debounce=new Timer(OnDebounce,null,Timeout.Infinite,Timeout.Infinite);
        poll=new Timer(delegate{Probe(false);},null,pollMilliseconds,pollMilliseconds);
    }
    void Log(string text){try{log(text);}catch(Exception){/* Diagnostics must never interrupt the game. */}}
    public void SetTarget(string path)
    {
        string full=String.IsNullOrEmpty(path)?null:Path.GetFullPath(path);
        lock(sync)
        {
            if(disposed||String.Equals(full,target,StringComparison.OrdinalIgnoreCase))return;
            generation++;change++;target=full;hasObserved=hasAccepted=dirty=readFailed=false;lastState=null;
            debounce.Change(Timeout.Infinite,Timeout.Infinite);
            if(watcher!=null){watcher.Dispose();watcher=null;}
            EnsureWatcher();
        }
        RequestCheck();
    }
    public bool IsCurrent(SaveReloadSnapshot snapshot)
    {lock(sync)return !disposed&&snapshot!=null&&snapshot.Generation==generation&&snapshot.Publication==publication&&String.Equals(snapshot.Path,target,StringComparison.OrdinalIgnoreCase);}
    public void RequestCheck(){ThreadPool.QueueUserWorkItem(delegate{Probe(false);});}
    public void Reload(){ThreadPool.QueueUserWorkItem(delegate{Probe(true);});}
    void EnsureWatcher()
    {
        if(!useWatcher||watcher!=null||target==null)return;
        string directory=Path.GetDirectoryName(target);if(!Directory.Exists(directory))return;
        FileSystemWatcher next=null;
        try
        {
            int epoch=generation;
            next=new FileSystemWatcher(directory){Filter="*",NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.Size|NotifyFilters.FileName,IncludeSubdirectories=false};
            next.Changed+=delegate(object sender,FileSystemEventArgs e){Signal(e.FullPath,null,epoch);};
            next.Created+=delegate(object sender,FileSystemEventArgs e){Signal(e.FullPath,null,epoch);};
            next.Deleted+=delegate(object sender,FileSystemEventArgs e){Signal(e.FullPath,null,epoch);};
            next.Renamed+=delegate(object sender,RenamedEventArgs e){Signal(e.FullPath,e.OldFullPath,epoch);};
            next.Error+=delegate(object sender,ErrorEventArgs e){WatcherError(epoch,e.GetException());};
            watcher=next;next.EnableRaisingEvents=true;
        }
        catch(IOException ex){if(next!=null)next.Dispose();watcher=null;Log("文件监听不可用，轮询继续："+ex.GetType().Name+" "+ex.Message);}
        catch(UnauthorizedAccessException ex){if(next!=null)next.Dispose();watcher=null;Log("文件监听无权限，轮询继续："+ex.Message);}
        catch(ArgumentException ex){if(next!=null)next.Dispose();watcher=null;Log("监听路径不可用，轮询继续："+ex.Message);}
        catch(System.Security.SecurityException ex){if(next!=null)next.Dispose();watcher=null;Log("文件监听被系统拒绝，轮询继续："+ex.Message);}
    }
    void Signal(string path,string oldPath,int epoch)
    {
        lock(sync)
        {
            if(disposed||epoch!=generation||target==null)return;
            if(String.Equals(path,target,StringComparison.OrdinalIgnoreCase)||String.Equals(oldPath,target,StringComparison.OrdinalIgnoreCase))Schedule();
        }
    }
    void WatcherError(int epoch,Exception error)
    {
        lock(sync)
        {
            if(disposed||epoch!=generation)return;
            if(watcher!=null){watcher.Dispose();watcher=null;}
        }
        Log("文件监听丢失事件，轮询接管并重建监听："+(error==null?"Unknown":error.GetType().Name+" "+error.Message));
        RequestCheck();
    }
    void Schedule()
    {
        change++;dirty=true;due=DateTime.UtcNow.AddMilliseconds(debounceMilliseconds);
        debounce.Change(debounceMilliseconds,Timeout.Infinite);
    }
    void Probe(bool force)
    {
        string path;int epoch;
        lock(sync){if(disposed||target==null)return;path=target;epoch=generation;}
        try
        {
            Stamp stamp=Stamp.Read(path);
            lock(sync)
            {
                if(disposed||epoch!=generation)return;
                EnsureWatcher();
                bool changed=!hasObserved||!observed.Same(stamp);observed=stamp;hasObserved=true;
                if(force||changed||!dirty&&!reading&&(readFailed||!hasAccepted||!accepted.Same(stamp)))Schedule();
            }
        }
        catch(IOException ex){Log("存档时间比对暂不可用："+ex.GetType().Name+" "+ex.Message);}
        catch(UnauthorizedAccessException ex){Log("存档时间比对无权限："+ex.Message);}
        catch(System.Security.SecurityException ex){Log("存档时间比对被系统拒绝："+ex.Message);}
    }
    async void OnDebounce(object state)
    {
        string path;int epoch,version;
        lock(sync)
        {
            if(disposed||target==null||!dirty||reading)return;
            int remaining=(int)Math.Ceiling((due-DateTime.UtcNow).TotalMilliseconds);
            if(remaining>0){debounce.Change(remaining,Timeout.Infinite);return;}
            reading=true;dirty=false;path=target;epoch=generation;version=change;
        }
        SaveReloadSnapshot snapshot=null;
        try
        {
            SaveState parsed=null;Stamp after=new Stamp();
            for(int attempt=0;attempt<4;attempt++)
            {
                lock(sync){if(disposed||epoch!=generation||version!=change)return;}
                try
                {
                    Stamp before=Stamp.Read(path);
                    if(!before.Exists)throw new FileNotFoundException("存档暂时被替换，等待下一次保存。",Path.GetFileName(path));
                    parsed=read(path);after=Stamp.Read(path);
                    if(parsed==null||!before.Same(after))throw new IOException("存档在读取期间发生变化。");
                    break;
                }
                catch(InvalidDataException){throw;}
                catch(IOException){if(attempt==3)throw;}
                await Task.Delay(retryMilliseconds).ConfigureAwait(false);
            }
            lock(sync)
            {
                if(disposed||epoch!=generation||version!=change)return;
                bool changed=lastState==null||!lastState.SameProgress(parsed);
                accepted=observed=after;hasAccepted=hasObserved=true;readFailed=false;lastState=parsed;
                if(changed)snapshot=new SaveReloadSnapshot(path,parsed,after.Time,after.Size,epoch,++publication);
            }
        }
        catch(Exception ex)
        {
            lock(sync){if(!disposed&&epoch==generation)readFailed=true;}
            Log("保留上一次有效存档 · "+Path.GetFileName(path)+" · "+ex.GetType().Name+"："+ex.Message);
        }
        finally
        {
            lock(sync)
            {
                reading=false;
                if(!disposed&&dirty)debounce.Change(Math.Max(1,(int)Math.Ceiling((due-DateTime.UtcNow).TotalMilliseconds)),Timeout.Infinite);
            }
        }
        if(snapshot!=null&&IsCurrent(snapshot))
        {
            try{var handler=Reloaded;if(handler!=null)handler(snapshot);}
            catch(Exception ex){Log("存档刷新回调失败："+ex.GetType().Name+" "+ex.Message);}
        }
    }
    public void Dispose()
    {
        lock(sync)
        {
            if(disposed)return;disposed=true;generation++;target=null;
            if(watcher!=null){watcher.Dispose();watcher=null;}
            poll.Dispose();debounce.Dispose();Reloaded=null;
        }
    }
}

internal static class SaveReloadDiagnostics
{
    static readonly object Sync=new object();
    public static void Write(string message)
    {
        try
        {
            lock(Sync)
            {
                string directory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Logs"),file=Path.Combine(directory,"save-reload.log");
                Directory.CreateDirectory(directory);
                if(File.Exists(file)&&new FileInfo(file).Length>256*1024)File.WriteAllText(file,"",new UTF8Encoding(false));
                File.AppendAllText(file,DateTime.UtcNow.ToString("u")+" "+message+Environment.NewLine,new UTF8Encoding(false));
            }
        }
        catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
    }
}
