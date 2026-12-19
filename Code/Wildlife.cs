namespace Fishing;

// Host-only decision state travels with its owner in the save. Only pose and activity go on the wire.
public sealed class Mind
{
    public int Hp { get; set; }
    public float Heading { get; set; }
    public float Timer { get; set; }
    public float Attack { get; set; }
    public float Time { get; set; }
    public float AnchorX { get; set; }
    public float AnchorY { get; set; }
    public float Vertical { get; set; }
    public string Action { get; set; }="出现";
    public string Target { get; set; }="";
}

public enum Behavior { Swim, Leap, Hunt, Fly, Predator, Saw, Roll, Watch, Photograph, Follow }
public record Species(Behavior Kind, int Speed, int Radius, int Damage=0, int Frequency=0);
public static class Wildlife
{
    // xdefishmod items_1 .. items_5. Jump impulse, damage and species-specific search ranges.
    public static readonly Dictionary<string,Species> Kinds=new()
    {
        ["cr_fish"]=new(Behavior.Swim,28,512),
        ["cr_gold"]=new(Behavior.Swim,28,512),
        ["cr_fish2"]=new(Behavior.Swim,32,512),
        ["cr_perch"]=new(Behavior.Swim,48,768),
        ["cr_perch2"]=new(Behavior.Swim,64,1024),
        ["cr_crab"]=new(Behavior.Leap,75,384,25,25),
        ["cr_crab2"]=new(Behavior.Leap,125,384,25,5),
        ["cr_crab3"]=new(Behavior.Leap,150,384,50,30),
        ["cr_gnome"]=new(Behavior.Leap,100,384,10,5),
        ["cr_dollar"]=new(Behavior.Hunt,180,512,10),
        ["cr_baby"]=new(Behavior.Hunt,175,1000,3),
        ["cr_bread"]=new(Behavior.Hunt,210,2048,5),
        ["cr_cute"]=new(Behavior.Predator,285,2000,25),
        ["cr_saw"]=new(Behavior.Saw,200,512,1),
        ["cr_melon"]=new(Behavior.Roll,108,350),
        ["cr_knight"]=new(Behavior.Watch,200,2048),
        ["it_cscanner"]=new(Behavior.Photograph,210,2048),
        ["cr_pigeon"]=new(Behavior.Follow,160,2048),
        ["cr_seagull"]=new(Behavior.Fly,512,820),
        ["cr_crow"]=new(Behavior.Fly,1024,820),
        ["cr_seagull2"]=new(Behavior.Fly,8192,1024)
    };
    public static bool IsBird(string s)=>s is "cr_seagull" or "cr_seagull2" or "cr_crow";
}

