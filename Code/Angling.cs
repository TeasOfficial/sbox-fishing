namespace Fishing;

public sealed class Rod
{
    public Seat Pose {get;} = new();
    internal readonly List<TackleLine> Tracks=new();
    internal TackleLine Threat;
    public List<Bite> Catch => Tracks.Where(t=>t.Hit!=null).Select(t=>t.Hit).ToList();
    public float Fly, MoveX, MoveY, Vertical, InputAge;
    public bool Pay, Wind;
    public float Duration,CastLength;
    bool held;
    // One short pulse survives interleaved input updates. A released pulse expires on its own.
    public void TickInput(float dt)
    {
        InputAge+=dt;
        if(WindGrace>0 && (WindGrace-=dt)<=0 && !held) Wind=false;
        if(InputAge>1){MoveX=MoveY=Vertical=0;Pay=Wind=held=Pose.Fast=false;WindGrace=0;}
    }
    public string Note="",Bird="";
    public float Show,WindGrace,Air=5;
    public void SetReel(bool down)
    {
        held=down;
        if(down)WindGrace=.08f;
        Wind=down || WindGrace>0;
    }
    public void Clear()
    {
        Pose.Stage=0;
        Pose.Length=Pose.Depth=Pose.Tension=Pose.Charge=0;
        Pose.Bites=0;
        Pose.Sonar="";
        Pose.Gull=0;
        Bird="";
        Tracks.Clear();Pose.Lines.Clear();Threat=null;
        Pose.Drill=0;Pose.Focus=0;
        Pose.LineSpeed=Pose.Flight=0;
        WindGrace=0;Pay=Wind=held=false;
    }
}
public record Bite(string Item,int Exp);

public sealed partial class Sea
{
    T Weighted<T>(IEnumerable<T> options,Func<T,double> weight)
    {
        var roll=rng.NextDouble()*options.Sum(weight);
        foreach(var op in options) if((roll-=weight(op))<=0) return op;
        return options.Last();
    }

    // The Lua roll used integer steps. Sample the same reduced denominator continuously.
    internal static double Probability(int chance,float efficiency)=>
        Math.Min(1d,1d/(Math.Max(1,chance)*(1d-Math.Clamp(efficiency,0,.9f))));

    float Efficiency(Profile p,bool fed,bool rainstone,int chair,int bonus)
    {
        if(p.Hunger<25 || chair==5)return 0;
        float boost=(Skill(p,4)+bonus)*.006f+(p.Hunger>=75?.06f:0)+(Buff(p,"it_pepper")?.06f:0);
        if(fed)boost+=.06f;
        if(rainstone)boost+=.12f;
        return boost*(Weather==1?1.05f:Weather==2?.9f:1);
    }
    internal static bool BeginnerBait(string bait)=>string.IsNullOrEmpty(bait) || Book.Id(bait)=="ba_junk"
        || Book.Get("it_bait1").Loot.ContainsKey(Book.Id(bait));

