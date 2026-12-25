using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace WindowShelf;

internal static class ConfigJson {
    internal const int Limit=1024*1024;
    static readonly JsonSerializerOptions Format=new(Client.Json){
        WriteIndented=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    internal static string Export(AppSettings current)=>JsonSerializer.Serialize(current,Format);
    static void Unique(JsonElement element,string path){
        if(element.ValueKind==JsonValueKind.Array){
            int i=0;
            foreach(var item in element.EnumerateArray())Unique(item,path+"["+(i++)+"]");
        }else if(element.ValueKind==JsonValueKind.Object){
            var keys=new HashSet<string>(StringComparer.Ordinal);
            foreach(var p in element.EnumerateObject()){
                if(string.IsNullOrWhiteSpace(p.Name)||!keys.Add(p.Name))throw new JsonException(path+"."+p.Name);
                Unique(p.Value,path+"."+p.Name);
            }
        }
    }
    static void Merge(JsonObject target,JsonObject patch){
        foreach(var pair in patch){
            if(pair.Value is JsonObject child && target[pair.Key] is JsonObject dest)Merge(dest,child);
            else target[pair.Key]=pair.Value?.DeepClone();
        }
    }
    static string[] Diff(JsonObject a,JsonObject b)=>a.Where(p=>!JsonNode.DeepEquals(p.Value,b[p.Key])).Select(p=>p.Key).ToArray();
    internal static AppSettings Stage(AppSettings current,string text,out string[] changed){
        if(Encoding.UTF8.GetByteCount(text)>Limit)throw new JsonException("1 MiB");
        using var doc=JsonDocument.Parse(text);
        Unique(doc.RootElement,"$");
        if(JsonNode.Parse(text) is not JsonObject patch)throw new JsonException("$");
        var original=JsonNode.Parse(Export(current)).AsObject();
        var merged=original.DeepClone().AsObject();
        Merge(merged,patch);
        var data=merged.Deserialize<AppSettings>(Format);
        if(data.DeckZPath==null)throw new JsonException("DeckZPath");
        if(data.Displays==null||data.Displays.Values.Any(x=>x is not ("off" or "all" or "local")))
            throw new JsonException("Displays");
        if(data.ScreenOptions==null||data.ScreenOptions.Values.Any(x=>x==null||x.BeforePin is <0 or >4))
            throw new JsonException("ScreenOptions");
        var before=JsonNode.Parse(Export(data)).AsObject();
        data.Normalize();
        var after=JsonNode.Parse(Export(data)).AsObject();
        var invalid=Diff(before,after).Where(k=>k!="Reading"&&k!="AllMembers"&&k!="RowHeight").ToList();
        if(before["RowHeight"].GetValue<int>() is <28 or >96)invalid.Add("RowHeight");
        if(invalid.Count!=0)throw new JsonException(string.Join(", ",invalid));
        foreach(var palette in data.Themes.Items.Select(t=>t.Colors).Append(data.Colors))
            foreach(var name in PageLayout.ColorNames)
                if(!ShelfPalette.TryInput((string)typeof(ShelfPalette).GetField(name).GetValue(palette),out _))
                    throw new JsonException("Colors."+name);
        changed=Diff(original,after);
        return data;
    }
}
