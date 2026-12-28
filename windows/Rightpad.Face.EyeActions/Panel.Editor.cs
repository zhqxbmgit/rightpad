using System.Windows;
using System.Windows.Controls;
using static Rightpad.Face.Validation.KeyDirectory;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private bool picker;
    private BindingKind group;
    private int page;
    private Plan? timing;
    private enum Setting { Delay, TapLength, Cover, Mouse }
    private Setting field;

    private void OpenKeys(Intent eye)
    {
        selected=eye;
        var current=rendered.Plan[eye].Key;
        group=current?.Kind??BindingKind.Xbox;
        page=0;
        if(current is { } key)
            for(int i=0;i<Count(group);i++)
                if(Page(group,i).Contains(key)) {page=i;break;}
        picker=true;
        Render();
    }

    private void Picker(Plan plan)
    {
        var rule=plan[selected];
        var other=selected==Left?Right:Left;
        string title=Eye(selected)+"闭合 · 当前 "+Full(rule.Key);
        void Choose(FaceBinding? key)
        {
            if(key!=null && key==plan[other].Key) return;
            Commit(plan.Set(selected,rule with {Key=key,Enabled=key!=null && rule.Enabled}));
        }
        Row(Line(
            (Btn("back","‹ 返回",()=>{picker=false;Render();}),1),
            (Fitted(Text(title,font)),compact?2.15:3.40),
            (Btn("clear","解除绑定",()=>Choose(null),rule.Key!=null),1.36)),line);
        Button Tab(BindingKind category,string name)=>Btn("type"+category,name,()=>{
            group=category;
            page=category==BindingKind.Keyboard?-1:0;
            Render();
        },marked:group==category);
        Row(Strip(Tab(BindingKind.Xbox,"手柄"),Tab(BindingKind.Keyboard,"键盘"),Tab(BindingKind.Mouse,"鼠标")),line);

        // Reuse the T06 labels, keyboard groups and page order, including Xbox Start before Back.
        if(page<0) {
            var groups=new List<UIElement>();
            for(int i=0;i<Groups.Length;i++) {
                int index=i;
                groups.Add(Btn("group"+i,Groups[i],()=>{page=index;Render();}));
            }
            Row(Matrix(3,4,groups));
            return;
        }

        var entries=Page(group,page);
        var grid=new List<UIElement>();
        foreach(var key in entries) {
            bool used=plan[other].Key==key;
            bool current=rule.Key==key;
            string label=(current?"✓  ":"")+Label(key);
            string occupancy=Eye(other)+"占用";
            string access=Full(key)+(used?"，"+occupancy:current?"，当前绑定":"");
            var b=Btn("bind"+key.Key,label,()=>Choose(key),!used,current,access,font+(compact?3:8));
            b.CommandParameter=key;
            if(used) {
                var stack=new StackPanel();
                stack.Children.Add(Text(label,font+(compact?3:8),null,true));
                stack.Children.Add(Text(occupancy,font-2,"Muted"));
                foreach(TextBlock text in stack.Children) text.TextAlignment=TextAlignment.Center;
                b.Content=Fitted(stack);
            }
            grid.Add(b);
        }
        Row(entries.Length<=6?Matrix(3,2,grid):Matrix(4,3,grid));
        if(group==BindingKind.Mouse) {
            Row(Fitted(Text("仅模拟鼠标键，不发送真实点击",font-2,"Muted")),line);
            return;
        }
        int count=Count(group);
        string position=$"{page+1} / {count}";
        UIElement middle=group==BindingKind.Keyboard
            ?Btn("groups",Groups[page]+"   "+position,()=>{page=-1;Render();},access:"返回键盘分组，"+Groups[page])
            :Fitted(Text("第 "+position+" 页",font));
        Row(Line((Btn("prev","上一页",()=>{page--;Render();},page>0),1),
            (middle,2.3),(Btn("next","下一页",()=>{page++;Render();},page+1<count),1)),line);
    }

    private void Editor(View v)
    {
        var plan=v.Plan;
        var rule=plan[selected];
        bool editable=CanEdit && timing==null;
        string eye=Eye(selected)+"闭合";
        var heading=Text(eye,font+5,null,true);
        var headingBox=Fitted(heading,HorizontalAlignment.Left);
        headingBox.Margin=new Thickness(10,0,0,0);
        Row(Line((headingBox,1.3),(Btn("limits",timing==null?"时间与保护  ⌄":"时间与保护  ⌃",()=>{
            if(timing==null) {
                Pause(Cause.Paused);
                timing=plan;
                field=Setting.Delay;
            } else timing=null;
            Render();
        },CanEdit,timing!=null, timing==null?"展开时间与保护":"收起并放弃时间草稿"),1)),line);
        string caption=rule.Key==null?"选择按键":"绑定按键     "+Full(rule.Key);
        Row(Btn("binding",caption+"   ›",()=>OpenKeys(selected),editable,access:eye+"，"+caption),line);
        Button Mode(TriggerMode mode)=>Btn("mode"+mode,(rule.Mode==mode?"✓  ":"")+ModeName(mode),
            ()=>Commit(plan.Set(selected,rule with {Mode=mode})),editable,rule.Mode==mode,eye+"，"+ModeName(mode));
        Row(Strip(Mode(Hold),Mode(Toggle),Mode(Tap)),line);
        if(timing!=null) {
            Timing(timing);
            return;
        }
        var hint=rule.Mode switch {
            Hold=>"闭眼时按住，放松就松开。",
            Toggle=>"闭眼一次锁定，放松后再闭一次解锁。",
            _=>$"单击 {rule.TapMs} 毫秒，持续闭眼不连发。"
        };
        Row(Fitted(Text(hint,font-2,"Muted")),compact?34:54);

        SourceControls(v);
    }

    private void Timing(Plan draft)
    {
        var rule=draft[selected];
        bool tap=rule.Mode==Tap;
        Button Item(Setting kind,string title)=>Btn("field"+kind,title,()=>{field=kind;Render();},marked:field==kind);
        var fields=new List<UIElement> {Item(Setting.Delay,"触发延时")};
        if(tap) fields.Add(Item(Setting.TapLength,"单击时长"));
        if(SupportsCover) fields.Add(Item(Setting.Cover,"遮挡宽限"));
        fields.Add(Item(Setting.Mouse,"鼠标保护"));
        Row(Strip(fields.ToArray()),line);
        var (value,min,max,fine,coarse,description)=field switch {
            Setting.Delay=>(rule.DelayMs,0,1000,1,10,Eye(selected)+"额外等待"),
            Setting.TapLength=>(rule.TapMs,1,200,1,10,Eye(selected)+"单击时长"),
            Setting.Cover=>(draft.Safety.LossMs,0,2000,10,100,"双眼共用 · 短暂遮挡"),
            _=>(draft.Safety.MouseSeconds,1,120,1,10,"双眼共用 · 鼠标左右键最长按住")
        };
        var unit=field==Setting.Mouse?" 秒":" 毫秒";
        Row(Fitted(Text(description+"    "+value+unit,font+4,"Amber",true)),compact?34:100);
        Button By(int change)=>Btn("by"+change,change<0?"− "+(-change):"+ "+change,()=>{
            int n=Math.Clamp(value+change,min,max);
            timing=field switch {
                Setting.Delay=>draft.Set(selected,rule with {DelayMs=n}),
                Setting.TapLength=>draft.Set(selected,rule with {TapMs=n}),
                Setting.Cover=>draft with {Safety=draft.Safety with {LossMs=n}},
                _=>draft with {Safety=draft.Safety with {MouseSeconds=n}}
            };
            Render();
        },change<0?value>min:value<max,access:description+(change<0?"减":"加")+Math.Abs(change)+unit);
        Row(Strip(By(-coarse),By(-fine),By(fine),By(coarse)));
        Row(Strip(Btn("defaults","本项默认",()=>{
            timing=field switch {
                Setting.Delay=>draft.Set(selected,rule with {DelayMs=new Binding().DelayMs}),
                Setting.TapLength=>draft.Set(selected,rule with {TapMs=new Binding().TapMs}),
                Setting.Cover=>draft with {Safety=draft.Safety with {LossMs=Plan.Empty.Safety.LossMs}},
                _=>draft with {Safety=draft.Safety with {MouseSeconds=Plan.Empty.Safety.MouseSeconds}}
            };
            Render();
        }),Btn("cancel","取消",()=>{timing=null;Render();}),
            Btn("apply","应用",()=>Commit(draft),marked:true)),line);
    }
}
