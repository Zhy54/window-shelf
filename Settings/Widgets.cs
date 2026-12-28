using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI.Text;

namespace WindowShelf;
public sealed partial class Shell {
    static void NameOf(DependencyObject target,string text){AutomationProperties.SetName(target,text);}
    static T Resource<T>(string key)=>(T)Application.Current.Resources[key];
    static TextBlock Txt(string value,double size=16,bool strong=false) {
        var t=new TextBlock{Text=value??"",TextWrapping=TextWrapping.Wrap,FontSize=size,
            VerticalAlignment=VerticalAlignment.Center};
        if(strong)t.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
        return t;
    }
    static TextBlock Note(string text)=>new(){Text=text,Style=Resource<Style>("CaptionText")};
    static StackPanel Stack(double spacing=6)=>new(){Spacing=spacing};
    static UIElement Add(Panel stack,UIElement child){stack.Children.Add(child);return child;}
    static Border Surface(UIElement child)=>new(){Style=Resource<Style>("SettingsSurface"),Child=child};
    void Section(Panel stack,string key,string help=null) {
        var header=Txt(T(key),19,true);
        header.Margin=new Thickness(0,stack.Children.Count==0?0:18,0,5);
        Add(stack,header);
        if(help!=null){var hint=Note(T(help));hint.Margin=new Thickness(0,0,0,6);Add(stack,hint);}
    }
    static Grid Flow(IEnumerable<FrameworkElement> controls,double min=158,bool modes=false) {
        var items=controls.ToArray();
        var g=new Grid{ColumnSpacing=8,RowSpacing=8};
        int previous=0;
        void Arrange(double width){
            int n=modes?PageLayout.ModeColumns(width):PageLayout.Columns(width,items.Length,min);
            if(n==previous)return;
            previous=n;g.ColumnDefinitions.Clear();g.RowDefinitions.Clear();
            for(int i=0;i<n;i++)g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            for(int i=0;i<items.Length;i++){
                if(i%n==0)g.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                Grid.SetRow(items[i],i/n);Grid.SetColumn(items[i],i%n);
            }
        }
        foreach(var item in items){item.HorizontalAlignment=HorizontalAlignment.Stretch;g.Children.Add(item);}
        Arrange(0);g.SizeChanged+=(_,e)=>Arrange(e.NewSize.Width);
        return g;
    }
    Button Btn(string key,Action click,bool primary=false) {
        var b=new Button{Content=Txt(T(key)),Padding=new Thickness(14,8,14,8),HorizontalContentAlignment=HorizontalAlignment.Center};
        NameOf(b,T(key));
        if(primary)b.Style=Resource<Style>("AccentButtonStyle");
        b.Click+=(_,_)=>click();return b;
    }
    SettingsCard Card(Panel stack,string key,FrameworkElement control,string detail=null,string glyph=null) {
        var label=T(key);
        var row=new SettingsCard{Header=Txt(label),Content=control,HorizontalAlignment=HorizontalAlignment.Stretch,
            MinHeight=68,Padding=new Thickness(16,14,16,14)};
        if(detail!=null)row.Description=Note(T(detail));
        if(glyph!=null)row.HeaderIcon=new FontIcon{Glyph=glyph};
        NameOf(control,label);if(stack!=null)Add(stack,row);return row;
    }
    ToggleSwitch Toggle(Panel stack,string key,bool initial,Action<bool> set,string help=null,string glyph=null,bool track=true){
        var toggle=new ToggleSwitch{IsOn=initial,OffContent="",OnContent="",MinWidth=0,HorizontalAlignment=HorizontalAlignment.Right};
        toggle.Toggled+=(_,_)=>{set(toggle.IsOn);if(track)Edit();};
        Card(stack,key,toggle,help,glyph);return toggle;
    }
    // Preserve the complete current selection using a wrapping text element. The flyout
    // has its own bounded scroll area so even long theme names remain reachable.
    Button Choice(Panel stack,string key,string[] options,int index,Action<int> set,string help=null,string glyph=null,bool track=true){
        var current=Txt(options[Math.Clamp(index,0,options.Length-1)]);
        var layout=new Grid{ColumnSpacing=10};
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var chevron=new FontIcon{Glyph="\uE70D",FontSize=12};
        Grid.SetColumn(chevron,1);Add(layout,current);Add(layout,chevron);
        var button=new Button{Content=layout,HorizontalContentAlignment=HorizontalAlignment.Stretch,MinWidth=156,MaxWidth=262,Padding=new Thickness(12,8,12,8)};
        button.Click+=(_,_)=>{
            var menu=Stack(3);
            var fly=new Flyout{Content=new ScrollViewer{Content=menu,MaxHeight=Math.Clamp(Root.ActualHeight-160,110,410),
                Width=Math.Clamp(Body.ActualWidth-70,180,300),HorizontalScrollMode=ScrollMode.Disabled,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalContentAlignment=HorizontalAlignment.Stretch}};
            for(int j=0;j<options.Length;j++){
                int pos=j;
                var choice=new Button{Content=Txt(options[j],16,index==j),HorizontalAlignment=HorizontalAlignment.Stretch,
                    HorizontalContentAlignment=HorizontalAlignment.Left,Style=Resource<Style>("SubtleButtonStyle"),Padding=new Thickness(10,8,14,8)};
                NameOf(choice,options[j]);
                choice.Click+=(_,_)=>{
                    fly.Hide();index=pos;current.Text=options[pos];set(pos);if(track)Edit();
                };
                Add(menu,choice);
            }
            fly.ShowAt(button);
        };
        Card(stack,key,button,help,glyph);return button;
    }
    NumberBox Number(Panel stack,string key,double value,double low,double high,Action<double> set,double step=1,string help=null,bool defer=false) {
        var box=new NumberBox{Width=198,Minimum=low,Maximum=high,SmallChange=step,LargeChange=step*5,Value=value,
            SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Inline,ValidationMode=NumberBoxValidationMode.Disabled};
        int page=selected;
        void UpdateNumber(double n){
            if(building||busy)return;
            if(!double.IsFinite(n)||n<box.Minimum||n>box.Maximum||
                Math.Abs(n-Math.Round(n,step<1?1:0))>.00001){
                Validate(box,page,T("invalidNumber"));Edit();return;
            }
            Validate(box,page,null);set(Math.Round(n,step<1?1:0));Edit();
        }
        box.ValueChanged+=(_,e)=>UpdateNumber(e.NewValue);
        // NumberBox defers ValueChanged until focus moves. Include in-progress text on close, too.
        TextBox input=null;
        box.Loaded+=(_,_)=>{
            var current=NumberInput(box);
            if(current==null||input==current)return;
            input=current;
            input.TextChanging+=(_,_)=>{
                if(current==input)UpdateNumber(double.TryParse(current.Text,System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.CurrentCulture,out var n)?n:double.NaN);
            };
        };
        if(!defer){Card(stack,key,box,help);return box;}
        // Reserve the final editor size. Create its visual tree once, near the viewport
        // or on keyboard focus, then keep the same input alive across page changes.
        var slot=new ContentControl{Width=box.Width,MinHeight=35,IsTabStop=true,
            HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Center};
        NameOf(box,T(key));
        void Mount(){
            if(slot.Content!=null)return;
            slot.EffectiveViewportChanged-=InRange;
            slot.Content=box;slot.IsTabStop=false;
        }
        void InRange(FrameworkElement sender,EffectiveViewportChangedEventArgs args){
            if(args.EffectiveViewport.Height>0&&Math.Abs(args.BringIntoViewDistanceY)<96)Mount();
        }
        slot.EffectiveViewportChanged+=InRange;
        slot.GotFocus+=(_,e)=>{
            if(!ReferenceEquals(e.OriginalSource,slot))return;
            Mount();box.Focus(FocusState.Keyboard);
        };
        Card(stack,key,slot,help);return box;
    }
    static TextBox NumberInput(DependencyObject element){
        if(element is TextBox text)return text;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(element);i++){
            var child=NumberInput(VisualTreeHelper.GetChild(element,i));
            if(child!=null)return child;
        }
        return null;
    }
    TextBox Input(Panel stack,string key,string initial,Action<string> set,bool track=true){
        var input=new TextBox{Text=initial??"",TextWrapping=TextWrapping.Wrap,MinHeight=38,MaxWidth=270,MinWidth=220,Padding=new Thickness(10,7,10,7),FontSize=16};
        input.TextChanged+=(_,_)=>{set(input.Text);if(track)Edit();};
        Card(stack,key,input);return input;
    }
}
