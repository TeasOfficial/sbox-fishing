using Sandbox.UI;
namespace Fishing;

public sealed partial class HarborHud : PanelComponent
{
    const string PreviewVersion="0.1.0";
    Harbor H=>Harbor.Current;
    Profile P=>H.State.Me;
    Panel root,window,content,meter,bar,stress,danger;
    Label place,stats,conditions,message,tip,progress,prompt;
    Panel flash,gameHud;
    Label footer;
    string idleFooter;
    int chosen,dragFrom=-1,hoverSlot=-1,shopMode;
    string confirm="",filter="全部";
    readonly List<Panel> slots=new();
    readonly Dictionary<int,Label> readouts=new();
    readonly Dictionary<int,Label> burnerLabels=new();
    int revision=-1;
    bool open;
    string last="";
    readonly HashSet<int> ingredients=new();
    string search="",chat="",price="",target="";
    int device;
    int page;
    static readonly string[] tabs={"背包","商店","制作","厨房","设施","仓库","市场","技能","委托","图鉴","渔友","帮助"};

    static Panel Box(Panel parent,string style)
    {
        var box=new Panel();box.AddClass(style);parent.AddChild(box);return box;
    }
    static Label Text(Panel parent,string text,string style="name")
    {
        var label=new Label{Text=text,Tokenize=false,IsRich=false};label.AddClass(style);parent.AddChild(label);return label;
    }
    static void Btn(Panel parent,string title,Action click,string style="btn")
    {
        var b=new Button{Text=title};b.AddClass(style);b.AddEventListener("onclick",click);parent.AddChild(b);
    }
    static TextEntry Entry(Panel parent,string value,string hint)
    {
        var t=new TextEntry{Text=value,Placeholder=hint};t.AddClass("field");parent.AddChild(t);return t;
    }
    void Build()
    {
        Panel.StyleSheet.Parse(Styles);
        root=Box(Panel,"overlay");
        flash=Box(root,"flash");
        gameHud=Box(root,"hud");
        var left=Box(gameHud,"badge");
        place=Text(left,"FISHING    /    GM_WATER","title");
        stats=Text(left,"正在连接渔港…","num");
        conditions=Text(left,"","soft");
        var right=Box(gameHud,"shortcut");
        Text(right,"TAB    渔港菜单","title");
        Text(right,"E  拾取     R  收竿","soft");
        Text(gameHud,"·","dot");
        message=Text(gameHud,"","message");
        var guide=Box(gameHud,"guide");
        progress=Text(guide,"","title");
        meter=Box(guide,"meter");bar=Box(meter,"bar");
        stress=Box(guide,"stress");danger=Box(stress,"danger");
        tip=Text(guide,"","num");
        prompt=Text(guide,"","soft");
        var watermark=Box(gameHud,"watermark");
        Text(watermark,$"FISHING  v{PreviewVersion}    /    超前测试版本","watermarkTitle");
        Text(watermark,"多项功能尚未完善，体验可能不稳定","watermarkNote");
    }
    protected override void OnUpdate()
    {
        base.OnUpdate();
        if(Panel==null || H==null)return;
        if(root==null)Build();
        if(H.State==null || H.Local==null) return;
        var s=H.Local;
        flash.Style.Opacity=Math.Clamp(s.Flash*.75f,0,.42f);
        var f=H.Snapshot;
        var hour=(int)(f.Hour*60);
        place.Text=$"FISHING   /   GM_WATER     {hour/60:00}:{hour%60:00}   "+(f.Weather==1?"雨":f.Weather==2?"雪":"晴");
        stats.Text=$"Lv. {P.Level}    {P.Exp} / {Sea.Need(P)} 经验      {P.Money:N0} 渔币";
        conditions.Text=$"饱食 {P.Hunger:0}   氧气 {s.Oxygen:0}   生命 {s.Health}   护甲 {s.Armor}   包 {P.Bag.Count}/20   {f.People.Count} 人";
        message.Text=H.NoticeUntil>Time.Now?H.Notice:"";
        message.SetClass("hide",message.Text=="");
        string change=P.FastReel?"Shift 减速":"Shift 加速";
        bool fast=s.Fast!=P.FastReel;
        var aim=H.Preview;
        var active=s.Stage>=3;
        var target=s.Lines.Count>s.Focus?s.Lines[s.Focus]:null;
        bool practice=s.Drill>0;
        string drill=s.Drill switch{1=>"黄金鱼",2=>"鱼龙",3=>"六钩",_=>""};
        var line=s.LineSpeed<0?"收线":s.LineSpeed>0?"放线":s.Length>=s.LineLimit?"已放满":"停线";
        progress.Text=s.Stage switch
        {
            0=>practice?$"单竿练习    ·    {drill}    ·    R 退出":$"准备抛竿    ·    {s.Hooks} 钩",
            1=>$"蓄力 {s.Charge*100:0}%    ·    "+(aim.Open?$"预计落点 {aim.Reach*.01905f:0.0} m":"落点受阻"),
            2=>"抛投中",
            _=>(s.Bites>0?$"已上钩  {s.Bites} / {s.Hooks}":"静候咬钩")+"    ·    "+line+(fast?"  ×2":"")
        };
        if(s.Bites>0 && target!=null && target.Load!=Pull.Empty)
        {
            string kind=target.Load switch
            {
                Pull.Small=>"小鱼",Pull.Strong=>"大鱼",Pull.Fierce=>"凶猛生物",
                Pull.Rare=>"稀有生物",Pull.Weight=>"重物",_=>"轻物"
            };
            string effort=target.Run?"冲刺":target.Warn?"即将冲刺":target.Energy>0?"挣扎":target.Load>=Pull.Small?"力竭":line;
            string stamina=target.Load>=Pull.Small?$"   体力 {target.Energy*100:0}%":"";
            string hook=s.Hooks>1?$"{s.Focus+1} 号钩    {s.Bites}/{s.Hooks}    ":"";
            progress.Text=(practice?"练习   ":"")+hook+kind+"   ·   "+effort+stamina;
        }
        float fill=s.Stage==1?s.Charge:s.Stage==2?s.Flight:active?s.Length/s.LineLimit:0;
        bar.Style.Width=Length.Percent(H.Inspect==""?100*fill:0);
        bar.SetClass("hot",s.Bites>0 || (s.Stage==1 && !aim.Open));
        stress.SetClass("hide",!active || s.Bites==0 && s.Tension<=0 || H.Inspect!="");
        danger.Style.Width=Length.Percent(s.Tension*100);
        tip.Text=active?$"钩深 {s.Depth*.01905f:0.0} m    线 {s.Length*.01905f:0.0} / {s.LineLimit*.01905f:0.0} m    张力 {s.Tension*100:0}%"
            :"鱼饵   "+(P.Bait==""?"空钩":Book.Label(P.Bait))+"      假饵   "+Book.Label(P.Lure);
        prompt.Text=s.Stage switch
        {
            0=>"按住左键蓄力，松开抛竿    ·    "+change,
            1=>(aim.Open?"松开左键抛竿":"靠近水边或抬高竿尖")+"    ·    R 取消",
            _=>"左键放线    右键收线    "+change+"    R 收竿"
        };
        if(s.Stage==0 && !practice && P.TCatch==0 && Sea.BeginnerBait(P.Bait))
            tip.Text="第一竿可用空钩    ·    朝向水面，等浮漂下沉";
        if(active && s.Bites==0)prompt.Text="等铃声再收线    ·    左键放线    右键收线    R 收竿";
        if(s.Bites>0)prompt.Text="按住右键收线    ·    松开降张力    ·    "+change;
        if(s.Bites>0 && target?.Load==Pull.Empty)prompt.Text="渔获已到岸    ·    收完其余钩线后结算";
        if(s.Sonar!="")prompt.Text=s.Sonar;
        if(target?.Warn==true)prompt.Text="即将冲刺    ·    松开右键，准备放线";
        if(target?.Run==true)prompt.Text="正在冲刺    ·    松开右键，短按左键放线";
        if(s.Tension>.62f)prompt.Text="断线危险    ·    松开右键，左键放线或靠近浮漂";
        prompt.SetClass("warning",s.Tension>.62f || target?.Run==true || target?.Warn==true);
        danger.SetClass("warningBar",s.Tension>.62f);
        if(s.Gull>0)prompt.Text=$"飞鸟将在 {s.Gull:0.0} 秒后到达    按 R 击退";
        if(s.Chair>0 && !active)tip.Text+="    ·    "+Book.Label("it_chair"+s.Chair)+(s.Chair==5?"  免耗饵":s.Efficiency>0?"  效率 +"+s.Efficiency:"");
        var item=H.Nearest();
        if(item!=null && s.Stage==0)prompt.Text=Book.Label(item.Item)+(item.Hp>0?$"   生命 {item.Hp}   ·   右键攻击":"")+"    ·    E 拾取    ·    Tab 背包";
        if(H.Menu && H.Tab=="设施" && revision==H.Revision)
        {
            foreach(var deviceState in P.Devices)
            {
                if(readouts.TryGetValue(deviceState.Id,out var label))label.Text=Readout(deviceState);
                if(deviceState.Id!=device)continue;
                foreach(var pair in burnerLabels)
                    if(pair.Key<deviceState.Contents.Count)pair.Value.Text=CookStatus(deviceState.Contents[pair.Key]);
            }
        }
        if(H.Inspect!="")
        {
            var def=Book.Get(H.Inspect);
            progress.Text="图鉴    /    "+Book.Label(H.Inspect);
            tip.Text=Book.Stars[def.Rarity]+(def.Sources.Count>1?$"     {H.Variant+1} / {def.Sources.Count}":"");
            prompt.Text=(def.Sources.Count>1?"左键切换外观    ·    ":"")+"E 或右键返回";
        }
        gameHud.SetClass("hide",H.Menu);
        if(H.Menu && footer!=null)footer.Text=H.NoticeUntil>Time.Now?H.Notice:idleFooter;
        if(open!=H.Menu || last!=H.Tab || H.Menu && revision!=H.Revision)
        {
            if(H.Menu && last!=H.Tab){page=0;ingredients.Clear();}
            dragFrom=hoverSlot=-1;slots.Clear();footer=null;
            if(!H.Menu || last!=H.Tab)confirm="";
            open=H.Menu;last=H.Tab;revision=H.Revision;
            burnerLabels.Clear();readouts.Clear();window?.Delete();window=null;
            if(open)DrawMenu();
        }
    }
    void Refresh(){revision=-1;}
    void Go(string tab){H.Tab=tab;Refresh();}
    void Do(string op,int i=0,int n=0,string key=""){confirm="";ingredients.Clear();H.Action(op,i,n,key);}
    Panel Row(string label="",string detail="")
    {
        var row=Box(content,"row");
        if(label!="") Text(row,label,"name");
        if(detail!="") Text(row,detail,"desc");
        return row;
    }
    void Heading(string label)=>Text(content,label,"head");
    void Explanation(string text)=>Text(content,text,"explain");
    static string MaterialNames(IEnumerable<string> ids)=>string.Join("  ",ids.GroupBy(x=>x).Select(g=>Book.Label(g.Key)+(g.Count()==1?"":" ×"+g.Count())));
    void DrawMenu()
    {
        window=Box(root,"shade");
        var card=Box(window,"card");
        var top=Box(card,"top");
        var brand=Box(top,"brand");
        Text(brand,"FISHING    /    海风码头","overline");
        Text(brand,H.Tab,"big");
        var info=Box(top,"summary");
        Text(info,$"Lv. {P.Level}     {P.Exp} / {Sea.Need(P)} 经验","meta");
        Text(info,$"背包   {P.Bag.Count} / 20","meta");
        Text(info,$"{P.Money:N0}  渔币","price");
        Btn(top,"关闭    E",()=>H.Menu=false);
        var body=Box(card,"body");
        var nav=Box(body,"nav");
        string[] groups={"随身","工坊","交易","成长","社区"};
        for(int j=0;j<tabs.Length;j++)
        {
            int group=j switch{0=>0,2=>1,5=>2,7=>3,10=>4,_=>-1};
            if(group>=0)Text(nav,groups[group],"group");
            var t=tabs[j];
            Btn(nav,t,()=>Go(t),H.Tab==t?"selectednav":"tab");
        }
        content=Box(body,"content");
        window.AddEventListener("onmouseup",EndDrag);
        switch(H.Tab)
        {
            case "背包": Bag();break;
            case "商店": Shop();break;
            case "制作": Crafts();break;
            case "厨房": Kitchen(); break;
            case "设施": Devices();break;
            case "仓库": Vault();break;
            case "市场": Market();break;
            case "技能":
                Heading($"剩余技能点   {P.Skp}     /    每次升级随机获得 1 至 5 点，每十级再加 5 点");
                string[] effects={".025 竿长","+90 线长","+0.192 速度","+50 韧性","+0.6% 效率","力量及拆解","+1 钩","+1 自动机"};
                for(int j=0;j<8;j++)
                {
                    int i=j;
                    var row=Row(Book.Skills[i],$"{P.Up[i]} / {Sea.Limit(i)}      {effects[i]}     含假饵 {Sea.Skill(P,i)}");
                    Btn(row,"提升",()=>Do("upgrade",i),"accent");
                }
                Explanation($"已钓 {P.TCatch} 件     累计收入 {P.TEarn}     购买 {P.TBuy} 次     制作 {P.TCraft} 次");
                foreach(var b in P.Buffs) Explanation(Book.Label(b.Key)+"  生效中");
                break;
            case "委托":
                var daily=Row("每日签到",$"在线 {P.Seconds/60} / 60 分钟     连续 {P.Streak} 天     额度 {P.Quota}");
                Btn(daily,"领取",()=>Do("daily"),"accent");
                Heading($"委托商人   /   码头北侧    距离 {Sea.MerchantDistance(H.Local)*.01905f:0.0} m");
                Explanation("接取或交付时，请走到商人身边。从出生区向前走到平台中心，再向左找金色叹号。");
                foreach(var q in Book.Data.Quests.Values.OrderBy(q=>q.Pre.Count))
                {
                    var progress=string.Join("  ",q.Goals.Select(g=>g.T=="Cond"?"达到等级 "+g.N:"交付 "+Book.Label(g.Itm)+" ×"+g.N));
                    var row=Row(q.Name,progress+"    "+(q.Pre.Count>0?"前置   "+Book.Data.Quests[q.Pre[0]].Name:""));
                    if(P.Completed.Contains(q.Id)) Text(row,"已完成","soft");
                    else Btn(row,P.Active.Contains(q.Id)?"交付":"接取",()=>Do("quest",key:q.Id),"accent");
                    Explanation(q.Description+"   奖励  "+q.Money+" 渔币  "+q.Exp+" 经验   "+MaterialNames(q.Rewards));
                }
                break;
            case "图鉴": Journal();break;
            case "渔友": Friends();break;
            default:
                content.AddClass("help");
                Heading("初来 GM_WATER");
                Explanation("空钩也能钓到鱼。站在栈桥尽头，听到铃声后按住右键收线。");
                Explanation("大鱼冲刺前会预警。松开右键，张力高时短按左键放线。等冲刺结束再收，鱼力竭后可加速。多钩优先显示正在冲刺或受力最大的钩。");
                Explanation("WASD 移动，Shift 跑步。空格跳跃，Ctrl 蹲下。水中空格上浮，Ctrl 下潜，朝岸游可爬上码头。");
                Explanation("下压视角近抛，抬高竿尖远抛。绿圈可落水，红圈表示落点受阻。R 取消蓄力。");
                Explanation("左键放线，右键收线，松开停线。R 收竿会放弃渔获，飞鸟来袭时按 R 击退。");
                if(H.CanPractice)
                {
                    var practiceRow=Row("单人练习","仅下一竿，不耗饵，无奖励");
                    Btn(practiceRow,"黄金鱼",()=>H.Practice(1),"accent");
                    Btn(practiceRow,"鱼龙",()=>H.Practice(2));
                    Btn(practiceRow,"六钩",()=>H.Practice(3));
                }
                Btn(Row("蓄力和收放线",P.FastReel?"默认快速，Shift 减速":"默认正常，Shift 加速"),P.FastReel?"改为默认正常":"改为默认快速",()=>Do("fastreel"));
                Explanation("生物出水后会活动。靠近按 E 拾取，空竿时右键攻击。设施页可复活倒地生物或回收物品。");
                Explanation("在设施页管理炉灶、投入燃料和食材。熟度 100% 时取出，过火会贬值。站在钓鱼椅上可获得加成。");
                Explanation("背包满时会自动转入临时仓。临时仓物品满 36 小时后自动出售，可在仓库领取收益。");
                Explanation("背包中打开初级鱼饵盒，装备鱼饵。商店有免费鱼饵。饱食低于 50 会影响收线，低于 25 会影响效率。");
                Explanation("制作页使用背包里的蓝图，合成会扣除耐久。面向海面布置自动机，再到设施页管理鱼饵。");
                Explanation("使用市场前先在顶部输入价格，留空时以物品价值上架。每次上架都需要支付手续费。");
                Explanation("如需回到岸上，可游回栈桥。氧气耗尽时会自动返回码头。");
                break;
        }
        var foot=Box(card,"foot");
        idleFooter=H.Tab switch
        {
            "背包"=>"点击物品查看详情     ·     拖动交换位置     ·     活物出现在身前",
            "图鉴"=>"点击模型预览后可用左键切换外观，右键返回",
            "商店"=>"购买后前往背包装备     ·     空钩和免费饵也能钓到鱼",
            _=>"海风码头    /    GM_WATER"
        };
        footer=Text(foot,H.NoticeUntil>Time.Now?H.Notice:idleFooter,"soft");
    }
    void Crafts()
    {
        Heading("蓝图与工作台    /    材料从背包中消耗");
        foreach(var pair in P.Bag.Select((x,i)=>(item:x,index:i)).Concat(P.Devices.Select(d=>(item:d.Item,index:-d.Id))))
        {
            var def=Book.Get(pair.item);
            if(def.Crafts.Count==0) continue;
            Heading(def.Name+"   "+Book.Detail(pair.item));
            for(int j=0;j<def.Crafts.Count;j++)
            {
                int n=j;var parts=def.Crafts[n].Split('&');
                var row=ItemRow(parts.Last());
                var required=Box(row,"materials");
                foreach(var g in parts.SkipLast(1).GroupBy(x=>x))
                {
                    int count=P.Bag.Where((s,i)=>i!=pair.index && Book.Id(s)==Book.Id(g.Key)).Count();
                    var req=Box(required,"need");
                    Icon(req,g.Key,"smallIcon");
                    Text(req,$"{Book.Label(g.Key)} {count}/{g.Count()}",count>=g.Count()?"enough":"lacking");
                }
                bool ready=Sea.Materials(P.Bag,parts.SkipLast(1),pair.index,out _);
                if(ready)Btn(row,"制作",()=>Do("craft",pair.index,n),"accent");else Text(row,"缺材料","muted");
            }
        }
    }
    void Kitchen()
    {
        Heading("炒锅    /    选取 1 至 4 种食材，再添加调料");
        ingredients.RemoveWhere(i=>i>=P.Bag.Count);
        var row=Row("已选 "+ingredients.Count,MaterialNames(ingredients.Select(i=>Book.Id(P.Bag[i]))));
        Btn(row,"出锅",()=>Do("cook",key:string.Join(",",ingredients)),"accent");
        foreach(var i in Enumerable.Range(0,P.Bag.Count))
        {
            var d=Book.Get(P.Bag[i]);
            if(d.Type!="Food" && !Book.Spices.Contains(d.Id)) continue;
            Btn(ItemRow(d.Id,d.Hint),ingredients.Contains(i)?"移除":"添加",()=>{if(!ingredients.Remove(i)) ingredients.Add(i);Refresh();});
        }
        Heading("固定菜谱");
        foreach(var r in Book.Data.Wok.Where(x=>x.Exact.Count>0))
            ItemRow(r.Result,string.Join("   ",r.Exact.Select(x=>Book.Label(x.Key)+" ×"+x.Value)));
    }
    static string CookStatus(string item)
    {
        double t=Book.Meter(item);
        return (t<0?$"过火 {-t:P0}":$"熟度 {t:P0}")+"    "+Book.Value(item)+" 渔币";
    }
    string Readout(Device d)
    {
        var sight=H.Snapshot.Objects.FirstOrDefault(v=>v.Id==d.Id);
        string dist=$"{Sea.Distance((WorldItem)sight??d,H.Local)*.01905f:0.0} m    ";
        if(d.Brain!=null)return dist+d.Brain.Action+"   生命 "+(sight?.Hp??d.Brain.Hp);
        if(d.Motion!=null)return dist+"飞行中";
        if(d.Loose)return dist+"地面物品";
        if(d.Item=="it_tesla")return dist+$"电量 {d.Power} / 15";
        if(Sea.Heater(d.Item))
        {
            double t=d.Contents.Count==0?0:Book.Meter(d.Contents[0]);
            return dist+(d.Fuel>0 || d.Item=="it_campfire"?$"燃料 {d.Fuel:0}s   ":"")+$"火力 {d.Power}   "+(t<0?$"过火 {-t:P0}":$"熟度 {t:P0}");
        }
        return dist+(d.Cool>0?$"{d.Cool:0.0} 秒":$"内有 {d.Contents.Count} 件    鱼饵 {d.Baits.Count}");
    }
    void Devices()
    {
        Heading("已布置的设施    /    在背包选择布置，回收时归还所有内容");
        foreach(var d in P.Devices)
        {
            var row=ItemRow(d.Item);
            readouts[d.Id]=Text(row,Readout(d),"desc");
            if(d.Motion!=null)continue;
            if(d.Brain?.Hp>0)Btn(row,"攻击",()=>Do("hit",d.Id));
            else if(d.Brain!=null && Book.Meter(d.Item)==0)Btn(row,"复活",()=>Do("revive",d.Id));
            else if(d.Loose && Sea.Breakable(Book.Get(d.Item)))Btn(row,"敲击",()=>Do("hit",d.Id));
            var cmd=Sea.Command(d.Item);
            if(!d.Loose && cmd!="")Btn(row,cmd,()=>Do("activate",d.Id),"accent");
            if(!d.Loose)Btn(row,"管理",()=>{device=d.Id;Refresh();},"accent");
            if(!d.Loose)Btn(row,d.Enabled?"暂停":"启动",()=>Do("toggle",d.Id));
            if(!Sea.IsGuarded(d) && !Sea.Busy(d))Btn(row,"回收",()=>Do("recall",d.Id));
            if(device!=d.Id) continue;
            var def=Book.Get(d.Item);
            Explanation(def.Hint);
            if(def.Crafts.Count>0)Btn(Row("制作台"),"查看配方",()=>Go("制作"));
            if(d.Item=="it_wok")Btn(Row("炒锅"),"前往厨房",()=>Go("厨房"));
            if(d.Item is "it_atm" or "it_miner" or "it_server")
            {
                var earning=Row("已积累",d.Balance+(d.Item=="it_server"?" 经验":" 渔币"));
                if(d.Item=="it_atm")Btn(earning,"存 100",()=>Do("deposit",d.Id));
                Btn(earning,d.Item=="it_atm"?"取 100":"领取",()=>Do("collect",d.Id));
            }
            foreach(var pair in def.Stock)
                Btn(ItemRow(pair.Key,$"Lv. {pair.Value[1]}    {pair.Value[0]} 渔币"),"购买",()=>Do("vendor",d.Id,key:pair.Key));
            if(def.SType!=1 && !Sea.ProcessInput(d) && d.Item!="it_plate")continue;
            foreach(int i in Enumerable.Range(0,d.Contents.Count))
            {
                var slot=ItemRow(d.Contents[i]);
                if(Sea.Heater(d.Item))burnerLabels[i]=Text(slot,CookStatus(d.Contents[i]),"desc");
                else Text(slot,Book.Detail(d.Contents[i]),"desc");
                Btn(slot,"取出",()=>Do("take",d.Id,i));
            }
            foreach(int i in Enumerable.Range(0,P.Bag.Count))
                Btn(ItemRow(P.Bag[i],Book.Detail(P.Bag[i])),"放入",()=>Do("put",d.Id,i));
        }
    }
    void Vault()
    {
        Btn(Row("临时仓",P.Pending+" 渔币待领取"),"收款",()=>Do("income"),"accent");
        foreach(int i in Enumerable.Range(0,P.Temp.Count))
            Btn(ItemRow(P.Temp[i].Item,Book.Detail(P.Temp[i].Item)),"领取",()=>Do("claim",i));
        Btn(Row($"仓库   {P.Vault.Count}/{Sea.Capacity(P)}","从背包页存入物品"),"扩容",()=>Do("expand"));
        Explanation(P.StorageUp==0?"Lv.25   图鉴 10%   50000 币   小木储藏箱 ×1   砖块 ×8":P.StorageUp==1?"Lv.40   图鉴 25%   100000 币   小铁储藏箱 ×2   钨锭 ×1   钢锭 ×4":"已完成所有扩容");
        foreach(int i in Enumerable.Range(0,P.Vault.Count))
            Btn(ItemRow(P.Vault[i],Book.Detail(P.Vault[i])),"取出",()=>Do("withdraw",i));
    }
    void Market()
    {
        Heading("渔市    /    7 天后自动撤单，货款在仓库领取");
        foreach(var sale in H.State.Sales.OrderBy(x=>x.Price))
            Btn(ItemRow(sale.Item,Book.Detail(sale.Item)+"     "+sale.Price+" 币"),sale.Owner==H.State.Id?"撤单":"购买",()=>Do("trade",sale.Id),"accent");
        var field=Entry(Row("上架价格"),price,"留空使用原价");
        Btn(field.Parent,"计算手续费",()=>{price=field.Text;Refresh();});
        foreach(int i in Enumerable.Range(0,P.Bag.Count))
        {
            string item=P.Bag[i];int v=Book.Value(item);
            if(v<1) continue;
            int cost=int.TryParse(price,out var custom)?Math.Clamp(custom,1,1000000):v;
            Btn(ItemRow(item,$"标价 {cost}     手续费 {Sea.Fee(item,cost)}"),"上架",()=>{if(price!=field.Text){price=field.Text;Refresh();}else Do("list",i,cost);});
        }
    }
    void Friends()
    {
        Heading("码头留言");
        foreach(var line in H.State.Chat) Explanation(line);
        var row=Row("发送消息");var field=Entry(row,chat,"与在线渔友聊天");
        Btn(row,"发送",()=>{Do("chat",key:field.Text);chat="";},"accent");
        if(P.Bag.Contains("it_drift"))
        {
            var bottle=Row("漂流瓶");
            var letter=Entry(bottle,"","写给下一位钓鱼人");
            Btn(bottle,"寄出",()=>Do("write",P.Bag.IndexOf("it_drift"),key:letter.Text));
            Btn(bottle,"打捞",()=>Do("read"));
        }
        Heading("等级排行    /    渔友与赠送");
        foreach(var rank in H.State.Ranks)
        {
            var line=Row(rank.Name,$"Lv. {rank.Level}     {rank.Catches} 件     {rank.Earned} 币");
            if(rank.Id==H.State.Id) continue;
            bool friend=P.Friends.Contains(rank.Id);
            Btn(line,friend?"移除":"加好友",()=>Do("friend",key:rank.Id));
            if(friend)Btn(line,"赠送",()=>{target=rank.Id;Refresh();});
            if(friend && target==rank.Id)
                foreach(int i in Enumerable.Range(0,P.Bag.Count)) Btn(ItemRow(P.Bag[i]),"赠送给 "+rank.Name,()=>Do("gift",i,key:target));
        }
    }
}

