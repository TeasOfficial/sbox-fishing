namespace Fishing;

// A frame carries only the visible part of a line. Deep catches stay unknown without sonar.
public enum Pull { Empty, Drift, Weight, Small, Strong, Rare, Fierce }
public sealed class LinePose
{
    public float X {get;set;}
    public float Y {get;set;}
    public float Z {get;set;}
    public float Depth {get;set;}
    public float Length {get;set;}
    public float Tension {get;set;}
    public float Energy {get;set;}
    public float Splash {get;set;}
    public Pull Load {get;set;}
    public bool Run {get;set;}
    public bool Warn {get;set;}
    public bool Gone {get;set;}
    public string Visible {get;set;}="";
}

internal sealed class TackleLine
{
    public readonly LinePose View=new();
    public int Index;
    public float StartX,StartY,StartZ,TargetX,TargetY,Scan,Wait,Time,Power,Speed;
    public Bite Hit;
    public string Bonus="";
    public void Release()
    {
        Hit=null;Bonus="";Power=Wait=Time=0;
        View.Load=Pull.Empty;View.Visible="";View.Tension=View.Energy=0;
        View.Warn=View.Run=false;
    }
    public void Attach(Bite made)
    {
        Hit=made;Time=0;View.Splash=0;
        string id=Book.Id(made.Item);
        var d=Book.Get(id);
        float size=d.Type=="Creature"?Book.Size(made.Item):1;
        View.Load=id switch
        {
            "cr_cute" or "cr_saw" or "cr_crab3" or "cr_bread" or "cr_dollar" or "cr_baby"=>Pull.Fierce,
            "cr_perch2" or "cr_seagull2" or "it_cscanner"=>Pull.Rare,
            "cr_perch" or "cr_knight" or "cr_crab2"=>Pull.Strong,
            "it_car" or "it_rock" or "it_vault" or "it_cthumper" or "it_stove5"=>Pull.Weight,
            _ when d.Type=="Creature"=>size>=1.4f?Pull.Strong:Pull.Small,
            _=>Pull.Drift
        };
        float strength=View.Load switch
        {
            Pull.Small=>.25f,Pull.Strong=>.67f,Pull.Rare=>.87f,Pull.Fierce=>.98f,_=>0
        };
        Power=Math.Clamp(strength*(.74f+.26f*size),0,1.13f);
        View.Energy=Power>0?1:0;
    }
}

public sealed partial class Sea
{
    // Keep the sight and the host on the same fan. Narrow the spread near a pier or map edge.
    public static Cast AimHook(Seat s,float yaw,float pitch,int index)
    {
        var center=Aim(s,yaw,pitch);
        if(!center.Open || s.Hooks==1)return center;
        float step=Math.Clamp(1100/Math.Max(1,center.Reach),1.4f,9);
        float middle=(s.Hooks-1)*.5f;
        // Shrink the entire fan together. Clamping each side separately can stack two hooks.
        for(int n=0;n<12;n++,step*=.5f)
        {
            bool clear=true;
            for(int k=0;k<s.Hooks;k++)
                if(!Aim(s,yaw+(k-middle)*step,pitch).Open){clear=false;break;}
            if(clear)return Aim(s,yaw+(index-middle)*step,pitch);
        }
        return center;
    }
    static void Launch(Rod rod,Cast cast)
    {
        var s=rod.Pose;
        rod.CastLength=s.Length;rod.Duration=cast.FlightTime;rod.Fly=0;
        float start=Math.Min(.85f,84*s.RodScale*MathF.Cos(Deg(s.Pitch))/Math.Max(.01f,cast.Reach));
        for(int i=0;i<s.Hooks;i++)
        {
            var target=AimHook(s,s.Yaw,s.Pitch,i);
            var track=new TackleLine{Index=i,TargetX=target.X,TargetY=target.Y,
                StartX=s.X+(cast.X-s.X)*start,StartY=s.Y+(cast.Y-s.Y)*start,StartZ=cast.Z};
            rod.Tracks.Add(track);s.Lines.Add(track.View);
            track.View.Length=s.Length;
        }
        s.Stage=2;
        Flight(rod,0);
    }
    static void Flight(Rod rod,float dt)
    {
        var s=rod.Pose;
        float t=s.Flight=Math.Min(1,(rod.Fly+=dt)/rod.Duration);
        foreach(var l in rod.Tracks)
        {
            var v=l.View;
            v.X=l.StartX+(l.TargetX-l.StartX)*t;
            v.Y=l.StartY+(l.TargetY-l.StartY)*t;
            v.Z=1+(l.StartZ-1)*(1-t)+310*rod.Duration*rod.Duration*t*(1-t);
        }
        var center=s.Lines[s.Hooks/2];
        s.FloatX=center.X;s.FloatY=center.Y;s.FloatZ=center.Z;
        if(t>=1)s.Stage=3;
    }

