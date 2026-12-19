namespace Fishing;

public sealed partial class Sea
{
    public string Act(string id,Rod rod,string op,int i=0,int n=0,string key="")
    {
        var p=Save.Players[id];
        if(rod.Pose.Stage!=0 && (op is "use" or "bait" or "lure" or "toss" or "activate" or "hit")) return "请先收竿";
        switch(op)
        {
            case "fastreel":
                p.FastReel=!p.FastReel;
                return p.FastReel?"默认快速收放线，按住 Shift 减速":"默认正常收放线，按住 Shift 加速";
            case "vendor":
                var shop=p.Devices.FirstOrDefault(x=>x.Id==i && x.Enabled && !x.Loose);
                if(shop==null || !Book.Get(shop.Item).Stock.TryGetValue(key,out var offer))return "商品不存在";
                if(p.Level<offer[1] || p.Money<offer[0] || p.Bag.Count>=20)return "等级、渔币或背包空间不足";
                p.Money-=offer[0];p.TBuy++;Give(p,Make(key));
                return "已购入  "+Book.Label(key);
            case "pickup":
                var owner=ActiveProfiles().FirstOrDefault(v=>v.Devices.Any(x=>x.Id==i && x.Loose));
                if(owner==null || owner!=p && !owner.Friends.Contains(id)) return "物品不属于你";
                var loose=owner.Devices.First(x=>x.Id==i);
                if(!Reach(loose,rod.Pose))return "请靠近物品";
                if(IsGuarded(loose))return "先击败它，空竿时右键攻击";
                foreach(var cargo in loose.Contents)Give(owner,cargo);
                owner.Devices.Remove(loose);Give(p,loose.Item);
                return "拾取  "+Book.Label(loose.Item);
            case "read":
                if(Save.Bottles.Count==0 || !p.Bag.Contains("it_drift"))return "没有可读的漂流瓶";
                int bottle=rng.Next(Save.Bottles.Count);
                var letter=Sandbox.Json.Deserialize<List<string>>(Save.Bottles[bottle]);
                Save.Bottles.RemoveAt(bottle);
                return string.Join("   ·   ",letter);
            case "daily":
                if(p.LastClaim==Day || p.Seconds<3600) return "今日已签到或未满一小时";
                p.Streak=p.LastClaim==Day-1?p.Streak+1:1;p.LastClaim=Day;
                p.Quota+=rng.Next(600,1201)+(p.Streak%7==0?5000:0);
                Give(p,"it_bag"+Math.Min(p.Streak,4));
                return $"连续签到 {p.Streak} 天";
            case "quest": return QuestAction(p,key,rod.Pose);
            case "buy":
                var d=Book.Get(key);
                if(d==null || d.Cost<0 || p.Level<d.ShopLevel || p.Money<d.Cost) return "等级或渔币不足";
                if(p.Bag.Count>=20) return "背包已满";
                p.Money-=d.Cost;p.TBuy++;Give(p,Make(d.Id));
                return "已购入  "+d.Name;
            case "upgrade":
                if(i<0 || i>=8 || p.Skp<1 || p.Up[i]>=Limit(i)) return "技能点不足或已满级";
                p.Skp--;p.Up[i]++;return Book.Skills[i]+" +1";
            case "bait": case "lure":
                var old=op=="bait"?p.Bait:p.Lure;
                if(old=="") return "未装备";
                Give(p,old);if(op=="bait")p.Bait="";else p.Lure="";
                return "已卸下";
            case "expand":return Expand(p);
            case "withdraw":
                if(i<0 || i>=p.Vault.Count || p.Bag.Count>=20) return "无法取出";
                Give(p,p.Vault[i]);p.Vault.RemoveAt(i);return "已取出";
            case "claim":
                if(i<0 || i>=p.Temp.Count || p.Bag.Count>=20) return "无法领取";
                Give(p,p.Temp[i].Item);p.Temp.RemoveAt(i);return "已领取";
            case "income":
                p.Money+=p.Pending;p.TEarn+=p.Pending;p.Pending=0;return "收入已结算";
            case "cook":return Kitchen(p,key);
            case "craft":return Craft(p,i,n);
            case "activate": case "revive": case "hit": case "deposit": case "collect": case "recall": case "toggle": case "take": case "put": return Facility(p,op,i,n,rod.Pose);
            case "friend":
                if(id==key || !Save.Players.ContainsKey(key)) return "找不到玩家";
                if(p.Friends.Remove(key)) return "已移除好友";
                p.Friends.Add(key);return "已添加好友";
            case "trade":
                var sale=Save.Market.FirstOrDefault(x=>x.Id==i);
                if(sale==null) return "交易已结束";
                if(sale.Owner!=id)
                {
                    if(p.Money<sale.Price) return "渔币不足";
                    if(Save.Market.Any(x=>x.Owner!=id && x.Item==sale.Item && x.Price<sale.Price)) return "请先购买最低价的同款";
                    p.Money-=sale.Price;p.TBuy++;
                    Save.Players[sale.Owner].Pending+=sale.Price;
                }
                Save.Market.Remove(sale);
                Give(p,sale.Item);
                return sale.Owner==id?"已撤单":"交易完成";
        }
        if(i<0 || i>=p.Bag.Count) return "背包已变化";
        var s=p.Bag[i];var def=Book.Get(s);
        switch(op)
        {
            case "swap":
                if(n<0 || n>=p.Bag.Count || i==n)return "";
                (p.Bag[i],p.Bag[n])=(p.Bag[n],p.Bag[i]);
                return "";
            case "write":
                if(s!="it_drift" || string.IsNullOrWhiteSpace(key) || Save.Bottles.Count>=1000)return "无法寄出";
                Save.Bottles.Add(Sandbox.Json.Serialize(new List<string>{key.Trim(),p.Nick}));
                p.Bag.RemoveAt(i);return "漂流瓶已投入海中";
            case "wish":
                if(s!="it_wish" || !Book.Data.Items.TryGetValue(key,out var wish) || wish.Secret || wish.NoSell || key=="it_wish")return "无法许愿";
                p.Bag[i]=Make(key);return "许愿获得  "+wish.Name;
            case "toss":return ThrowItem(p,i,rod.Pose);
            case "release":
                if(def.Type!="Creature" || Book.Meter(s)!=0 || !Hatch(p,s,rod.Pose))return "需要未烤制的生物和空余布置位";
                p.Bag.RemoveAt(i);return "已放生  "+def.Name;
            case "drop":
                if(def.NoSell)return "不能丢弃";
                return Place(p,i,rod.Pose,true);
            case "use": case "break":return Use(p,i,op=="break",rod.Pose);
            case "store":
                if(p.Vault.Count>=Capacity(p))return "仓库已满";
                p.Vault.Add(s);p.Bag.RemoveAt(i);return "存入仓库";
            case "grill":
                if(!Cookable(s) || Book.Meter(s)!=0)return "无法烤制";
                var stove=p.Devices.FirstOrDefault(o=>!o.Loose && Heater(o.Item) && o.Item!="it_runeice" &&
                    o.Contents.Count==0 && Reach(o,rod.Pose) && (o.Item!="it_campfire" || o.Fuel>0 && !Fuels.ContainsKey(def.Id)));
                if(stove==null)return "请靠近开启的空炉灶，营火需要燃料";
                stove.Contents.Add(s);p.Bag.RemoveAt(i);
                return "已放入 "+Book.Label(stove.Item)+"，请到设施页查看熟度";
            case "cool":
                if(Book.Meter(s)==0 || !Nearby(rod.Pose.X,rod.Pose.Y,160).Any(x=>x.Item=="it_runeice"))return "需要寒冰符文";
                p.Bag[i]=def.Type=="Creature"?def.Id+"|"+s.Split('|')[1]+"|0":def.Id;return "已还原";
            case "sell":
                int cash=Book.Value(s);
                if(cash<=0) return "不能出售";
                p.Money+=cash;p.TEarn+=cash;p.Bag.RemoveAt(i);
                return $"出售 {def.Name}   +{cash}";
            case "list":
                if(def.NoSell || Book.Value(s)<1 || n is <1 or >1000000 || Save.Market.Count(x=>x.Owner==id)>=20) return "物品、价格或挂单数量无效";
                int fee=Fee(s,n);
                if(p.Money<fee) return $"手续费不足  需要 {fee}";
                p.Money-=fee;p.Bag.RemoveAt(i);
                Save.Market.Add(new Sale{Id=Save.NextId++,Owner=id,Item=s,Price=n,Time=Now});
                return $"已上架  手续费 {fee}";
            case "gift":
                if(def.NoSell || key==id || !p.Friends.Contains(key) || !Save.Players.TryGetValue(key,out var friend)) return "无法赠送";
                p.Bag.RemoveAt(i);Give(friend,s,true);return "已送至好友临时仓";
        }
        return "未知操作";
    }
}

