namespace Fishing;

public sealed partial class Sea
{
    public static bool Breakable(Def d)=>!d.NoSell && (d.Loot.Count>0 || d.Id is "it_gnome" or "it_monitor" or "it_coconut" or "it_soda");
    int Durability(string id)=>id switch
    {
        "it_corpse"=>rng.Next(100,201),"it_vault"=>rng.Next(300,3001),_=>Book.Get(id).HitPoints
    };
    void EatEffect(Seat seat,string food)
    {
        string id=Book.Id(food);
        if(id=="it_mush2"){Hurt(seat,50);return;}
        double quality=Book.Meter(food);
        if(quality<0)return;
        int heal=id switch
        {
            "it_orange"=>8,"it_apple"=>6,"it_rawmeat"=>4,"it_melo" or "it_potato"=>5,
            "it_mush1" or "it_banana"=>20,"it_melon"=>30,"it_pumpkin1"=>50,"it_pumpkin2"=>150,
            "it_gfood"=>rng.Next(8,41),"it_bread2"=>rng.Next(5,21),"it_bread1"=>rng.Next(2,11),
            "it_soda"=>rng.Next(4,17),_=>0
        };
        seat.Health=Math.Min(100,seat.Health+(int)Math.Ceiling(heal*(1+quality)));
    }
    // Range is in map units. A seat and its devices may only target the owner's creatures.
    public static readonly Dictionary<string,(int Power,int Range,float Delay)> Weapons=new()
    {
        ["it_brick"]=(50,460,.75f),["it_crowbar"]=(25,150,.35f),["it_stunstick"]=(40,150,.5f),
        ["it_guitar"]=(20,150,1),["it_hatchet"]=(50,150,.65f),["it_shovel"]=(40,150,.6f),
        ["it_firearm1"]=(40,1536,.65f),["it_firearm2"]=(20,2048,.25f),["it_launcher"]=(100,2048,2),
        ["it_rpg"]=(100,2048,1),["it_chemical"]=(50,680,.6f)
    };
    static readonly Dictionary<string,(int Power,int Range,float Wait)> Blasts=new()
    {
        ["it_mine1"]=(200,128,0),["it_mine2"]=(1024,256,0),["it_grenade"]=(150,128,5),
        ["it_flashbang"]=(10,256,5),["it_bomb1"]=(100,400,3),["it_bomb2"]=(250,500,5),
        ["it_combine"]=(250,256,3),["it_propane"]=(100,256,3),["it_pipebomb"]=(500,400,5)
    };
    static readonly Dictionary<string,(int Power,int Range,float Delay)> Defense=new()
    {
        ["it_pturre1"]=(3,1024,.16f),["it_pturre2"]=(3,1024,.08f),["it_cturret"]=(5,1280,.1f),
        ["it_tesla"]=(20,512,.25f),["it_ccore"]=(10,148,1.5f),["it_grinder"]=(20,55,.25f),
        ["it_cactus"]=(5,45,.5f),["it_nukewaste"]=(1,120,1),["it_cthumper"]=(0,256,.5f)
    };
    static readonly Dictionary<string,int> Fuels=new()
    {
        ["it_wood"]=20,["it_shoe"]=25,["it_coal"]=60,["it_junk"]=10,
        ["it_paper"]=20,["it_dollar"]=15,["it_furniture1"]=45
    };
    static readonly (int Price,string Result)[] Alchemy={
        (8,"it_stone"),(30,"it_coal"),(100,"it_copperbar"),(200,"it_oreblue"),(225,"it_leadbar"),
        (300,"it_steelbar"),(450,"it_orepurple"),(850,"it_silverbar"),(900,"it_gemblue"),
        (1200,"it_orered"),(1400,"it_gempurple"),(2400,"it_goldbar"),(2500,"it_orewhite"),
        (2700,"it_gemgreen"),(3600,"it_gemred"),(4000,"it_platinumbar"),(6000,"it_gemwhite"),
        (10000,"it_rainbowbar"),(100000,"it_rainbow"),(200000,"it_error"),(250000,"it_exp4")
    };
    public static bool FieldTool(string id)=>id.StartsWith("it_chair") || Defense.ContainsKey(id) || Blasts.ContainsKey(id) ||
        id is "it_bust" or "it_camera" or "it_cosmogram" or "it_pot" or "it_jumppad" or "it_torch" or "it_hula" or "it_bugs" or
        "it_gballoon" or "it_gballoom" or "it_figurine" or "it_chopper" or "it_cheli" or "it_car" or "it_bouncy";
    public static bool Heater(string id)=>id.StartsWith("it_stove") || id is "it_microwave" or "it_campfire" or "it_runefire" or "it_runeice";
    public static bool ProcessInput(Device d)=>Heater(d.Item) || d.Item is "it_pot" or "it_tesla" or "it_cosmogram" or "it_junku";
    public static bool Busy(Device d)=>d.Motion!=null || !d.Loose && d.Cool>0 && (d.Item is "it_pot" or "it_bugs" || Blasts.ContainsKey(d.Item));
    public static string Command(string id)=>id switch
    {
        "it_pot"=>"炼制","it_stove4"=>"调节火力","it_gballoom"=>"吹气球 · 100","it_bust"=>"治疗",
        "it_cosmogram"=>"传送","it_camera"=>"拍照","it_gballoon"=>"引爆","it_bugs"=>"惊扰",
        "it_car"=>"自毁","it_hula"=>"摇摆",_=>""
    };
    public static bool ChairAllows(int chair,int rarity)=>chair switch{2=>rarity<=2,4=>rarity>=4,_=>true};
    static void Sit(Seat s,Seat[] people,Device chair)
    {
        if(chair!=null && chair.Item!="it_chair6" && people.Any(x=>x!=s && Distance(chair,x)<=40))chair=null;
        s.Chair=chair==null?0:chair.Item.Last()-'0';
        s.Efficiency=s.Chair switch
        {
            1=>5,2=>20,6=>5*people.Count(p=>p!=s && Distance(chair,p)<=40),
            7=>people.Any(p=>p!=s && Distance(chair,p)<=50/.01905f)?0:12,_=>0
        };
    }
    static float Range(Device a,Device b)=>Norm(Gap(a,b),a.Z-b.Z);
    static Device Closest(Profile p,Device origin,float range)
    {
        Device found=null;
        foreach(var o in p.Devices)
        {
            if(o.Brain?.Hp is not >0)continue;
            float dist=Range(origin,o);
            if(dist<=range){found=o;range=dist;}
        }
        return found;
    }
    void Area(Profile p,Device source,int damage,int radius)
    {
        foreach(var victim in p.Devices.ToArray())
            if(victim.Brain?.Hp>0 && Range(victim,source)<=radius)Strike(p,victim,damage);
    }
    string Fire(Profile p,int slot,Seat s)
    {
        var item=Book.Id(p.Bag[slot]);var gun=Weapons[item];
        if(s.Swing>0)return "稍候再使用";
        var target=Closest(p,new Device{X=s.X,Y=s.Y,Z=s.Z},gun.Range);
        if(target==null)return "范围内没有你放出的活物";
        bool firearm=item is "it_firearm1" or "it_firearm2";
        if(firearm && p.Ammo<=0)return "请先使用弹药盒补充备弹";
        s.Swing=gun.Delay;
        if(item=="it_firearm1" && rng.Next(3)==0)return "旧枪卡壳了";
        if(firearm)p.Ammo--;
        if(item is "it_rpg" or "it_chemical" or "it_brick")p.Bag.RemoveAt(slot);
        if(item=="it_brick")
        {
            var brick=new Device{Id=Save.NextId++,Item=item,Loose=true,X=target.X,Y=target.Y,Z=Surface(target.X,target.Y)};
            if(p.Devices.Count<32)p.Devices.Add(brick);else Give(p,item);
        }
        if(item is "it_rpg" or "it_launcher" or "it_chemical")
        {
            Area(p,target,item=="it_chemical"?rng.Next(51):gun.Power,item=="it_chemical"?64:128);
            return "命中  "+Book.Label(target.Item);
        }
        return Strike(p,target,gun.Power);
    }
    void Prepare(Device d,Seat s)
    {
        d.Heading=Deg(s.Yaw);
        if(d.Item=="it_orangebox")d.Due=Now+120;
        if(d.Item=="it_junku")d.Due=Now+1;
        if(d.Item=="it_stove1")d.Fuel=rng.Next(1,31);
        if(d.Item=="it_stove2")d.Fuel=rng.Next(40,61);
        if(d.Item=="it_stove4")d.Fuel=600;
        if(Heater(d.Item))d.Power=d.Item switch
        {
            "it_microwave"=>1,"it_stove2"=>2,"it_stove3"=>6,"it_stove4"=>5,"it_stove5"=>10,_=>3
        };
        if(Blasts.TryGetValue(d.Item,out var bomb))d.Cool=bomb.Wait;
    }
    string Activate(Profile p,Device d,Seat s)
    {
        if(!Reach(d,s) || d.Cool>0)return "请靠近已开启的设施，等待冷却";
        switch(d.Item)
        {
            case "it_pot":
                if(d.Contents.Sum(x=>(long)Book.Value(x))<8)return "投入总价值需达到 8";
                d.Cool=5;return "炼制中，5 秒后取出";
            case "it_stove4":
                d.Power=(d.Power+5)%20;d.Fuel=600;return "火力 "+d.Power;
            case "it_cosmogram":
                var pos=WaterMap.Starts[rng.Next(WaterMap.Starts.Length)];
                s.X=pos.X;s.Y=pos.Y;s.Z=pos.Z;s.Lift=0;d.Cool=11;return "传送完成";
            case "it_bust":s.Health=100;d.Cool=1;return "生命已恢复";
            case "it_camera":s.Flash=.25f;d.Cool=.5f;return "已拍照";
            case "it_gballoom":
                if(p.Money<100 || p.Devices.Count>=32)return "需要 100 渔币和空余布置位";
                p.Money-=100;d.Cool=1;
                p.Devices.Add(new Device{Item="it_gballoon",Id=Save.NextId++,X=d.X,Y=d.Y,Z=d.Z+24});
                return "气球正在升空";
            case "it_gballoon":case "it_car":
                Area(p,d,d.Item=="it_car"?150:64,128);p.Devices.Remove(d);return "已引爆";
            case "it_bugs":d.Cool=rng.Next(4,9);return "虫群开始攻击周围的生物";
            case "it_hula":d.Cool=4;return "跳舞中";
            default:return "无可用操作";
        }
    }
    static bool Cookable(string item)
    {
        var def=Book.Get(item);
        return def.Type is not ("Recipe" or "Bait" or "Struct" or "Lure") && !def.CantCook && def.Uses==0 && Book.Season(item)==0 && def.Rarity>0;
    }
    string Insert(Profile p,Device d,int slot,Seat s)
    {
        if(!Reach(d,s))return "请靠近已开启的设施";
        string item=p.Bag[slot],id=Book.Id(item);
        if(d.Item=="it_campfire" && Fuels.TryGetValue(id,out int fuel))
        {
            if(d.Fuel+fuel>600)return "燃料已满";
            d.Fuel+=fuel;
        }
        else if(d.Item=="it_tesla")
        {
            if(id is not ("it_armor" or "it_refill") || d.Power>=15)return "需要护甲或补给品，最多 15 次";
            d.Power=Math.Min(15,d.Power+3);
        }
        else if(d.Item=="it_cosmogram")
        {
            if(d.Cool>0 || id!="it_bread2")return "冷却后可放入面包";
            if(rng.Next(3)==0 && !Hatch(p,Make("cr_bread"),s))return "没有空余布置位";
            d.Cool=11;
        }
        else if(d.Item is "it_pot" or "it_junku")
        {
            if(Book.Value(item)<=0 || d.Contents.Count>=12)return "需要有价值的物品和空余槽位";
            d.Contents.Add(item);
        }
        else
        {
            int slots=d.Item switch{"it_stove2"=>2,"it_stove3" or "it_stove4"=>4,_=>1};
            if(!Cookable(item) || d.Contents.Count>=slots)return "需要可烤制的物品和空余炉位";
            d.Contents.Add(item);
        }
        p.Bag.RemoveAt(slot);return "已投入  "+Book.Label(item);
    }
    static int HeatLevel(string item)=>int.TryParse(item.Split('|').Last(),out int n)?n:0;
    static string Heat(string item,int delta,bool safe)
    {
        int peak=Book.Get(item).Rarity*100;
        int old=HeatLevel(item);
        if(delta>0 && safe && old>=peak)return item;
        int n=Math.Clamp(old+delta,0,safe?peak:peak+peak/10);
        return Book.Get(item).Type=="Creature"?Book.Id(item)+"|"+item.Split('|').ElementAtOrDefault(1)+"|"+n:Book.Id(item)+(n==0?"":"|"+n);
    }
    static bool Timed(string id)=>id is "it_stove1" or "it_stove2" or "it_stove4" or "it_campfire";
    void Warm(Profile p,Device d,float dt)
    {
        if(Timed(d.Item))
        {
            if(d.Fuel<=0){if(d.Item!="it_campfire")d.Enabled=false;return;}
            d.Fuel=Math.Max(0,d.Fuel-dt);
        }
        if(d.Item=="it_stove1")d.Power=rng.Next(6);
        int delta=d.Item=="it_runeice"?-3:d.Power;
        bool safe=d.Item is "it_stove5" or "it_microwave";
        for(int i=0;i<d.Contents.Count;i++)
        {
            var cooked=d.Contents[i]=Heat(d.Contents[i],delta,safe);
            if(safe && Book.Meter(cooked)==1)d.Enabled=false;
        }
        if(d.Item is "it_runefire" or "it_runeice")
        {
            foreach(var v in p.Devices)
                if(v.Loose && v.Brain?.Hp is not >0 && Range(d,v)<48 && Cookable(v.Item))
                    v.Item=Heat(v.Item,delta,false);
        }
    }