    public Bite Roll(Profile p,string bait,float depth,bool bottom,bool machine=false,bool fed=false,bool rainstone=false,int chair=0,int bonus=0)
    {
        var b=Book.Get(bait);
        if(b?.Forced>0)
        {
            if(!ChairAllows(chair,b.Forced))return null;
            var all=Book.Data.Items.Values.Where(x=>x.Rarity==b.Forced && x.Type!="Bait" && x.Id!="it_auto").ToList();
            return new Bite(all[rng.Next(all.Count)].Id,30);
        }
        var pools=Book.Data.Pools;
        string key=b==null || rng.Next(3)==0?"*":b.Id;
        if(key=="ba_gmod") key=pools.Keys.ElementAt(rng.Next(pools.Count));
        if(!pools.TryGetValue(key,out var pool)) return null;
        var boost=machine?0:Book.Get(p.Lure)?.Boost??0;
        double Weight(string item)
        {
            int n=Book.Get(item).Rarity;
            return 1+(n==boost?.05:0)+(!machine && Buff(p,Book.Spices[n<=3?4:n<=5?5:6])?(n==6?.1:.15):0);
        }
        bool weighted=boost>0 || !machine && p.Buffs.Count>0;
        var entry=weighted?Weighted(pool,x=>x.Items.Sum(Weight)):pool[rng.Next(pool.Count)];
        depth=MathF.Round(depth,1);
        if((machine?100:p.Level)<entry.Level || depth<entry.DepthMin || depth>entry.DepthMax || entry.GroundOnly && !bottom) return null;
        var item=weighted?Weighted(entry.Items,Weight):entry.Items[rng.Next(entry.Items.Count)];
        if(!ChairAllows(chair,Book.Get(item).Rarity))return null;
        float eff=machine?0:Efficiency(p,fed,rainstone,chair,bonus);
        int chance=Math.Max(1,Math.Max(entry.Chance/2,entry.Chance-(int)Math.Ceiling(depth/.01905f)));
        if(rng.NextDouble()>=Probability(chance,eff))return null;
        return new Bite(item,entry.Exp);
    }
    string Consume(string bait,bool fed=false)
    {
        var d=Book.Get(bait);
        if(d==null) return "";
        if(d.Uses>0) return Book.Count(bait)>1?d.Id+"|"+(Book.Count(bait)-1):"";
        return d.Consume>0 && rng.Next(d.Consume*(fed?2:1))==0?"":bait;
    }
    public static bool Pier(float x,float y)=>WaterMap.OnDeck(x,y);
    public static float FloorAt(float x,float y)=>WaterMap.Bed;
    // Shared by the local aiming cue and the authoritative release. Pitch is positive down.
    public readonly record struct Cast(float X,float Y,float Z,float FlightTime,float Reach)
    {
        public bool Open=>WaterMap.Ocean(X,Y);
    }
    public static Cast Aim(Seat s,float yaw,float pitch)
    {
        float a=yaw*(MathF.PI/180),b=pitch*(MathF.PI/180);
        float paid=s.LineLimit*s.Charge;
        float tip=84*s.RodScale;
        float z=Math.Max(4,s.Z+s.EyeHeight-tip*MathF.Sin(b));
        float up= -2*paid*MathF.Sin(b);
        float time=(up+MathF.Sqrt(up*up+1240*z))/620;
        // GMod splits the elastic constraints 2:1 between float and hook.
        float reach=tip+paid*2/3;
        float travel=Math.Min(reach,(tip+2*paid*time)*MathF.Cos(b));
        return new(s.X+MathF.Cos(a)*travel,s.Y+MathF.Sin(a)*travel,z,Math.Clamp(time,.22f,1.35f),travel);
    }
    static void Tackle(Profile p,Seat s)
    {
        s.RodScale=.5f+.025f*Math.Clamp(Skill(p,0),0,100);
        s.LineLimit=210+90*Math.Clamp(Skill(p,1),0,100);
        s.Hooks=s.Drill>0?(s.Drill==3?6:1):Math.Clamp(1+Skill(p,6),1,6);
    }
    public string Control(Profile p,Rod rod,string action)
    {
        var s=rod.Pose;
        switch(action)
        {
            case "reset" when s.Gull>0:
                s.Gull=0;
                if(rod.Threat!=null)rod.Threat.Bonus=Make(rod.Bird);
                rod.Threat=null;rod.Bird="";
                return "已击退飞鸟，收线时一并回收";
            case "reset": rod.Clear(); return "已收竿";
            case "charge" when s.Stage==0 && s.Z>=-46 && s.Z+s.EyeHeight>=1:
                Tackle(p,s);
                s.Stage=1;s.Charge=.1f;s.Display="";return "";
            case "throw" when s.Stage==1:
                var cast=Aim(s,s.Yaw,s.Pitch);
                if(!cast.Open){rod.Clear();return "落点不在水面，请靠近岸边或抬高竿尖";}
                s.Length=s.LineLimit*s.Charge;
                Launch(rod,cast);
                return "";
        }
        return "";
    }
    public bool Step(Profile p,Rod rod,float dt)
    {
        var s=rod.Pose;
        rod.TickInput(dt);
        if(s.Stage==0)Tackle(p,s);
        if(s.Returned){s.Returned=false;rod.Clear();rod.Note="生命耗尽，已返回码头";return false;}
        // The native motor owns position. Oxygen and tackle read the same pose as the camera.
        bool under=s.Z+s.EyeHeight<1;
        rod.Air=under?0:rod.Air+dt;
        s.Oxygen=Math.Clamp(s.Oxygen+(under?-10:rod.Air>=5?8:0)*dt,0,100);
        if((rod.Show-=dt)<=0)s.Display="";
        if(s.Gull>0 && (s.Gull-=dt)<=0)
        {
            rod.Threat?.Release();
            rod.Threat=null;s.Gull=0;rod.Bird="";s.Sonar="";
            rod.Note="飞鸟抢走了一件渔获";
        }
        if(s.Oxygen==0){WaterMap.Spawn(s,s.SpawnIndex);rod.Clear();rod.Note="氧气耗尽，已返回码头";}
        if(s.Stage==0) return false;
        bool fast=p.FastReel!=s.Fast;
        float winding=.8f+.192f*Math.Clamp(Skill(p,2),0,100);
        if(s.Stage==1)
        {
            // Keep starter timing near 1.15 s and make upgrades useful without skipping short casts.
            float rate=Math.Clamp(205*winding/s.LineLimit,.28f,1.6f);
            s.Charge=Math.Min(1,s.Charge+dt*rate*(fast?2:1));
            return false;
        }
        if(s.Stage==2){Flight(rod,dt);return false;}
        var drive=(rod.Pay?1.5f:0)-(rod.Wind?1:0);
        var reel=drive*(p.Hunger>=50?winding:.8f)*(fast?2:1)*135;
        return Fish(p,rod,dt,reel,fast);
    }
    void CatchItem(Profile p,string item)
    {
        p.TCatch++;
        string id=Book.Id(item);
        p.Journal[id]=p.Journal.GetValueOrDefault(id)+1;
        foreach(var k in p.Active)
            if(Book.Data.Quests[k].Goals.Any(x=>x.T=="Catch" && x.Itm==id))
                p.Progress[k+id]=p.Progress.GetValueOrDefault(k+id)+1;
    }
}
