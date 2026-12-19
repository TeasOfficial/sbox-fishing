namespace Fishing;

public sealed partial class Sea
{
    public static bool Materials(List<string> bag,IEnumerable<string> needs,int except,out List<int> slots)
    {
        slots=new();
        foreach(string id in needs)
        {
            int k=-1;
            for(int i=0;i<bag.Count;i++)
                if(i!=except && Book.Id(bag[i])==id && !slots.Contains(i)){ k=i; break; }
            if(k<0) return false;
            slots.Add(k);
        }
        return true;
    }
    static void Remove(List<string> bag,IEnumerable<int> indices)
    {
        foreach(int i in indices.OrderByDescending(i=>i)) bag.RemoveAt(i);
    }
    string Craft(Profile p,int index,int recipe)
    {
        var d=index>=0?Book.Get(p.Bag.ElementAtOrDefault(index)):Book.Get(p.Devices.FirstOrDefault(x=>x.Id==-index)?.Item);
        if(d==null || recipe<0 || recipe>=d.Crafts.Count) return "配方不可用";
        var parts=d.Crafts[recipe].Split('&');
        if(!Materials(p.Bag,parts.SkipLast(1),index,out var indices)) return "背包材料不足";
        var result=Make(parts.Last());
        if(d.Type=="Recipe")
        {
            int left=Book.Count(p.Bag[index])-1;
            if(left<0) return "蓝图已耗尽";
            if(left==0) indices.Add(index); else p.Bag[index]=d.Id+"|"+left;
        }
        Remove(p.Bag,indices);
        Give(p,result);p.TCraft++;
        return "制成  "+Book.Label(result);
    }
    string Kitchen(Profile p,string args)
    {
        if(!p.Devices.Any(x=>x.Item=="it_wok") && !p.Bag.Contains("it_wok")) return "需要炒锅";
        var indices=args.Split(',').Select(x=>int.TryParse(x,out int n)?n:-1).Distinct().ToList();
        if(indices.Count<1 || indices.Count>11 || indices.Any(i=>i<0||i>=p.Bag.Count)) return "请重新选择食材";
        var food=new List<string>();int mask=0;
        foreach(int i in indices)
        {
            var id=Book.Id(p.Bag[i]);
            int bit=Array.IndexOf(Book.Spices,id);
            if(bit>=0 && id!="it_sugar")
            {
                if((mask&(1<<bit))!=0) return "同种调料只能放一份";
                mask|=1<<bit;
            }
            else if(Book.Get(id).Tags.Count>0 || Book.Get(id).Type=="Food" && !id.StartsWith("it_dish")) food.Add(id);
            else return "不能放入炒锅";
        }
        if(food.Count>0 && food.Contains("it_sugar") && !food.Contains("it_bread2")){food.Remove("it_sugar");mask|=2;}
        if(food.Count is <1 or >4) return "每锅需要 1 至 4 份食材";
        var result=Book.Cook(food)+(mask>0?"|s"+mask:"");
        Remove(p.Bag,indices);Give(p,result);p.TCraft++;
        return "出锅  "+Book.Label(result);
    }
    string Use(Profile p,int i,bool smash,Seat seat)
    {
        var s=p.Bag[i];var d=Book.Get(s);
        if(smash)
        {
            if(d.NoSell || d.Loot.Count==0 && d.Id!="it_coconut") return "不能拆解";
            if(d.Id=="it_egg")
            {
                if(Book.Meter(s)!=0 || !Hatch(p,Make(Weighted(d.Loot.Keys,key=>d.Loot[key])),seat))return "只能孵化未烤制的蛋，请留出布置位";
                p.Bag.RemoveAt(i);return "蛋裂开了，一只鸟飞了出来";
            }
            p.Bag.RemoveAt(i);
            if(d.Id=="it_coconut"){Give(p,"it_coconut_half");Give(p,"it_coconut_half");return "获得两半椰子";}
            int n=rng.Next(d.Rolls,d.MaxRolls+1);
            for(int k=0;k<n;k++) Give(p,Make(Weighted(d.Loot.Keys,key=>d.Loot[key])));
            if(d.Money>0)
            {
                p.Money+=d.Money;p.TEarn+=d.Money;
                Experience(p,d.Exp);
            }
            return $"已打开 {d.Name}  ·  获得 {n} 件";
        }
        if(d.Type=="Struct" || CanPlace(d.Id) || FieldTool(d.Id)) return Place(p,i,seat);
        if(d.Id=="it_ammo")
        {
            if(p.Ammo>1800)return "备弹已满";
            p.Ammo+=200;p.Bag.RemoveAt(i);return $"备弹 {p.Ammo}";
        }
        if(Weapons.ContainsKey(d.Id)) return Fire(p,i,seat);
        if(d.Id=="it_present")
        {
            int coins=rng.Next(10)==0?rng.Next(1000,2501):rng.Next(1,1001);
            p.Money+=coins;p.TEarn+=coins;p.Bag.RemoveAt(i);
            return $"礼物   +{coins} 渔币";
        }
        if(d.Id=="it_slot")
        {
            if(p.Money<1000)return "需要 1000 渔币";
            int a=rng.Next(10),b=rng.Next(10),c=rng.Next(10);
            int win=a==b && a==c?50000:a==b || b==c?5000:0;
            p.Money+=win-1000;
            return $"{a}  {b}  {c}    净收入 {win-1000} 渔币";
        }
        if(d.Id=="it_exps")
        {
            p.Bag.RemoveAt(i);
            int papers=rng.Next(3,6);
            for(int j=0;j<papers;j++)Give(p,"it_expr");
            return $"获得 {papers} 份报纸";
        }
        if(d.Id is "it_health" or "it_armor" or "it_refill" or "it_chealth" or "it_carmor" or "it_csuper" or "it_meat" or "it_pumpki")
        {
            int hp=seat.Health,armor=seat.Armor;
            int cost=d.Id switch{"it_chealth"=>200,"it_carmor"=>100,"it_csuper"=>150,_=>0};
            if(cost>p.Money)return $"需要 {cost} 渔币";
            if(d.Id=="it_csuper" && hp>=100 && armor>=100)return "无需恢复";
            if(d.Id is "it_health" or "it_chealth" or "it_refill" or "it_csuper") seat.Health=100;
            if(d.Id is "it_armor" or "it_carmor" or "it_refill" or "it_csuper") seat.Armor=Math.Max(seat.Armor,d.Id=="it_csuper"?200:100);
            if(d.Id is "it_meat" or "it_pumpki")
            {
                double cooked=Book.Meter(s);
                if(cooked>=0)seat.Health=Math.Min(100,seat.Health+(int)Math.Ceiling(d.Id=="it_meat"?20*(1+9*cooked):10*(1+cooked)));
            }
            if(seat.Health==hp && seat.Armor==armor)return "无需恢复";
            p.Money-=cost;
            if(d.Id is not ("it_chealth" or "it_carmor" or "it_csuper"))p.Bag.RemoveAt(i);
            return $"生命 {seat.Health}   护甲 {seat.Armor}";
        }
        if(d.Type=="Bait" || d.Type=="Lure")
        {
            if(p.Level<d.Level) return $"需要 {d.Level} 级";
            string old=d.Type=="Bait"?p.Bait:p.Lure;
            if(d.Type=="Bait") p.Bait=s; else p.Lure=s;
            p.Bag.RemoveAt(i);
            if(old!="") Give(p,old);
            return "装备  "+d.Name;
        }
        if(d.Type=="Food")
        {
            EatEffect(seat,s);
            int mask=Book.Season(s);
            p.Hunger=Math.Clamp(p.Hunger+d.Hunger+((mask&1)!=0?20:0)+(Book.Count(s)>=100?5:0),0,100);
            for(int k=1;k<Book.Spices.Length;k++) if((mask&(1<<k))!=0)
                p.Buffs[Book.Spices[k]]=Now+Book.Get(Book.Spices[k]).Duration;
        }
        else if(d.Id.StartsWith("it_exp")) Experience(p,d.Id=="it_exp4"?Need(p):d.Amount>0?d.Amount:rng.Next(5,26));
        else if(d.Loot.Count>0 || d.Id=="it_coconut") return Use(p,i,true,seat);
        else return d.Crafts.Count>0?"在制作页选择配方":"可用于制作、出售或存放";
        p.Bag.RemoveAt(i);
        return "已使用  "+d.Name;
    }
    public static bool CanPlace(string id)=>id.StartsWith("it_stove") || id is "it_campfire" or "it_microwave" or "it_phone" or "it_fishfeed" or "it_nobird" or "it_nobird2" or "it_antibird" or "it_runefire" or "it_runeice" or "it_rainstone" or "it_atm" or "it_tesla" or "it_miner" or "it_server" or "it_grinder" or "it_cactus" or "it_radio" or "it_pradio";
    public int Strength(Profile p)
    {
        int k=p.Hunger<50?0:Skill(p,5);
        return 10+2*k+20*(k/10)+(Buff(p,"it_chili")?20:0);
    }
    public void Contact(Seat s)
    {
        foreach(var d in Nearby(s.X,s.Y,29))
        {
            if(Math.Abs(d.Z-s.Z)>48 || d.Item is not ("it_grinder" or "it_cactus" or "it_campfire" or "it_runefire" or "it_nukewaste") || d.Item=="it_campfire" && d.Fuel<=0) continue;
            int damage=d.Item=="it_grinder"?20:d.Item=="it_nukewaste"?1:5;
            Hurt(s,damage);
            if(s.Returned)return;
        }
    }
    public static bool CanUse(string id)=>id.StartsWith("it_exp") || id is "it_health" or "it_armor" or "it_refill" or "it_chealth" or "it_carmor" or "it_csuper" or "it_meat" or "it_pumpki" or "it_slot" or "it_present";
    public static bool InRange(WorldItem d,float x,float y,float reach)=>d.Enabled && (d.X-x)*(d.X-x)+(d.Y-y)*(d.Y-y)<=reach*reach;
    public IEnumerable<Device> Nearby(float x,float y,float reach)=>ActiveProfiles().SelectMany(p=>p.Devices).Where(d=>!d.Loose && InRange(d,x,y,reach));
    public IEnumerable<Profile> ActiveProfiles()=>Save.Players.Values.Where(p=>Now-p.Last<=4);
    string Place(Profile p,int i,Seat seat,bool loose=false)
    {
        string item=p.Bag[i];
        if(p.Devices.Count>=32 || item=="it_auto" && p.Devices.Count(x=>x.Item==item)>=1+Skill(p,7)) return "已达布置上限";
        float a=seat.Yaw*MathF.PI/180;
        var d=new Device{Id=Save.NextId++,Item=item,X=seat.X+MathF.Cos(a)*78,Y=seat.Y+MathF.Sin(a)*78,Due=Now+1};
        bool pier=Pier(d.X,d.Y);
        if((item is "it_auto" or "it_cage" or "it_fishfeed") && pier && !loose) return "请面朝水面布置";
        if(!pier && !WaterMap.Ocean(d.X,d.Y)) return "请在水域边界内布置";
        if(loose && !pier && Book.Get(item).KillInWater)
        {
            p.Bag.RemoveAt(i);return "物品落入海中消失了";
        }
        d.Z=pier?WaterMap.Deck:0;
        d.Loose=loose;
        if(loose)d.Toughness=Durability(Book.Id(item));
        if(loose && Wildlife.Kinds.ContainsKey(Book.Id(item)))d.Brain=new Mind{Action="倒下"};
        if(!loose)Prepare(d,seat);
        if(!loose && item=="it_cage")d.Z=-FloorAt(d.X,d.Y);
        if(!loose && item=="it_fishfeed") d.Due=Now+rng.Next(20,61);
        if(!loose && item=="it_rainstone") d.Z=115;
        if(!loose && item=="it_server") d.Due=Now+20;
        if(!loose && item=="it_miner") d.Due=Now+2;
        p.Devices.Add(d);p.Bag.RemoveAt(i);
        return "已布置  "+Book.Label(item);
    }
    void RunDevices(Profile p)
    {
        p.Devices.RemoveAll(d=>!d.Loose && d.Item=="it_fishfeed" && d.Due<=Now);
        foreach(var d in p.Devices)
        {
            if(d.Loose || !d.Enabled || d.Due>Now) continue;
            if(d.Item=="it_miner"){d.Balance=Math.Min(10000,d.Balance+1);d.Due=Now+2;}
            if(d.Item=="it_server"){d.Balance=Math.Min(500,d.Balance+1);d.Due=Now+20;}
            if(d.Item=="it_atm"){d.Balance+=Math.Min(10000,d.Balance/100);d.Due=Now+60;}
            if(d.Item is "it_auto" or "it_cage")
            {
                bool cage=d.Item=="it_cage";
                if(cage && d.Baits.Count==0)continue;
                int limit=cage?6-d.Baits.Count:20;
                if(d.Contents.Count>=limit) continue;
                d.Due=Now+1;
                for(int k=0;k<(cage?10:5) && d.Contents.Count<limit;k++)
                {
                    string bait=d.Baits.FirstOrDefault()??"";
                    if(cage && bait=="") break;
                    var bite=Roll(p,bait,cage?rng.Next(11):10,false,true);
                    if(bite==null || bite.Item=="it_auto" || cage && (Book.Get(bite.Item).Type!="Creature" || !Book.Get(bite.Item).Carryable)) continue;
                    d.Contents.Add(Make(bite.Item));
                    if(bait!="")
                    {
                        var next=Consume(bait);
                        if(next=="") d.Baits.RemoveAt(0);else d.Baits[0]=next;
                    }
                }
            }
        }
    }
    string Facility(Profile p,string op,int id,int slot,Seat seat)
    {
        var d=p.Devices.FirstOrDefault(x=>x.Id==id);
        if(d==null) return "设施不存在";
        if(d.Motion!=null)return "物品飞行中";
        var def=Book.Get(d.Item);
        if(op=="revive")return Restore(p,d,seat);
        if(op=="hit" && d.Brain!=null)
        {
            if(!Reach(d,seat) || seat.Swing>0)return "请靠近目标并稍后再试";
            seat.Swing=.4f;
            return Strike(p,d,Strength(p));
        }
        if(op=="activate" && !d.Loose)return Activate(p,d,seat);
        if(Busy(d) && op is "toggle" or "recall" or "put" or "take")return "正在运转，暂时无法操作";
        if(op=="recall")
        {
            if(IsGuarded(d))return "请先击败它";
            if(d.Item=="it_fishfeed" && !d.Loose)return "鱼食已投放";
            if(d.Balance>0)
            {
                if(d.Item=="it_server") Experience(p,(int)d.Balance);
                else p.Money+=d.Balance;
            }
            foreach(var s in d.Contents.Concat(d.Baits)) Give(p,s);
            Give(p,d.Item);p.Devices.Remove(d);
            return "已回收，背包放不下的物品已转入临时仓";
        }
        if(d.Loose && op=="hit" && Breakable(def))
        {
            if(!Reach(d,seat))return "请靠近物品";
            d.Damage+=Strength(p);
            int hp=d.Toughness>0?d.Toughness:def.HitPoints;
            if(d.Damage<hp)return $"剩余耐久 {hp-d.Damage}";
            p.Devices.Remove(d);
            if(def.Id=="it_gnome")
            {
                Hatch(p,"cr_gnome|"+(rng.Next(3) switch{0=>"0.8",1=>"0.9",_=>"1.0"})+"|0",seat);
                return "侏儒活过来了";
            }
            if(def.Id=="it_monitor"){Area(p,d,10,120);return "显示器破裂";}
            if(def.Id=="it_soda"){Area(p,d,5,72);return "汽水喷涌而出";}
            if(def.Id=="it_egg" && Book.Meter(d.Item)!=0)return "熟蛋破碎";
            p.Bag.Add(d.Item);
            return Use(p,p.Bag.Count-1,true,seat);
        }
        if(d.Loose)return "请拾取地面物品";
        if(op=="deposit" && d.Item=="it_atm")
        {
            long amount=Math.Min(p.Money,100);
            if(amount<1)return "渔币不足";
            p.Money-=amount;d.Balance+=amount;d.Due=Now+60;
            return $"存入 {amount} 渔币";
        }
        if(op=="collect" && d.Balance>0)
        {
            long amount=d.Item=="it_atm"?Math.Min(100,d.Balance):d.Balance;
            if(d.Item=="it_server") Experience(p,(int)amount);
            else {p.Money+=amount;if(d.Item=="it_miner")p.TEarn+=amount;}
            d.Balance-=amount;
            return $"已领取 {amount}"+(d.Item=="it_server"?" 经验":" 渔币");
        }
        if(op=="toggle")
        {
            d.Enabled=!d.Enabled;
            if(d.Enabled && Timed(d.Item) && d.Fuel<=0 && d.Item!="it_campfire")Prepare(d,seat);
            return d.Enabled?"已开启":"已暂停";
        }
        if(op=="take" && slot>=0 && slot<d.Contents.Count)
        {
            Give(p,d.Contents[slot]);d.Contents.RemoveAt(slot);return "已取出";
        }
        if(op=="put" && slot>=0 && slot<p.Bag.Count)
        {
            var s=p.Bag[slot];
            if(ProcessInput(d))return Insert(p,d,slot,seat);
            if(d.Item is "it_auto" or "it_cage")
            {
                if(d.Baits.Count>=3 || Book.Get(s).Type!="Bait") return "最多放入三个鱼饵";
                d.Baits.Add(s);
            }
            else if(d.Item=="it_packager")
            {
                if(d.Contents.Count>0)return "压缩机已满";
                if(d.Charged){d.Contents.Add(s);d.Charged=false;}
                else if(s is "it_plastic2" or "it_pcube") d.Charged=true;
                else return "需要高级塑料板或方块充能";
            }
            else if((def.SType==1 || d.Item=="it_plate") && d.Contents.Count<def.Amount) d.Contents.Add(s);
            else return "无法放入";
            p.Bag.RemoveAt(slot);
            return "已放入";
        }
        return "请刷新设施";
    }
    public static float MerchantDistance(Seat seat)=>MathF.Sqrt((seat.X-WaterMap.MerchantX)*(seat.X-WaterMap.MerchantX)+(seat.Y-WaterMap.MerchantY)*(seat.Y-WaterMap.MerchantY));
    string QuestAction(Profile p,string id,Seat seat)
    {
        if(!Book.Data.Quests.TryGetValue(id,out var q)) return "找不到委托";
        if(q.Npc!="" && (q.Npc!="test1" || MerchantDistance(seat)>155))return "请靠近码头北侧叹号下的商人";
        if(!p.Active.Contains(id))
        {
            if(p.Completed.Contains(id) && q.Repeat==0) return "已完成";
            if(p.Level<q.Level || !q.Pre.All(p.Completed.Contains)) return "需要先完成前置委托或提升等级";
            p.Active.Add(id);return "已接取  "+q.Name;
        }
        var needs=new List<string>();
        foreach(var g in q.Goals)
        {
            if(g.T=="Hand") needs.AddRange(Enumerable.Repeat(g.Itm,g.N));
            else if(g.T=="Catch" && p.Progress.GetValueOrDefault(id+g.Itm)>=g.N) continue;
            else if(g.T=="Cond" && g.Key=="Level" && p.Level>=g.N) continue;
            else return "未达到委托条件";
        }
        if(!Materials(p.Bag,needs,-1,out var indices)) return "缺少委托物品";
        Remove(p.Bag,indices);
        p.Active.Remove(id);p.TQuest++;if(!p.Completed.Contains(id))p.Completed.Add(id);
        p.Money+=q.Money;p.TEarn+=q.Money;Experience(p,q.Exp);
        foreach(var prize in q.Rewards) Give(p,Make(prize));
        return "完成  "+q.Name;
    }
    string Expand(Profile p)
    {
        bool first=p.StorageUp==0;
        int money=first?50000:100000;
        if(p.StorageUp>=2) return "当前版本已满级";
        if(p.Level<(first?25:40) || p.Journal.Count<Book.Data.Items.Count*(first?.10:.25) || p.Money<money) return "等级、图鉴或渔币不足";
        var parts=first?Enumerable.Repeat("it_brick",8).Append("it_storage1"):Enumerable.Repeat("it_steelbar",4).Concat(new[]{"it_storage3","it_storage3","it_tungstenbar"});
        if(!Materials(p.Bag,parts,-1,out var indices)) return "升级材料不足";
        Remove(p.Bag,indices);
        p.Money-=money;p.StorageUp++;
        return "仓库增加 70 格";
    }
}