    void SimulateTools(Seat[] people,float dt)
    {
        foreach(var s in people)
        {
            var chair=Nearby(s.X,s.Y,40).FirstOrDefault(o=>o.Item.StartsWith("it_chair") && Distance(o,s)<=40);
            Sit(s,people,chair);
            if(!Save.Players.TryGetValue(s.Id,out var owner))continue;
            foreach(var d in owner.Devices.ToArray())
            {
                if(!d.Enabled || d.Loose || !owner.Devices.Contains(d))continue;
                string id=d.Item;
                bool counting=d.Cool>0;
                d.Cool=Math.Max(0,d.Cool-dt);
                if(d.Motion!=null){Fly(owner,d,dt);continue;}
                if(id=="it_pot" && counting && d.Cool==0)
                {
                    long value=d.Contents.Sum(x=>(long)Book.Value(x));
                    var result=Alchemy.LastOrDefault(v=>v.Price<=value).Result;
                    if(result!=null){d.Contents.Clear();d.Contents.Add(Make(result));owner.TCraft++;}
                }
                if(id=="it_orangebox" && d.Due<=Now && d.Contents.Count<Book.Get(id).Amount)
                {d.Contents.Add("it_orange|0");d.Due=Now+120;}
                if(id=="it_junku" && d.Due<=Now)
                {
                    for(int k=d.Contents.Count-1;k>=0;k--)
                        if(Book.Id(d.Contents[k])!="it_junk")
                        {
                            if(Book.Value(d.Contents[k])<5)d.Contents.RemoveAt(k);else d.Contents[k]="it_junk";
                        }
                    d.Due=Now+1;
                }
                if(Heater(id))
                {
                    if(id=="it_runefire")
                    {
                        var ice=owner.Devices.FirstOrDefault(o=>o.Enabled && !o.Loose && o.Item=="it_runeice" && Range(o,d)<32);
                        if(ice!=null)
                        {
                            Area(owner,d,100,128);
                            foreach(var item in ice.Contents.Concat(d.Contents))Give(owner,item);
                            owner.Devices.Remove(ice);owner.Devices.Remove(d);continue;
                        }
                    }
                    Warm(owner,d,dt);
                }
                if(id=="it_jumppad" && d.Cool<=0)
                {
                    foreach(var player in people)
                        if(Distance(d,player)<29 && player.Lift==0){player.Lift=512;d.Cool=1;}
                }
                if(id=="it_bust" && d.Cool<=0)
                {
                    foreach(var player in people)
                        if(Distance(d,player)<29 && player.Health<100){player.Health=100;d.Cool=1;}
                }
                if(id=="it_gballoon")d.Z=Math.Min(144,d.Z+dt*45);
                if(id=="it_bugs" && counting)
                {
                    Area(owner,d,1,100);
                    if(d.Cool<=0)owner.Devices.Remove(d);
                }
                if(id is "it_bouncy" or "it_figurine" or "it_car" or "it_chopper" or "it_cheli")
                    DriveTool(owner,d,dt);
                if(d.Cool>0)continue;
                if(Blasts.TryGetValue(id,out var bomb))
                {
                    if(bomb.Wait==0 && Closest(owner,d,70)==null)continue;
                    owner.Devices.Remove(d);
                    Area(owner,d,id=="it_bomb2"?rng.Next(250,2501):bomb.Power,bomb.Range);
                    if(id=="it_flashbang" && Distance(d,s)<bomb.Range)s.Flash=.75f;
                    if(id=="it_pipebomb" && !Pier(d.X,d.Y))
                        for(int k=0;k<5;k++)if(rng.Next(5)==0)Give(owner,Make(rng.Next(3)==0?"cr_fish":"cr_gold"));
                    continue;
                }
                if(!Defense.TryGetValue(id,out var gun))continue;
                d.TargetId=0;
                if(id=="it_tesla" && d.Power==0)continue;
                var target=Closest(owner,d,gun.Range);
                if(target==null)continue;
                d.TargetId=target.Id;
                d.Heading=MathF.Atan2(target.Y-d.Y,target.X-d.X);
                d.Cool=gun.Delay;
                if(id=="it_tesla")d.Power--;
                if(id=="it_cthumper")
                {
                    target.X=SafeAxis(target.X+MathF.Cos(d.Heading)*128);
                    target.Y=SafeAxis(target.Y+MathF.Sin(d.Heading)*128);
                }
                else Strike(owner,target,gun.Power);
            }
        }
    }
    void DriveTool(Profile p,Device d,float dt)
    {
        bool heli=d.Item is "it_chopper" or "it_cheli",car=d.Item=="it_car";
        var target=Closest(p,d,heli?512:256);
        if(target!=null && (heli || car))d.Heading=MathF.Atan2(target.Y-d.Y,target.X-d.X);
        else if(d.Item=="it_figurine")d.Heading+=(float)(rng.NextDouble()-.5)*2;
        else if(heli || car)return;
        float speed=heli?225:car?160:110;
        if(target!=null && (heli || car))speed=Math.Min(speed,Gap(target,d)/dt);
        float x=d.X+MathF.Cos(d.Heading)*dt*speed,y=d.Y+MathF.Sin(d.Heading)*dt*speed;
        if(Math.Abs(x)>WaterMap.Limit-4 || Math.Abs(y)>WaterMap.Limit-4 || car && Pier(d.X,d.Y) && !Pier(x,y))
        {d.Heading+=MathF.PI;return;}
        d.X=x;d.Y=y;
        d.Z=heli?Math.Max(0,target.Z+12):car?Surface(x,y):15+Math.Abs(MathF.Sin(x*.024f+y*.031f))*48;
        if(target==null || Range(d,target)>42 || d.Cool>0)return;
        if(heli){Area(p,d,d.Item=="it_chopper"?200:300,128);p.Devices.Remove(d);}
        else if(d.Item!="it_figurine"){Strike(p,target,car?25:2);d.Heading+=MathF.PI;d.Cool=.5f;}
    }
}
