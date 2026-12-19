using Sandbox.UI;
namespace Fishing;

public sealed partial class HarborHud
{
    static readonly string[] tiers={"","普通","精良","稀有","史诗","传说","炫彩"};
    static string TypeName(Def d)=>d.Type switch
    {
        "Bait"=>"鱼饵","Lure"=>"假饵","Creature"=>"生物","Recipe"=>"蓝图",
        "Struct"=>"设施","Food"=>"食物",_=>"物品"
    };
    static void Icon(Panel parent,string item,string style="icon")
    {
        var def=Book.Get(item);
        if(def==null)return;
        var image=new Sandbox.UI.Image();
        image.AddClass(style);
        parent.AddChild(image);
        image.SetTexture("/ui/fishing/"+def.Id+".png");
    }
    Panel ItemRow(string item,string note="")
    {
        var line=Row();
        Icon(line,item,"rowIcon");
        Text(line,Book.Label(item));
        if(note!="")Text(line,note,"desc");
        return line;
    }
    static void Tier(Panel parent,Def d)
    {
        var label=Text(parent,tiers[d.Rarity],"tier");
        label.AddClass("rank"+d.Rarity);
    }
    static string Notes(Def d)
    {
        string hint=d.Hint.Replace("\\n"," ").Trim();
        if(d.Id=="it_chair5")hint+="   ·   当前使用同类替代模型";
        if(d.Id=="it_bait1")return "打开可得到三份随机鱼饵。选中鱼饵后点击装备，不同的鱼饵会吸引不同的东西。";
        return hint;
    }
    void Inspect(Def d)
    {
        H.Variant=0;H.Inspect=d.Id;H.Menu=false;
    }
    void Gear(Panel parent,string title,string item,string op)
    {
        var tile=Box(parent,"rig");
        if(item!="")Icon(tile,item,"rowIcon");
        var name=Box(tile,"column");
        Text(name,title,"muted");
        Text(name,item==""?"未装备":Book.Label(item),"tileName");
        if(item!="")Btn(tile,"卸下",()=>Do(op));
        else Btn(tile,"选购",()=>{shopMode=op=="bait"?1:2;Go("商店");});
    }
    void EndDrag()
    {
        int from=dragFrom,to=hoverSlot;
        dragFrom=-1;
        if(from<0 || from>=P.Bag.Count || !H.Menu || H.Tab!="背包")return;
        if(from<slots.Count)slots[from].SetClass("drag",false);
        if(to<0 || to>=20)return;
        // The save format stores a packed list. Dropping on any empty slot sends the item to the end.
        to=Math.Min(to,P.Bag.Count-1);
        confirm="";chosen=to;
        if(from!=to)Do("swap",from,to);
        Refresh();
    }
    void Slot(Panel parent,int i)
    {
        var slot=Box(parent,"slot");slots.Add(slot);
        slot.AddEventListener("onmouseover",()=>{hoverSlot=i;});
        slot.AddEventListener("onmouseout",()=>{if(hoverSlot==i)hoverSlot=-1;});
        Text(slot,(i+1).ToString("00"),"slotIndex");
        if(i>=P.Bag.Count){slot.AddClass("empty");return;}
        var d=Book.Get(P.Bag[i]);
        Icon(slot,d.Id);
        var name=Text(slot,d.Name,"slotName");
        name.AddClass("rank"+d.Rarity);
        slot.SetClass("current",chosen==i);
        slot.AddEventListener("onmousedown",()=>{hoverSlot=dragFrom=i;slot.SetClass("drag",true);});
        slot.AddEventListener("onclick",()=>{if(dragFrom<0 && chosen!=i){chosen=i;confirm="";Refresh();}});
    }
    void Bag()
    {
        chosen=Math.Clamp(chosen,0,Math.Max(0,P.Bag.Count-1));
        var split=Box(content,"split");
        var main=Box(split,"main");
        var equipment=Box(main,"equipment");
        Gear(equipment,"鱼饵",P.Bait,"bait");Gear(equipment,"假饵",P.Lure,"lure");
        var header=Box(main,"between");
        Text(header,"随身物品","head");
        Text(header,$"{20-P.Bag.Count} 个空位","muted");
        var grid=Box(main,"grid");
        for(int n=0;n<20;n++)Slot(grid,n);
        var detail=Box(split,"detail");
        if(P.Bag.Count==0)
        {
            Text(detail,"背包空空","feature");
            Text(detail,"在商店领取免费鱼饵，或直接到海边空钩抛竿。","copy");
            Btn(detail,"前往商店",()=>Go("商店"),"accent");
            return;
        }
        int i=chosen;
        var item=P.Bag[i];var d=Book.Get(item);
        var spec=Box(detail,"between");
        Tier(spec,d);Text(spec,TypeName(d),"meta");
        var visual=Box(detail,"visual");
        Icon(visual,item,"heroIcon");
        Text(detail,d.Name,"feature");
        if(Book.Detail(item)!=Book.Stars[d.Rarity])Text(detail,Book.Detail(item),"meta");
        if(Notes(d)!="")Text(detail,Notes(d),"copy");
        var row=Box(detail,"actions");
        if(d.Crafts.Count>0) Btn(row,"制作",()=>Go("制作"));
        if(d.Type=="Creature" && Book.Meter(item)==0)Btn(row,"放生",()=>Do("release",i),"accent");
        if(d.Id=="it_ammo")Btn(row,"补弹 · "+P.Ammo,()=>Do("use",i),"accent");
        else if(d.Id is "it_chealth" or "it_carmor" or "it_csuper")Btn(row,"补给 · "+(d.Id=="it_chealth"?200:d.Id=="it_carmor"?100:150),()=>Do("use",i),"accent");
        else if(Sea.CanPlace(d.Id) || Sea.FieldTool(d.Id)) Btn(row,"布置",()=>Do("use",i),"accent");
        else if(Sea.Weapons.ContainsKey(d.Id))Btn(row,"攻击最近活物",()=>Do("use",i),"accent");
        else if(d.Type is "Lure" or "Bait" or "Struct" or "Food" || Sea.CanUse(d.Id))
            Btn(row,d.Type switch{"Struct"=>"布置","Food"=>"食用","Lure" or "Bait"=>"装备",_=>d.Id=="it_slot"?"玩 1000":"使用"},()=>Do("use",i),"accent");
        if(d.Id=="it_wish")Btn(row,"去图鉴许愿",()=>Go("图鉴"));
        if(Sea.CanThrow(d.Id))Btn(row,"投掷",()=>Do("toss",i));
        if(d.Loot.Count>0 || d.Id=="it_coconut") Btn(row,"打开",()=>Do("break",i),"accent");
        if(d.Type is not ("Recipe" or "Bait" or "Struct" or "Lure") && !d.CantCook && (d.Type=="Food" || P.Devices.Any(x=>x.Item.StartsWith("it_stove") || x.Item is "it_runefire" or "it_campfire" or "it_microwave")))
            Btn(row,Book.Meter(item)>0?"冷却":"烤制",()=>Do(Book.Meter(item)>0?"cool":"grill",i));
        if(!d.NoSell) Btn(row,d.KillInWater?"放下（遇水消失）":"放下",()=>Ask("drop"));
        Btn(row,"存仓",()=>Do("store",i));
        if(Book.Value(item)>0) Btn(row,$"出售  {Book.Value(item):N0}",()=>Ask("sell"),"trade");
        Btn(row,"查看模型",()=>Inspect(d));
        void Ask(string op){confirm=op+"/"+item;Refresh();}
        foreach(var op in new[]{"sell","drop"})
        {
            if(confirm!=op+"/"+item)continue;
            var warning=Box(detail,"actions");
            Btn(warning,op=="sell"?"确认出售":"确认放下",()=>Do(op,i),"warn");
            Btn(warning,"取消",()=>{confirm="";Refresh();});
        }
    }
    void Shop()
    {
        var options=Box(content,"toolbar");
        var types=new[]{"全部","鱼饵","假饵"};
        foreach(int i in Enumerable.Range(0,types.Length))
            Btn(options,types[i],()=>{shopMode=i;Refresh();},shopMode==i?"accent":"btn");
        Text(options,"购入后请在背包中装备","meta");
        Btn(options,"去背包",()=>Go("背包"));
        var offers=Book.Data.Items.Values.Where(x=>x.Cost>=0 && (shopMode==0 || x.Type==(shopMode==1?"Bait":"Lure")))
            .OrderBy(x=>x.ShopLevel).ThenBy(x=>x.Cost);
        var grid=Box(content,"catalog");
        foreach(var d in offers)
        {
            var tile=Box(grid,"offer");
            var top=Box(tile,"between");Tier(top,d);Text(top,$"Lv. {d.ShopLevel}","meta");
            Icon(tile,d.Id,"shopIcon");
            Text(tile,d.Name,"tileName");Text(tile,Notes(d),"caption");
            bool locked=P.Level<d.ShopLevel;
            if(locked)Text(tile,$"需 Lv. {d.ShopLevel}    ·    {d.Cost:N0} 币","muted");
            else if(P.Money<d.Cost)Text(tile,$"{d.Cost:N0} 币    ·    余额不足","price");
            else Btn(tile,d.Cost==0?"免费领取":$"购买    {d.Cost:N0} 币",()=>Do("buy",key:d.Id),"accent");
        }
    }
    void Journal()
    {
        const int batch=12;
        var tools=Box(content,"toolbar");
        var field=Entry(tools,search,"输入名称或物品 ID");
        Btn(tools,"搜索",()=>{search=field.Text.Trim();page=0;Refresh();},"accent");
        foreach(string type in new[]{"全部","已收集","未收集"})
            Btn(tools,type,()=>{filter=type;page=0;Refresh();},type==filter?"accent":"btn");
        Text(tools,$"图鉴   {P.Journal.Count} / {Book.Data.Items.Count}","price");
        var list=Book.Data.Items.Values.Where(x=>(x.Name.Contains(search)||x.Id.Contains(search,StringComparison.OrdinalIgnoreCase)) &&
            (filter=="全部" || (filter=="已收集")==P.Journal.ContainsKey(x.Id))).ToList();
        page=Math.Clamp(page,0,Math.Max(0,(list.Count-1)/batch));
        var nav=Box(content,"toolbar");
        Text(nav,$"共 {list.Count} 项    ·    第 {page+1} / {Math.Max(1,(list.Count+batch-1)/batch)} 页","meta");
        if(page>0)Btn(nav,"上一页",()=>{page--;Refresh();});
        if((page+1)*batch<list.Count)Btn(nav,"下一页",()=>{page++;Refresh();});
        var grid=Box(content,"catalog");
        foreach(var d in list.Skip(page*batch).Take(batch))
        {
            var tile=Box(grid,"offer");
            var header=Box(tile,"between");Tier(header,d);
            Text(header,"已钓  "+P.Journal.GetValueOrDefault(d.Id),"muted");
            Icon(tile,d.Id,"shopIcon");
            Text(tile,d.Name,"tileName");
            Text(tile,Notes(d),"caption");
            Btn(tile,d.Sources.Count>1?$"查看 {d.Sources.Count} 种外观":"查看模型",()=>Inspect(d));
            if(P.Bag.Contains("it_wish") && !d.Secret && !d.NoSell && d.Id!="it_wish")
                Btn(tile,"消耗许愿水晶球",()=>Do("wish",P.Bag.IndexOf("it_wish"),key:d.Id),"accent");
        }
    }
}