public sealed partial class Sea
{
    static float Norm(float x,float y)=>MathF.Sqrt(x*x+y*y);
    public static float Distance(WorldItem a,Seat b)=>Norm(Norm(a.X-b.X,a.Y-b.Y),a.Z-b.Z);
    public static bool Reach(WorldItem d,Seat s)=>d.Enabled && Distance(d,s)<=150;
    static float Gap(Device a,Device b)=>Norm(a.X-b.X,a.Y-b.Y);
    static float Deg(float angle)=>angle*(MathF.PI/180);
    static float SafeAxis(float x)=>Math.Clamp(x,-WaterMap.Limit+4,WaterMap.Limit-4);
    static float Surface(float x,float y)=>Pier(x,y)?WaterMap.Deck:0;
    public static bool IsGuarded(Device d)=>d.Brain?.Hp>0 &&
        (!Book.Get(d.Item).Carryable || Wildlife.IsBird(Book.Id(d.Item)) || Book.Id(d.Item) is "cr_dollar" or "cr_knight");
    static void Hurt(Seat seat,int damage)
    {
        int shield=Math.Min(seat.Armor,damage);
        seat.Armor-=shield;
        seat.Health-=damage-shield;
        if(seat.Health<=0){WaterMap.Spawn(seat,seat.SpawnIndex);seat.Returned=true;}
    }
    static void Revive(Device d)
    {
        d.Loose=true;
        d.Brain=new Mind{Hp=Book.Get(d.Item).HitPoints,AnchorX=d.X,AnchorY=d.Y,Heading=d.Id*2.399963f,Attack=.75f};
        d.Damage=0;
    }
    public bool Hatch(Profile owner,string item,Seat seat,int position=0)
    {
        if(!Wildlife.Kinds.TryGetValue(Book.Id(item),out var kind) || owner.Devices.Count>=32)return false;
        float yaw=Deg(seat.Yaw+((position+1)/2)*(position%2==1?-13:13));
        var x=SafeAxis(seat.X+MathF.Cos(yaw)*83);
        var y=SafeAxis(seat.Y+MathF.Sin(yaw)*83);
        SpawnAt(owner,item,x,y,kind);
        return true;
    }
    void SpawnAt(Profile owner,string item,float x,float y,Species kind)
    {
        var z=Surface(x,y);
        if(!Pier(x,y) && kind.Kind is Behavior.Swim or Behavior.Predator or Behavior.Saw) z=-11;
        if(kind.Kind is Behavior.Photograph or Behavior.Follow or Behavior.Fly) z+=45;
        var d=new Device{Id=Save.NextId++,Item=item,X=x,Y=y,Z=z};
        Revive(d);
        owner.Devices.Add(d);
    }
    public string Strike(Profile owner,Device d,int power)
    {
        var a=d.Brain;
        if(a==null || a.Hp==0 || power<=0 || !owner.Devices.Contains(d))return "目标已失效";
        a.Hp=Math.Max(0,a.Hp-power);
        if(a.Hp>0)
        {
            a.Heading+=MathF.PI;a.Timer=.35f;a.Action="受击";
            return $"{Book.Label(d.Item)}   剩余生命 {a.Hp}";
        }
        a.Action="倒下";a.Target="";d.Z=Surface(d.X,d.Y);
        foreach(string item in d.Contents)Give(owner,item);
        d.Contents.Clear();
        switch(Book.Id(d.Item))
        {
            case "it_cscanner":
                owner.Devices.Remove(d);Give(owner,"it_armor");
                for(int i=rng.Next(2,5);i>0;i--)Give(owner,"it_cmetal");
                return "僚机已拆解";
            case "cr_melon":
                owner.Devices.Remove(d);
                for(int i=rng.Next(4,7);i>0;i--) Give(owner,"it_melo");
                return "活西瓜已破裂";
        }
        return "已击败  "+Book.Label(d.Item)+"   E 拾取";
    }
    string Restore(Profile p,Device d,Seat seat)
    {
        if(d.Brain==null || d.Brain.Hp!=0 || !Reach(d,seat) || Book.Meter(d.Item)!=0)return "请靠近未烤制的生物遗体";
        int index=p.Bag.FindIndex(x=>Book.Id(x) is "it_defib" or "it_health" or "it_refill");
        if(index<0)return "需要除颤器、医疗包或补给品";
        if(Book.Id(p.Bag[index])!="it_defib" || rng.Next(100)==0)p.Bag.RemoveAt(index);
        Revive(d);
        return "已复活  "+Book.Label(d.Item);
    }
    void Animal(Profile owner,Device d,Seat[] people,float dt)
    {
        var a=d.Brain;
        if(a==null || a.Hp<=0 || !d.Enabled)return;
        string id=Book.Id(d.Item);
        var kind=Wildlife.Kinds[id];
        a.Time+=dt;a.Timer-=dt;a.Attack-=dt;
        bool water=!Pier(d.X,d.Y);
        Seat target=null;float nearest=kind.Radius;
        foreach(var p in people)
        {
            if(kind.Kind==Behavior.Predator && p.Z>=-2) continue;
            float dist=Distance(d,p);
            if(dist<nearest && Math.Abs(d.Z-p.Z)<kind.Radius){target=p;nearest=dist;}
        }
        a.Target=target?.Id??"";
        Device rival=null;
        if(id is "cr_baby" or "cr_bread")
        {
            foreach(var other in owner.Devices)
            {
                if(other==d || other.Brain?.Hp is not >0)continue;
                float gap=Range(d,other);
                if(gap>=nearest)continue;
                nearest=gap;rival=other;
            }
            if(rival!=null){target=null;a.Target="creature-"+rival.Id;}
        }
        float speed=kind.Speed,goalZ=Surface(d.X,d.Y);
        void Aim(float x,float y)=>a.Heading=MathF.Atan2(y-d.Y,x-d.X);
        void Wander(float seconds)
        {
            if(a.Timer>0)return;
            if(Norm(d.X-a.AnchorX,d.Y-a.AnchorY)>kind.Radius*.7f) Aim(a.AnchorX,a.AnchorY);
            else a.Heading+=(float)(rng.NextDouble()-.5)*4;
            a.Timer=seconds*(.5f+(float)rng.NextDouble());
        }
        switch(kind.Kind)
        {
            case Behavior.Swim:
            case Behavior.Saw:
                if(!water)
                {
                    a.Action="搁浅";speed=0;break;
                }
                Wander(1.8f);
                if(kind.Kind==Behavior.Swim && target!=null && nearest<66 && target.Z<0)
                {
                    Aim(target.X,target.Y);a.Heading+=MathF.PI;speed*=2;a.Action="躲避";
                }
                else a.Action=kind.Kind==Behavior.Saw?"旋转":"游动";
                goalZ=-18+9*MathF.Sin(a.Time*1.65f);
                break;
            case Behavior.Leap:
            case Behavior.Roll:
                bool roll=kind.Kind==Behavior.Roll;
                if(a.Vertical==0 && a.Timer<=0 && (roll || rng.Next(kind.Frequency)==0))
                {
                    if(target!=null && !roll)Aim(target.X,target.Y);else Wander(1);
                    a.Vertical=roll?65:kind.Speed*1.65f;
                    a.Timer=roll?.5f+(float)rng.NextDouble()*1.5f:.2f;
                }
                if(a.Vertical!=0)
                {
                    a.Action=roll?"滚动":"跃击";a.Vertical-=520*dt;
                    d.Z+=a.Vertical*dt;
                    if(d.Z<=goalZ){d.Z=goalZ;a.Vertical=0;}
                    goalZ=d.Z;
                }
                else{a.Action="停留";speed=0;}
                break;
            case Behavior.Predator:
            case Behavior.Hunt:
                if(rival!=null)
                {
                    a.Action="捕猎";Aim(rival.X,rival.Y);speed=Math.Min(speed,nearest/dt);
                    goalZ=rival.Z;
                    if(nearest<36 && a.Attack<=0)
                    {
                        Strike(owner,rival,id=="cr_baby"?rng.Next(1,4):kind.Damage);
                        a.Attack=.5f;
                    }
                }
                else if(target!=null)
                {
                    a.Action="追逐";Aim(target.X,target.Y);speed=Math.Min(speed,nearest/dt);
                    if(kind.Kind==Behavior.Predator)goalZ=Math.Min(-5,target.Z+23);
                    else goalZ=Math.Max(-45,target.Z+8);
                }
                else{a.Action="巡游";Wander(2);speed*=.28f;if(water)goalZ=-12;}
                break;
            case Behavior.Watch:
                speed=0;a.Action="静止";
                if(target!=null && nearest>64)
                {
                    float yaw=Deg(target.Yaw);
                    if((d.X-target.X)*MathF.Cos(yaw)+(d.Y-target.Y)*MathF.Sin(yaw)<0)
                    {Aim(target.X,target.Y);speed=Math.Min(kind.Speed,(nearest-64)/dt);a.Action="潜行";}
                }
                break;
            case Behavior.Fly:
            case Behavior.Photograph:
            case Behavior.Follow:
                bool scanner=kind.Kind==Behavior.Photograph;
                float angle=a.Time*(scanner?.35f:.8f)+d.Id;
                float centerX=target?.X??a.AnchorX,centerY=target?.Y??a.AnchorY;
                float radius=kind.Kind==Behavior.Fly?124:scanner?84:54;
                float x=centerX+MathF.Cos(angle)*radius,y=centerY+MathF.Sin(angle)*radius;
                Aim(x,y);speed=Math.Min(speed,Norm(x-d.X,y-d.Y)/dt);
                goalZ=Math.Max(0,target?.Z??0)+(scanner?88:kind.Kind==Behavior.Fly?70:56)+8*MathF.Sin(3*angle);
                a.Action=target==null?"盘旋":"跟随";
                if(kind.Kind==Behavior.Fly)
                {
                    var guard=owner.Devices.FirstOrDefault(v=>!v.Loose && v.Enabled && (v.Item is "it_nobird" or "it_nobird2" or "it_antibird") && Gap(v,d)<300);
                    if(guard!=null)
                    {
                        if(guard.Item=="it_antibird")owner.Devices.Remove(guard);
                        Strike(owner,d,a.Hp);return;
                    }
                    if(d.Contents.Count==0)
                    {
                        var loot=owner.Devices.Where(v=>v.Loose && v.Brain==null && Gap(d,v)<kind.Radius)
                            .OrderByDescending(v=>id=="cr_crow"?Book.Get(v.Item).Rarity:0).ThenBy(v=>Gap(d,v)).FirstOrDefault();
                        if(loot!=null)
                        {
                            Aim(loot.X,loot.Y);goalZ=loot.Z+4;speed=Math.Min(kind.Speed,Gap(d,loot)/dt);a.Action="俯冲";
                            if(Gap(d,loot)<20 && Math.Abs(loot.Z-d.Z)<24)
                            {
                                owner.Devices.Remove(loot);d.Contents.Add(loot.Item);
                            }
                        }
                    }
                    else a.Action="携物盘旋";
                }
                if(scanner && target!=null && nearest<=256 && a.Attack<=0)
                {
                    a.Attack=rng.Next(5,11);target.Flash=.38f;a.Action="拍照";
                }
                break;
        }
        float nx=SafeAxis(d.X+speed*MathF.Cos(a.Heading)*dt),ny=SafeAxis(d.Y+speed*MathF.Sin(a.Heading)*dt);
        bool aquatic=kind.Kind is Behavior.Swim or Behavior.Saw or Behavior.Predator;
        if(aquatic && water && Pier(nx,ny)){a.Heading+=MathF.PI;a.Timer=.3f;}
        else {d.X=nx;d.Y=ny;}
        d.Z+=Math.Clamp(goalZ-d.Z,-dt*180,dt*180);
        if(Pier(d.X,d.Y) && d.Z<WaterMap.Deck)d.Z=WaterMap.Deck;
        if(kind.Damage==0 || a.Attack>0 || target==null || Distance(d,target)>36 || Math.Abs(target.Z-d.Z)>58)return;
        if(kind.Kind==Behavior.Leap && a.Vertical==0 || aquatic && target.Z>=0)return;
        Hurt(target,id=="cr_baby"?rng.Next(1,4):kind.Damage);
        a.Action="攻击";a.Attack=id=="cr_saw"?.15f:id=="cr_cute"?.75f:.5f;
    }
    public void Simulate(Seat[] people,float seconds)
    {
        if(people.Length==0 || seconds<=0)return;
        foreach(var s in people)
        {
            s.Flash=Math.Max(0,s.Flash-seconds);s.Swing=Math.Max(0,s.Swing-seconds);
        }
        foreach(var seat in people)
        {
            if(!Save.Players.TryGetValue(seat.Id,out var owner))continue;
            foreach(var d in owner.Devices.ToArray())
                if(d.Brain!=null)Animal(owner,d,people,seconds);
        }
        SimulateTools(people,seconds);
    }
}
