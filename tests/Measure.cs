using System;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Linq;
using WindowShelf;

// Offline text measurement only. Does not construct a Visual, window or control.
// Heights below are content envelopes, not a claim about live WinUI arrangements.
static class Measure {
    static Dictionary<string,object> memo=new Dictionary<string,object>();
    static double dpi;
    static double w;
    static CultureInfo locale;
    static Typeface face;
    static int lines;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    static FormattedText Text(string value,double size) {
        return new FormattedText(value,locale,FlowDirection.LeftToRight,face,size*dpi,Brushes.Black,dpi);
    }
    static double Height(string value,double width,double size){
        Check(width>40,"text space exhausted "+value+" "+width);
        string k=locale.Name+"|"+dpi+"|"+value+"|"+width+"|"+size;
        object hit;
        if(!memo.TryGetValue(k,out hit)) {
            var t=Text(value,size);
            t.Trimming=TextTrimming.None;
            t.MaxTextWidth=Math.Floor(width*dpi);
            Check(t.Width<=Math.Floor(width*dpi)+2,"line exceeds width "+value);
            hit=Math.Ceiling(t.Height)/dpi;
            memo[k]=hit;
        }
        double actual=(double)hit;
        if(actual>=size*1.9)lines++;
        return actual;
    }
    static double Row(string label,int field,string note=null) {
        double slot=w-36;
        Check(field<=slot,"field overflows "+label);
        bool wrap=w<620;
        double available=slot-(w<480?0:40)-(wrap?0:field+24);
        double textHeight=Height(label,available,16)+(note==null?0:4+Height(note,available,14));
        double controls=field>0?44:0;
        return Math.Max(68,32+(wrap?textHeight+8+controls:Math.Max(controls,textHeight)));
    }
    static double Actions(string[] texts,double min) {
        int n=PageLayout.Columns(w,texts.Length,min);
        double cell=(w-(n-1)*8)/n;
        double result=0;
        for(int i=0;i<texts.Length;i+=n)result+=texts.Skip(i).Take(n).Max(x=>Height(x,cell-32,16)+20)+8;
        return result;
    }
    static string Lbl(string key){return L.T(key);}
    static double Modes(){
        int n=PageLayout.ModeColumns(w);
        double cell=(w-(n-1)*8)/n;
        Check(n==4||n==2||n==1,"invalid mode grid");
        return (4/n)*(92+PageLayout.Modes.Max(x=>Height(Lbl(PageLayout.ModeKey(x)),cell-20,16)+Height(Lbl(PageLayout.ModeKey(x)+"Help"),cell-20,14)));
    }
    static double Rows(string[] keys,int width) {
        return keys.Sum(x=>Row(Lbl(x),width)+6);
    }
    static object Run(string root) {
        var cases=new List<object>();var old=new List<object>();
        string[] pages=PageLayout.Pages.Concat(new[]{"groupEditor","themeEditor","palettePicker","dialog"}).ToArray();
        string[] side={"reserveSpace","rightSide","railWidth","neighbours","trayContent","listMode","wheelPages","groupDisplay","edgeClose","showGroupCount","groupIndicator","compactClose","readClose"};
        string[] screen={"scope","position","spaceMode","followMode"};
        string[] look={"language","font","fontSize","iconSize","width","rowHeight","headerHeight","topInset","childIndent","closeWidth","hoverExpand","hoverCollapse","refreshInterval","showStart","showSearch","centerList"};
        string[] colors=PageLayout.ColorNames.Select(k=>"color"+k).ToArray();
        foreach(string lang in new[]{"zh-CN","en"}){
            locale=new CultureInfo(lang);L.Select(lang,root);
            face=new Typeface("Microsoft YaHei UI");
            dpi=1;
            var legacy=Text(Lbl("chooseDeck"),16);
            old.Add(new{lang=lang,cardRequired=598+28+18+200,minOuter=800,chromeExcluded=true,
                actualTitleWidth=Math.Ceiling(legacy.Width),label=Lbl("chooseDeck"),longNameWidth=Math.Ceiling(Text(new string('W',60),16).Width),oldThemeBox=226});
            face=new Typeface(lang=="zh-CN"?"Microsoft YaHei UI":"Segoe UI");
            foreach(int pct in new[]{100,125,150,175,200}){
                dpi=pct/100.0;
                foreach(var outer in new[]{new[]{500,400},new[]{620,450},new[]{700,500},new[]{800,520},new[]{960,640},new[]{980,648},new[]{1056,770},new[]{1280,900},new[]{(int)(1366/dpi),(int)(768/dpi)}}){
                    int area=outer[0]-20,client=outer[1]-48;
                    area-=area>=PageLayout.OpenAt?PageLayout.PaneWidth:area>=PageLayout.CompactAt?52:0;
                    w=Math.Min(1024,area)-2*PageLayout.Inset(area)-18;
                    lines=0;
                    double footerRoom=(Math.Min(1024,area-28)-20)/(area<600?2:3.6)-28;
                    double buttons=24+18+Math.Max(Height(Lbl("applyNow"),footerRoom,16),Height(Lbl("revert"),footerRoom,16));
                    Check(client-buttons>130,"footer left too little vertical space");
                    string longLabel=lang=="zh-CN"?new string('窗',60):new string('W',60);
                    double name=Height(longLabel,w-114,17);
                    double path=Height(@"D:\example\"+longLabel+@"\DeckZ.exe",w-70,16);
                    double longRow=Row(longLabel,270,Lbl("searchHelp"));
                    Check(name>35&&path>30&&longRow>68,"long field must grow, not truncate");
                    double palette=Rows(colors,220);
                    double reading=Height(Lbl("aboutCredit"),w-36,16)+Height(File.ReadAllText(Path.Combine(root,"LICENSE")),w-36,15);
                    double modes=Modes();
                    double[] body={
                        modes*3+Rows(side,262)+2*Rows(screen,262)+Height(Lbl("screenHelp"),w,14)+Height(Lbl("sideHelp"),w,14)+Height(Lbl("closeHelp"),w,14)+Height(Lbl("readWidthHelp"),w,14)+Height(Lbl("closeMiddle"),206,16),
                        3*(name+Height("WINWORD.exe  ·  EXCEL.exe  ·  POWERPNT.exe",w-114,14)+Actions(new[]{Lbl("editGroup"),Lbl("removeGroup")},158)+52)+Row(Lbl("neverAll"),78)+Row(Lbl("runningApp"),270)+Row(longLabel,262),
                        Rows(new[]{"startLeft","startRight"},262)+Row(Lbl("coexist"),76,Lbl("searchHelp"))+path+Height(Lbl("deckHelp"),w,14)+150,
                        Rows(look,270)+palette,
                        Rows(new[]{"themeMode","themeManualPicker","themeLight","themeDark","themeEditor"},262)+Rows(new[]{"themeDarkStart","themeLightStart"},242)+palette+Actions(new[]{Lbl("themeNew"),Lbl("themeCopy"),Lbl("themeRename"),Lbl("themeDelete")},134),
                        Height(Lbl("jsonHint"),w,14)+Height(Lbl("jsonNote"),w,14)+path+90+
                            Actions(new[]{Lbl("jsonHelp"),Lbl("jsonFolder")},190)+
                            Actions(new[]{Lbl("jsonPatch"),Lbl("jsonEdit"),Lbl("jsonImport"),Lbl("jsonExport")},165),
                        reading+220,
                        Row(Lbl("groupName"),270)+Actions(new[]{Lbl("pickAvatar"),Lbl("clearAvatar")},158)+Height(Lbl("ruleHint"),w-40,16)+Height(string.Join("\n",Enumerable.Repeat(longLabel+".exe",12)),w-64,16)+Actions(new[]{Lbl("localSave"),Lbl("localCancel")},158)+220,
                        name+Actions(new[]{Lbl("themeNew"),Lbl("themeCopy"),Lbl("themeRename"),Lbl("themeDelete")},134)+palette,
                        550,Height(Lbl("themeNameError"),270,14)+Height(longLabel,270,16)+128
                    };
                    Check(body.Length==pages.Length,"missing page measurements");
                    var envelopes=new List<object>();
                    for(int i=0;i<pages.Length;i++) {
                        bool modal=i>=PageLayout.Pages.Length+2;
                        double viewport=modal?Math.Max(112,client-235):client-(i==0||i==2||i==3||i==4||i==5?buttons:0);
                        double required=Math.Ceiling(body[i]+(modal?0:128));
                        double scroll=Math.Max(0,required-viewport);
                        Check(viewport>=100&&required-scroll<=viewport+.01,"last row unreachable");
                        envelopes.Add(new{section=pages[i],content=required,viewport=Math.Floor(viewport),estimatedScroll=Math.Ceiling(scroll)});
                    }
                    cases.Add(new{language=lang,scale=pct,outer=outer,usable=w,modeColumns=PageLayout.ModeColumns(w),wrapped=w<620,
                        footer=Math.Ceiling(buttons),longNameHeight=Math.Ceiling(name),longPathHeight=Math.Ceiling(path),multilineFields=lines,measurements=envelopes});
                }
            }
        }
        Console.WriteLine("Measured {0} viewport/language/scale combinations, {1} distinct text runs",cases.Count,memo.Count);
        return new{realWindow=false,model="WPF FormattedText, conservative layout envelopes in logical pixels, no WinUI rendering",legacy=old,cases=cases};
    }
    [STAThread] static int Main(string[] args){
        try {
            File.WriteAllText(args[1],new JavaScriptSerializer().Serialize(Run(args[0])));
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    }
}