    static void Struggle(TackleLine l,Seat s,float dt,float reel,bool fast,float resilience,float castLength)
    {
        var v=l.View;
        float dx=s.X-v.X,dy=s.Y-v.Y;
        float dist=Norm(dx,dy),initial=v.Length;
        bool winding=reel<0,paying=reel>0;
        float effort=winding?(fast?2:1):0,load=0;
        float resistance=v.Load==Pull.Weight?.38f:1;
        if(l.Hit!=null)
        {
            l.Time+=dt;
            if(v.Load==Pull.Weight) load=winding?(fast?.48f:.135f):0;
            else if(l.Power>0 && v.Energy>0)
            {
                // Wind-up, burst and recovery. Threat scales with species, rolled size and fatigue.
                float cycle=3.8f-1.1f*l.Power;
                float phase=(l.Time+l.Index*.13f)%cycle;
                bool strong=l.Power>.5f;
                v.Warn=strong && phase>=.42f && phase<1.12f;
                bool burst=strong && phase>=1.12f && phase<1.12f+.92f*l.Power;
                if(burst && !v.Run)v.Splash=0;
                v.Run=burst;
                float power=l.Power*(.58f+.42f*v.Energy);
                float fatigue=(winding?.17f+.035f*effort:paying?.052f:.018f)+(burst?.135f:0);
                v.Energy=Math.Max(0,v.Energy-dt*fatigue/Math.Max(.38f,l.Power*1.48f));
                float drag=strong?Math.Clamp(.91f-power*.8f,.12f,.65f):.84f;
                resistance=burst?.04f:drag;
                if(strong && winding)reel=Math.Max(reel,-(fast?290:158));
                load=winding?power*(fast?.83f:strong?.23f:.55f):0;
                if(burst)load+=power*(winding?.96f:paying?-.55f:.10f);
                if(!winding)load-=paying?.5f:.24f;
                // A fish can take line from the clutch, never beyond the equipped spool.
                float run=burst?Math.Min(s.LineLimit-v.Length,dt*64*power):0;
                v.Length+=run;
                if(dist>1 && v.Depth>0 && !Pier(v.X,v.Y))
                {
                    float side=MathF.Sin(l.Time*4+l.Index*1.3f)*dt*power*(burst?38:18)*(s.Hooks>1?.56f:1);
                    float away=run*.66f;
                    float x=v.X+(-dx*away+dy*side)/dist,y=v.Y+(-dy*away-dx*side)/dist;
                    if(WaterMap.Ocean(x,y)){v.X=x;v.Y=y;}
                }
                if(v.Energy==0)v.Run=v.Warn=false;
            }
            else if(!winding)load=paying?-.6f:-.32f;
        }
        float was=v.Length;
        v.Length=Math.Clamp(was+reel*dt*(winding?resistance:1),0,s.LineLimit);
        // A live, powerful fish must tire before it will clear the lip of the pier.
        if(winding && l.Power>.5f && v.Energy>0)v.Length=Math.Max(v.Length,Math.Min(was,Math.Min(110,castLength*.65f)));
        l.Speed=(v.Length-initial)/dt;
        float ratio=was>0 && winding?v.Length/was:1;
        v.X=s.X+(v.X-s.X)*ratio;v.Y=s.Y+(v.Y-s.Y)*ratio;
        float extension=Norm(s.X-v.X,s.Y-v.Y)-(84*s.RodScale+v.Length*2/3+4);
        if(extension>0)load+=Math.Min(2.35f,.65f+extension*.015f);
        float change=load>0?load/resilience:load;
        v.Tension=Math.Clamp(v.Tension+dt*(change-.07f),0,1);
    }

