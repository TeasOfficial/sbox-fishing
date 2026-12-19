namespace Fishing;

public sealed class SaveGame
{
    public string Map { get; set; } = "";
    public int Version { get; set; } = 1;
    public int Serial { get; set; }
    public int NextId { get; set; } = 1;
    public Dictionary<string,Profile> Players { get; set; } = new();
    public List<Sale> Market { get; set; } = new();
    public List<string> Bottles { get; set; } = new();
}

public sealed class Sale
{
    public int Id { get; set; }
    public int Price { get; set; }
    public string Owner { get; set; } = "";
    public string Item { get; set; } = "";
    public long Time { get; set; }
}

public sealed class Parcel
{
    public string Item { get; set; } = "";
    public long Time { get; set; }
}

public class WorldItem
{
    public float Heading { get; set; }
    public int TargetId { get; set; }
    public bool Loose {get;set;}
    public int Id { get; set; }
    public string Item { get; set; } = "";
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public bool Enabled { get; set; } = true;
}

public sealed class Sight : WorldItem
{
    public string Exhibit {get;set;}="";
    public int Hp {get;set;}=-1;
    public bool Airborne {get;set;}
    public bool Lit {get;set;}
    public static Sight From(Device d)=>new Sight
    {
        Id=d.Id,Item=d.Item,X=d.X,Y=d.Y,Z=d.Z,Loose=d.Loose,Enabled=d.Enabled,
        Exhibit=d.Item=="it_plate"?d.Contents.FirstOrDefault()??"":"",
        Airborne=d.Motion!=null,
        Heading=d.Brain?.Heading??d.Heading,Hp=d.Brain?.Hp??-1,TargetId=d.Enabled?d.TargetId:0,
        Lit=d.Enabled && !d.Loose && (d.Item=="it_campfire"?d.Fuel>0:d.Item=="it_torch" || d.Cool>0 || Sea.Heater(d.Item))
    };
}

public sealed class Device : WorldItem
{
    public Flight Motion {get;set;}
    public Mind Brain { get; set; }
    public float Cool { get; set; }
    public float Fuel { get; set; }
    public int Power { get; set; }
    public int Toughness {get;set;}
    public int Damage {get;set;}
    public long Balance {get;set;}
    public bool Charged {get;set;}
    public long Due {get;set;}
    public List<string> Contents { get; set; } = new();
    public List<string> Baits { get; set; } = new();
}

public sealed class Profile
{
    public bool FastReel {get;set;}
    public int Ammo {get;set;}
    public string LegacyTasks { get; set; } = "";
    public long TQuest { get; set; }
    public string Nick { get; set; } = "";
    public string Bait { get; set; } = "";
    public string Lure { get; set; } = "";
    public int Level { get; set; }
    public int Exp { get; set; }
    public int Skp { get; set; }
    public int StorageUp { get; set; }
    public int Day { get; set; }
    public int LastClaim { get; set; }
    public int Seconds { get; set; }
    public int Streak { get; set; }
    public int Quota { get; set; }
    public int Ex { get; set; }
    public long Money { get; set; }
    public long TExp { get; set; }
    public long TEarn { get; set; }
    public long TCatch { get; set; }
    public long TBuy { get; set; }
    public long TCraft { get; set; }
    public long Last { get; set; }
    public long Pending { get; set; }
    public float Hunger { get; set; } = 100;
    public int[] Up { get; set; } = new int[8];
    public List<string> Bag { get; set; } = new();
    public List<string> Vault { get; set; } = new();
    public List<string> Active { get; set; } = new();
    public List<string> Completed { get; set; } = new();
    public List<string> Friends { get; set; } = new();
    public List<Parcel> Temp { get; set; } = new();
    public List<Device> Devices { get; set; } = new();
    public Dictionary<string,int> Journal { get; set; } = new();
    public Dictionary<string,int> Progress { get; set; } = new();
    public Dictionary<string,long> Buffs { get; set; } = new();
}

public sealed class Seat
{
    public bool Returned {get;set;}
    public float Flash {get;set;}
    public float Lift {get;set;}
    public float Swing {get;set;}
    public int Chair {get;set;}
    public int Efficiency {get;set;}
    public int SpawnIndex {get;set;}
    public int Health {get;set;}=100;
    public int Armor {get;set;}
    public string Display {get;set;}="";
    public string Sonar {get;set;}="";
    public float Gull {get;set;}
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float EyeHeight { get; set; }=64;
    public bool Grounded { get; set; }
    public bool Swimming { get; set; }
    public float Yaw { get; set; }
    public float Pitch { get; set; }
    public float Charge { get; set; }
    public float RodScale { get; set; }=.5f;
    public float LineLimit { get; set; }=210;
    public float LineSpeed { get; set; }
    public float Flight { get; set; }
    public float Depth { get; set; }
    public float Length { get; set; }
    public float Tension { get; set; }
    public float FloatX { get; set; }
    public float FloatY { get; set; }
    public float FloatZ { get; set; }
    public float Oxygen { get; set; } = 100;
    public int Stage { get; set; }
    public int Hooks { get; set; }
    public int Bites { get; set; }
    public List<LinePose> Lines { get; set; } = new();
    public int Focus { get; set; }
    public int Drill { get; set; }
    public bool Fast { get; set; }
}

