using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

internal static class ModZipEncoding
{
    static readonly UTF8Encoding StrictUtf8=new UTF8Encoding(false,true);
    static Encoding LegacyEncoding()
    {
        // .NET Framework has CP936 built in. Register CodePagesEncodingProvider on runtimes
        // that expose it, without adding a NuGet dependency to the Framework build.
        Type provider=Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages",false);
        MethodInfo register=typeof(Encoding).GetMethod("RegisterProvider",BindingFlags.Public|BindingFlags.Static);
        if(provider!=null&&register!=null)
        {
            PropertyInfo instance=provider.GetProperty("Instance",BindingFlags.Public|BindingFlags.Static);
            if(instance!=null)register.Invoke(null,new[]{instance.GetValue(null,null)});
        }
        return Encoding.GetEncoding(936,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
    }
    public static string[] ReadNames(Stream stream,int limit)
    {
        Encoding gbk=LegacyEncoding(); // Called before opening/extracting the ZIP.
        long length=stream.Length;
        if(length<22)throw new InvalidDataException("ZIP 目录不完整。");
        int size=(int)Math.Min(length,65557);var tail=new byte[size];stream.Position=length-size;
        int read=0;while(read<size){int n=stream.Read(tail,read,size-read);if(n==0)throw new InvalidDataException("ZIP 目录读取失败。");read+=n;}
        int end=-1;
        for(int i=size-22;i>=0;i--)if(BitConverter.ToUInt32(tail,i)==0x06054b50 && i+22+BitConverter.ToUInt16(tail,i+20)==size){end=i;break;}
        if(end<0)throw new InvalidDataException("未找到完整的 ZIP 中央目录。");
        int count=BitConverter.ToUInt16(tail,end+10);
        if(BitConverter.ToUInt16(tail,end+4)!=0||BitConverter.ToUInt16(tail,end+6)!=0||BitConverter.ToUInt16(tail,end+8)!=count)
            throw new InvalidDataException("不支持分卷 ZIP，请先解压后导入文件夹。");
        uint bytes=BitConverter.ToUInt32(tail,end+12),offset=BitConverter.ToUInt32(tail,end+16);
        long centralOffset=offset,centralBytes=bytes,recordBoundary=length-size+end;
        if(count==65535||offset==UInt32.MaxValue||bytes==UInt32.MaxValue)
        {
            long locator=recordBoundary-20;
            if(locator<0)throw new InvalidDataException("ZIP64 定位记录不完整。");
            using(var reader=new BinaryReader(stream,Encoding.UTF8,true))
            {
                stream.Position=locator;
                if(reader.ReadUInt32()!=0x07064b50||reader.ReadUInt32()!=0)throw new InvalidDataException("ZIP64 定位记录无效。");
                ulong position=reader.ReadUInt64();uint disks=reader.ReadUInt32();
                if(disks!=1||position>(ulong)Math.Max(0,locator-56))throw new InvalidDataException("ZIP64 分卷或目录越界。");
                stream.Position=(long)position;
                if(reader.ReadUInt32()!=0x06064b50)throw new InvalidDataException("ZIP64 中央目录无效。");
                ulong recordSize=reader.ReadUInt64();reader.ReadUInt16();reader.ReadUInt16();uint disk=reader.ReadUInt32(),startDisk=reader.ReadUInt32();
                ulong entries=reader.ReadUInt64(),total=reader.ReadUInt64(),totalBytes=reader.ReadUInt64(),start=reader.ReadUInt64();
                if(recordSize<44||recordSize>(ulong)locator-position-12||disk!=0||startDisk!=0||entries!=total||total>(ulong)limit||totalBytes>(ulong)length||start>(ulong)length)
                    throw new InvalidDataException("ZIP64 文件数量超限或目录越界。");
                count=(int)total;centralBytes=(long)totalBytes;centralOffset=(long)start;recordBoundary=(long)position;
            }
        }
        long boundary=centralOffset+centralBytes;
        if(count>limit||boundary>recordBoundary)throw new InvalidDataException("ZIP 文件数量超限或目录越界。");
        var names=new List<string>();stream.Position=centralOffset;
        using(var reader=new BinaryReader(stream,Encoding.UTF8,true))
        {
            for(int i=0;i<count;i++)
            {
                long start=stream.Position;
                if(start+46>boundary||reader.ReadUInt32()!=0x02014b50)throw new InvalidDataException("ZIP 中央目录无效。");
                reader.ReadUInt16();reader.ReadUInt16();ushort flags=reader.ReadUInt16();
                stream.Position=start+28;int nameSize=reader.ReadUInt16(),extra=reader.ReadUInt16(),comment=reader.ReadUInt16();
                if(nameSize==0||nameSize>4096||start+46+nameSize+extra+comment>boundary)throw new InvalidDataException("ZIP 文件名或目录长度无效。");
                stream.Position=start+46;byte[] raw=reader.ReadBytes(nameSize);
                string name;
                try{name=StrictUtf8.GetString(raw);}
                catch(DecoderFallbackException)
                {
                    if((flags&2048)!=0)throw new InvalidDataException("ZIP 的 UTF-8 文件名无效。");
                    try{name=gbk.GetString(raw);}catch(DecoderFallbackException){throw new InvalidDataException("ZIP 文件名不是有效 UTF-8 或 GBK 编码。");}
                }
                names.Add(name);stream.Position=start+46+nameSize+extra+comment;
            }
        }
        stream.Position=0;return names.ToArray();
    }
}
