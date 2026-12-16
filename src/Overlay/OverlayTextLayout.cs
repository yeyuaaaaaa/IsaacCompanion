using System;
using System.Collections.Generic;

// Width measurement is supplied by the caller so sizing, painting and tests share the same rows.
internal static class OverlayTextLayout
{
    public static string[] WrapTerms(string prefix,IEnumerable<string> terms,int width,Func<string,int> measure)
    {
        var rows=new List<string>();string line=prefix??"";bool hasTerm=false;
        foreach(string value in terms)
        {
            if(String.IsNullOrWhiteSpace(value))continue;
            string term=value.Trim();string candidate=line+(hasTerm?" · ":"")+term;
            if(line.Length>0&&measure(candidate)>Math.Max(1,width))
            {rows.Add(line);line=term;}else line=candidate;
            hasTerm=true;
        }
        if(line.Length>0)rows.Add(line);
        return rows.ToArray();
    }
}