public sealed class Rank
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Level { get; set; }
    public long Catches { get; set; }
    public long Earned { get; set; }
}

public sealed class View
{
    public string Id { get; set; } = "";
    public string Message { get; set; } = "";
    public int Seq { get; set; }
    public Profile Me { get; set; }
    public List<Rank> Ranks { get; set; } = new();
    public List<Sale> Sales { get; set; } = new();
    public List<string> Chat { get; set; } = new();
}

public sealed class Frame
{
    public List<Seat> People { get; set; } = new();
    public List<Sight> Objects { get; set; } = new();
    public float Hour { get; set; }
    public int Weather { get; set; }
}


public sealed partial class Sea
{
    public SaveGame Save { get; private set; }
    public long Now { get; private set; }
    public int Day => (int)((Now+28800)/86400);
    public float Hour => (Now%1800)/75f;
    public int Weather => (int)((Now/300)%6) switch { 2=>1, 5=>2, _=>0 };
    readonly System.Random rng;
    public Sea( SaveGame save, long now, int seed )
    {
        Save=save;
        Now=now;
        rng=new System.Random(seed);
        if(string.IsNullOrEmpty(save.Map))
        {
            foreach(var d in save.Players.Values.SelectMany(p=>p.Devices))
            {
                d.Z=d.Item=="it_cage" && !d.Loose?-WaterMap.Bed:d.Item=="it_rainstone" && !d.Loose?115:Surface(d.X,d.Y);
                if(d.Loose && Wildlife.Kinds.ContainsKey(Book.Id(d.Item)))d.Brain=new Mind{Action="倒下"};
            }
            save.Map="gm_water";
        }
    }
    public static int Need( Profile p ) => (int)Math.Ceiling(100+Math.Pow(p.Level,1.5));
    public static int Limit(int i) => i==6?5:i==7?10:100;
    public static int Skill(Profile p,int n) => p.Up[n]+(Book.Get(p.Lure)?.Bonus.GetValueOrDefault("ABCDEFGH"[n].ToString())??0);
    public static int Capacity(Profile p) => 210+70*p.StorageUp;
    public static int Fee(string item,int price) => (int)Math.Ceiling(price*(.05+Math.Max(0,price-2*Book.Value(item))/100*.01));
    public bool Buff(Profile p, string id) => p.Buffs.GetValueOrDefault(id)>Now;
    public string Make(string id)
    {
        var d=Book.Get(id);
        if(d==null) throw new Exception("未知物品 "+id);
        if(id.Contains('|')) return id;
        if(d.Type=="Creature")
        {
            var n=rng.Next((int)Math.Round(d.MinSize*10),(int)Math.Round(d.MaxSize*10)+1);
            return id+"|"+(n/10f).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+"|0";
        }
        if(d.Type=="Recipe") return id+"|"+rng.Next((d.Durability+1)/2,d.Durability+1);
        if(d.Uses>0) return id+"|"+d.Uses;
        return id;
    }
    public void Give(Profile p,string item,bool temporary=false)
    {
        if (!temporary && p.Bag.Count<20) p.Bag.Add(item);
        else p.Temp.Add(new Parcel{Item=item,Time=Now});
    }
    public void Experience(Profile p,int n)
    {
        if(n<=0 || p.Level>=1000) return;
        p.TExp+=Math.Min(n,Need(p)-p.Exp);
        p.Exp+=n;
        if(p.Exp<Need(p)) return;
        p.Exp=0;
        p.Level++;
        p.Skp+=rng.Next(1,6)+(p.Level%10==0?5:0);
    }
    public Profile Join(string id,string name)
    {
        if(!Save.Players.TryGetValue(id,out var p))
        {
            Save.Players[id]=p=new Profile{Bag=new(){"it_bait1","re_basic|25"}};
        }
        p.Nick=name;
        if(p.Last>0) p.Hunger=Math.Min(100,p.Hunger+Math.Max(0,Now-p.Last)*.0166f);
        p.Last=Now;
        Tidy(p);
        return p;
    }
    void Tidy(Profile p)
    {
        if(p.Day!=Day){p.Seconds=0;p.Day=Day;}
        foreach(var x in p.Temp.Where(x=>Now-x.Time>=129600 && Book.Value(x.Item)>0).ToArray())
        {
            p.Pending+=Book.Value(x.Item);
            p.Temp.Remove(x);
        }
        foreach(var key in p.Buffs.Where(x=>x.Value<=Now).Select(x=>x.Key).ToArray()) p.Buffs.Remove(key);
    }
    public void Clock(long now)
    {
        Now=now;
        foreach(var s in Save.Market.Where(x=>now-x.Time>=604800).ToArray())
        {
            Give(Save.Players[s.Owner],s.Item,true);
            Save.Market.Remove(s);
        }
    }
    public void Second(Profile p)
    {
        p.Last=Now;
        Tidy(p);
        p.Seconds++;
        p.Hunger=Math.Max(0,p.Hunger-(Buff(p,"it_sugar")?.0083f:.0166f));
        RunDevices(p);
    }
}