    bool Fish(Profile p,Rod rod,float dt,float reel,bool fast)
    {
        var s=rod.Pose;
        float resilience=1+.25f*Math.Clamp(Skill(p,3),0,100);
        TackleLine focus=null;
        int live=0,secured=0;
        s.LineSpeed=s.Tension=s.Length=0;
        foreach(var track in rod.Tracks)
        {
            var v=track.View;
            if(v.Gone){if(track.Hit!=null)secured++;continue;}
            v.Splash=Math.Min(2,v.Splash+dt);
            Struggle(track,s,dt,reel,fast,resilience,rod.CastLength);
            if(v.Tension>=1 || v.Length<=0 && reel<0)
            {
                v.Gone=true;
                if(v.Tension>=1)
                {
                    track.Release();s.Sonar="";
                    rod.Note=$"第 {track.Index+1} 钩的鱼线拉断了";
                }
                else if(track.Hit!=null)secured++;
                if(rod.Threat==track){rod.Threat=null;rod.Bird="";s.Gull=0;}
                continue;
            }
            float lift=Math.Clamp(1-v.Length/Math.Clamp(rod.CastLength*.5f,1,65),0,1);
            bool ashore=Pier(v.X,v.Y);
            v.Z=Math.Max(ashore?8:1,1+lift*48);
            float floor=FloorAt(v.X,v.Y);
            float depth=ashore?0:Math.Clamp(v.Length/3-lift*48,0,floor);
            v.Depth=Math.Min(depth,v.Depth+dt*105);
            if(track.Hit==null && reel>=0 && v.Depth>=3 && s.Z>=-46 && WaterMap.Ocean(v.X,v.Y))
                Scan(p,rod,track,dt,floor);
            if(track.Hit!=null)
            {
                live++;
                v.Visible=v.Depth<8 || v.Run && v.Splash<.5f?track.Hit.Item:"";
            }
            if(focus==null || Priority(v)>Priority(focus.View))focus=track;
            s.Length=Math.Max(s.Length,v.Length);
            s.Tension=Math.Max(s.Tension,v.Tension);
            if(Math.Abs(track.Speed)>Math.Abs(s.LineSpeed))s.LineSpeed=track.Speed;
        }
        if(focus==null)return Land(p,rod);
        s.Focus=focus.Index;s.Depth=focus.View.Depth;
        s.FloatX=focus.View.X;s.FloatY=focus.View.Y;s.FloatZ=focus.View.Z;
        s.Bites=live+secured;s.Stage=s.Bites>0?4:3;
        return false;

        static float Priority(LinePose v)=>(v.Load==Pull.Empty?0:1)+(v.Run?2:v.Warn?1:0)+v.Tension;
    }

    bool Land(Profile p,Rod rod)
    {
        var s=rod.Pose;
        var result=new List<string>();
        int position=0;
        bool practice=s.Drill>0;
        void Deliver(string item)
        {
            result.Add(item);
            if(practice)return;
            CatchItem(p,item);
            if(!Hatch(p,item,s,position))Give(p,item);
            else position++;
        }
        foreach(var t in rod.Tracks)
        {
            if(t.Hit==null)continue;
            if(!practice)Experience(p,t.Hit.Exp);
            Deliver(t.Hit.Item);
            if(t.Bonus!="")Deliver(t.Bonus);
        }
        if(result.Count>0)
        {
            s.Display=result.OrderByDescending(x=>Book.Get(x).Rarity).First();rod.Show=3.5f;
            rod.Note=(practice?"练习完成  ":"收获  ")+string.Join(" · ",result.Select(Book.Label))
                +(practice?"  ·  无奖励":position>0?"  ·  靠近按 E 拾取":p.Bag.Count>=20?"  余物转临时仓":"");
        }
        else if(!rod.Note.Contains("拉断"))rod.Note="已收竿";
        rod.Clear();
        return !practice && result.Count>0;
    }