public static class Store
{
    public static SaveGame Decode(string json)
    {
        if(string.IsNullOrWhiteSpace(json) || !json.Contains("Players",StringComparison.OrdinalIgnoreCase) || !json.Contains("Version",StringComparison.OrdinalIgnoreCase)) throw new Exception("存档格式错误");
        var s=Sandbox.Json.Deserialize<SaveGame>(json);
        if(s.Version!=1 || s.Serial<0 || s.NextId<1 || s.Market.Any(x=>!s.Players.ContainsKey(x.Owner) || Book.Get(x.Item)==null || x.Price<=0)) throw new Exception("无效存档或市场记录");
        foreach(var p in s.Players.Values)
        {
            if(p.Up.Length!=8 || p.Bag.Count>20 || p.Money<0 || p.Pending<0 || p.Active.Any(k=>!Book.Data.Quests.ContainsKey(k))) throw new Exception("无效角色数据");
            foreach(var d in p.Devices)
            {
                if(!float.IsFinite(d.X+d.Y+d.Z+d.Cool+d.Heading+d.Fuel) || d.Fuel<0 || d.Item=="")throw new Exception("设施数据损坏");
                if(d.Motion is Flight motion && (!float.IsFinite(motion.Speed+motion.Up) || d.Loose || !Sea.CanThrow(Book.Id(d.Item))))throw new Exception("投掷数据损坏");
                if(d.Brain is Mind a && (!d.Loose || !Wildlife.Kinds.ContainsKey(Book.Id(d.Item)) || a.Hp<0 || a.Hp>Book.Get(d.Item).HitPoints ||
                    !float.IsFinite(a.Time+a.Heading+a.Timer+a.Attack+a.AnchorX+a.AnchorY+a.Vertical)))throw new Exception("生物状态损坏");
            }
            foreach(string item in p.Bag.Concat(p.Vault).Concat(p.Temp.Select(x=>x.Item)).Concat(p.Devices.SelectMany(x=>x.Contents.Concat(x.Baits).Append(x.Item))).Append(p.Bait).Append(p.Lure))
                if(item!="" && Book.Get(item)==null) throw new Exception("存档存在未知物品 "+Book.Id(item));
        }
        return s;
    }
    public static SaveGame Load(string prefix)
    {
        SaveGame best=null; bool found=false;
        foreach(var path in new[]{prefix+"0.json",prefix+"1.json",prefix+"import.json"})
        {
            if(!FileSystem.Data.FileExists(path)) continue;
            if(found && path.EndsWith("import.json")) break;
            found=true;
            try
            {
                var s=Decode(FileSystem.Data.ReadAllText(path));
                if(best==null || best.Serial<s.Serial) best=s;
            }
            catch(Exception e){ Log.Warning("[Fishing] "+path+" "+e.Message); }
        }
        if(found && best==null) throw new Exception("存档损坏，已停止写入");
        return best??new SaveGame();
    }
    public static void Flush(SaveGame save,string prefix)
    {
        int next=save.Serial+1;
        var path=prefix+(next%2)+".json";
        save.Serial=next;
        try
        {
            var data=Sandbox.Json.Serialize(save);
            FileSystem.Data.WriteAllText(path,data);
            if(FileSystem.Data.ReadAllText(path)!=data) throw new Exception("写入校验失败");
        }
        catch {save.Serial--;throw;}
    }
}