    void Scan(Profile p,Rod rod,TackleLine line,float dt,float floor)
    {
        var s=rod.Pose;
        var v=line.View;
        line.Wait+=dt;
        if((line.Scan+=dt)<.1f)return;
        line.Scan-=.1f;
        if(s.Drill>0)
        {
            if(line.Wait<1.25f+line.Index*.22f)return;
            var item=s.Drill switch
            {
                1=>"cr_perch2|1.3|0",2=>"cr_cute|1.2|0",
                _=>line.Index switch{0=>"cr_gold|0.8|0",1=>"it_wood",2=>"cr_fish|1.2|0",
                    3=>"cr_perch|1.1|0",4=>"it_rock",_=>"cr_fish2|0.9|0"}
            };
            line.Attach(new Bite(item,0));
            rod.Note="练习上钩！按住右键收线";
            return;
        }
        bool starter=BeginnerBait(p.Bait) && ChairAllows(s.Chair,1);
        bool first=starter && p.TCatch==0 && s.Hooks==1 && s.Chair==0;
        if(first && line.Wait<2.2f)return;
        bool fed=false,cloud=false;
        foreach(var device in Nearby(v.X,v.Y,96))
        {
            fed|=device.Item=="it_fishfeed" && device.Due>Now;
            cloud|=device.Item=="it_rainstone";
        }
        Bite Try()=>Roll(p,p.Bait,v.Depth*.01905f,v.Depth>=floor-.5f,false,fed,cloud,s.Chair,s.Efficiency);
        var hit=first?new Bite("cr_fish|1.0|0",15):Try();
        if(hit!=null && !first)
        {
            int rarity=Book.Get(hit.Item).Rarity;
            bool better=(Hour<4||Hour>=20.5f)&&rarity<4;
            if(better || Weather==2 && rarity>=4 && rng.Next(2)==0)
            {
                var alt=Try();
                if(alt!=null && (better?Book.Get(alt.Item).Rarity>rarity:Book.Get(alt.Item).Rarity<rarity))hit=alt;
            }
        }
        // Supplemental shallow fish only after a miss. Never replace a hit or a forced/automated roll.
        if(hit==null && starter && v.Depth*.01905f<=3)
        {
            int interval=string.IsNullOrEmpty(p.Bait)?105:Book.Id(p.Bait)=="ba_junk"?78:54;
            if(rng.NextDouble()<Probability(interval,Efficiency(p,fed,cloud,s.Chair,s.Efficiency)))
            {
                int pick=rng.Next(100);
                bool perch=pick>=94 && interval==54 && ChairAllows(s.Chair,3);
                hit=new Bite(perch?"cr_perch":pick>=66?"cr_gold":"cr_fish",perch?20:12);
            }
        }
        if(hit==null)return;
        line.Attach(new Bite(Make(hit.Item),hit.Exp));
        if(s.Chair!=5 && (s.Chair!=3 || rng.Next(2)==0))p.Bait=Consume(p.Bait,fed);
        rod.Note="上钩了！按住右键收线";
        if(Nearby(s.X,s.Y,300).Any(d=>d.Item=="it_phone"))
            s.Sonar=string.Join(" · ",rod.Catch.Select(x=>Book.Label(x.Item)));
        if(first || rod.Threat!=null || rod.Tracks.Any(t=>t!=line && t.Hit!=null) || rng.Next(100)>=10
            || Book.Id(hit.Item) is "cr_crow" or "cr_seagull" or "cr_seagull2" or "cr_pigeon")return;
        var shield=Nearby(s.X,s.Y,300).FirstOrDefault(x=>x.Item is "it_antibird" or "it_nobird" or "it_nobird2" || x.Item=="it_tesla" && x.Power>0);
        if(shield==null)
        {
            rod.Threat=line;
            rod.Bird=Book.Get(hit.Item).Rarity>=3 && rng.Next(3)==0?(rng.Next(50)==0?"cr_seagull2":"cr_crow"):"cr_seagull";
            s.Gull=4;
            rod.Note="飞鸟来袭！按 R 击退或尽快收线";
        }
        else if(shield.Item=="it_tesla")shield.Power--;
        else if(shield.Item=="it_antibird")
            foreach(var owner in ActiveProfiles())owner.Devices.Remove(shield);
    }
}
