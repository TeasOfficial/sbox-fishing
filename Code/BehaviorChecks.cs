namespace Fishing;

public static class BehaviorChecks
{
    static void Tackle(Action<bool,string> check)
    {
        var sea=new Sea(new SaveGame(),1800000000,401);
        var p=sea.Join("cast","angler");
        var rod=new Rod();
        var s=rod.Pose;
        void Advance(int ticks)
        {
            for(int i=0;i<ticks;i++){rod.InputAge=0;sea.Step(p,rod,.02f);}
        }
        bool Close(float a,float b)=>Math.Abs(a-b)<.002f;
        s.X=735;s.Z=1;
        sea.Control(p,rod,"charge");
        check(Close(s.Charge,.1f) && s.Hooks==1 && Close(s.RodScale,.5f),"starter rod and charge");
        Advance(10);float delta=s.Charge-.1f;
        s.Fast=true;Advance(10);
        check(Close(s.Charge,.1f+3*delta),"shift doubles charge");
        sea.Act("cast",rod,"fastreel");
        Advance(10);
        check(Close(s.Charge,.1f+4*delta) && p.FastReel && s.Fast,"inverted reel keeps sprint");
        check(Store.Decode(Sandbox.Json.Serialize(sea.Save)).Players["cast"].FastReel,"fast reel preference saved");
        sea.Act("cast",rod,"fastreel");
        s.Fast=false;Advance(40);
        var level=Sea.Aim(s,0,0);
        var low=Sea.Aim(s,0,48);
        var high=Sea.Aim(s,0,-22);
        check(level.Open && level.Reach>low.Reach && high.FlightTime>level.FlightTime,"pitch affects arc and reach");
        check(!Sea.Aim(s,180,0).Open && !Sea.Aim(s,0,85).Open,"invalid cast preview");
        s.Pitch=85;sea.Control(p,rod,"throw");
        check(s.Stage==0 && p.TCatch==0 && s.Length==0,"invalid cast costs nothing");
        s.X=772;s.Pitch=0;
        sea.Control(p,rod,"charge");sea.Control(p,rod,"throw");Advance(50);
        check(s.Stage>=3 && Close(s.Length,21) && Close(s.Depth,7),"tap cast near shore");
        sea.Control(p,rod,"reset");
        s.X=735;p.Bait="ba_forcedgold|5";
        sea.Control(p,rod,"charge");s.Charge=.6f;
        var plan=Sea.Aim(s,s.Yaw,s.Pitch);
        sea.Control(p,rod,"throw");Advance(50);
        check(s.Stage==4 && Close(s.FloatX,plan.X) && Close(s.FloatY,plan.Y) && Close(s.Depth,42),"preview matches actual splash");
        float paid=s.Length;
        Advance(10);check(Close(paid,s.Length) && Close(s.Depth,42),"no idle payout");
        rod.Pay=true;Advance(5);check(Close(s.Length-paid,16.2f),"payout 1.5 times reel");
        rod.SetReel(true);Advance(5);check(Close(s.Length-paid,21.6f),"combined buttons pay half speed");
        rod.Pay=false;s.Fast=true;Advance(5);
        check(Close(s.Length,paid) && s.FloatX<plan.X && s.Stage==4 && p.TCatch==0,"fast wind moves float before landing");
        rod.SetReel(false);Advance(5);
        paid=s.Length;Advance(5);
        check(!rod.Wind && Close(paid,s.Length),"released pulse stops");
        rod.Pay=true;Advance(20);
        check(Close(s.Length,210) && s.LineSpeed==0,"line capped and reel silent");
        rod.Pay=false;s.Fast=false;rod.SetReel(true);
        for(int i=0;i<120 && s.Stage>0;i++)Advance(1);
        check(s.Stage==0 && p.TCatch==1 && s.LineSpeed==0 && s.Bites==0,"one landing, clean reset");
        p.Up[0]=10;p.Up[1]=1;p.Up[2]=1;p.Up[6]=5;
        sea.Control(p,rod,"charge");
        check(Close(s.RodScale,.75f) && Close(s.LineLimit,300) && s.Hooks==6,"upgraded rig");
        s.Charge=1;p.Bait="ba_forcedgold|5";sea.Control(p,rod,"throw");Advance(55);
        s.X=450;Advance(45);
        check(s.Stage==0 && rod.Catch.Count==0 && p.TCatch==1 && rod.Note.Contains("拉断"),"loaded line snaps when overstretched");
    }
    static void Gait(Action<bool,string> check)
    {
        int Count(int hz,float speed,bool duck=false)
        {
            var feet=new Footfalls();
            int n=0;
            for(int i=0;i<3*hz;i++)
            {
                int step=feet.Advance(speed/hz,speed,0,true,false,duck);
                if(step<0)continue;
                if(step!=n%2)throw new Exception("footstep order");
                n++;
            }
            return n;
        }
        int walk=Count(50,110),run=Count(50,320);
        check(walk>=5 && run>walk && Count(50,62,true)<walk,"walk, sprint and crouch cadence");
        check(walk==Count(30,110) && walk==Count(144,110),"steps independent of render frequency");
        var f=new Footfalls();
        check(f.Advance(10,0,0,true,false,false)<0 && f.Advance(0,300,0,true,false,false)<0,"no sliding or wall footsteps");
        check(f.Advance(65,120,-240,false,false,false)<0 && f.Advance(0,0,0,true,false,false)==2 &&
            f.Advance(0,0,0,true,false,false)<0,"one hard landing");
        check(f.Advance(78,180,-300,false,true,false)<0 && f.Advance(0,0,0,true,false,false)<0,"swimming cancels landing");
        check(f.Advance(680,220,0,true,false,false)<0,"silent teleport");
    }

    public static void Run(Action<bool,string> check)
    {
        Tackle(check);
        Gait(check);
        var sea=new Sea(new SaveGame(),1800000000,251);
        var p=sea.Join("host","host");
        var r=new Rod();var s=r.Pose;s.Id="host";
        var people=new[]{s};
        string Act(string op,int i=0,int n=0)=>sea.Act(s.Id,r,op,i,n);
        var initial=p.Bag.ToArray();
        Act("swap",0,1);
        check(p.Bag.SequenceEqual(initial.Reverse()),"reorder backpack keeps encoded items");
        Act("swap",1,20);Act("swap",-1,0);Act("swap",1,-1);
        check(p.Bag.SequenceEqual(initial.Reverse()),"ignore out of bounds backpack moves");
        Act("swap",1,0);
        check(p.Bag.SequenceEqual(initial),"backpack order restored");
        void RunTicks(int n){for(int t=0;t<n;t++)sea.Simulate(people,.1f);}
        void Reset(float x=0)
        {
            p.Devices.Clear();p.Bag.Clear();p.Temp.Clear();
            r.Clear();s.X=x;s.Y=0;s.Z=1;s.Health=100;s.Armor=0;s.Yaw=0;s.Swing=s.Lift=s.Flash=0;
            s.Chair=s.Efficiency=0;p.Last=sea.Now;
        }
        Device Put(string id,string action="use")
        {
            p.Bag.Insert(0,sea.Make(id));int next=sea.Save.NextId;
            var response=Act(action);
            var d=p.Devices.FirstOrDefault(v=>v.Id==next);
            if(d==null)throw new Exception("Placement "+id+" "+response);
            return d;
        }
        void Feed(Device d,string item){p.Bag.Insert(0,item);Act("put",d.Id);}
        check(WaterMap.Starts.Length==30 && WaterMap.Slabs.Length==21 && WaterMap.Bed==21183,"gm_water brush counts");
        for(int j=0;j<WaterMap.Starts.Length;j++)
        {
            WaterMap.Spawn(s,j);check(Sea.Pier(s.X,s.Y) && s.Z==2 && s.Health==100 && s.Oxygen==100,"spawn "+j);
        }
        check(Sea.Pier(775,0) && Sea.Pier(720,500) && WaterMap.Ocean(510,320) && !WaterMap.Ocean(15104,0),"fork and edge");
        Reset(781);s.Z=-88;r.MoveX=-1;r.InputAge=0;sea.Step(p,r,.02f);
        check(s.X==781 && s.Z==-88 && s.Oxygen<100,"domain reads oxygen without moving the physics body");
        s.Z=-155;sea.Step(p,r,.02f);r.MoveX=0;
        check(s.X==781 && s.Z==-155,"no second integration while submerged");
        Reset(735);p.Bag.Add("it_wood");Act("drop");
        check(p.Bag.Count==0 && p.Devices.Count==0,"water destroys flagged loose items");
        Put("it_coal","drop");check(p.Devices.Count==1,"ordinary drop retained");
        Reset(845);s.Z=-200;s.Oxygen=.01f;s.SpawnIndex=17;sea.Step(p,r,.02f);
        check(s.Oxygen==100 && s.X==WaterMap.Starts[17].X && s.Y==WaterMap.Starts[17].Y,"return to original spawn");
        Reset(735);
        sea.Control(p,r,"charge");s.Charge=1;sea.Control(p,r,"throw");
        for(int i=0;i<50;i++)sea.Step(p,r,.02f);
        r.Tracks.Single().Attach(new Bite("cr_fish|1.0|0",1));
        s.Lines.Single().Length=.3f;r.Wind=true;r.InputAge=0;
        check(sea.Step(p,r,.02f) && p.Devices.Single().Brain.Hp==25 && p.TCatch==1 && p.Bag.Count==0,"living catch");
        Act("pickup",p.Devices.Single().Id);Act("release");check(p.TCatch==1 && p.Bag.Count==0,"release never awards catch");
        check(Wildlife.Kinds.Keys.OrderBy(x=>x).SequenceEqual(Book.Data.Items.Values.Where(x=>x.Type=="Creature").Select(x=>x.Id).OrderBy(x=>x)),"all species");
        foreach(var entry in Wildlife.Kinds)
        {
            Reset(1000);
            string id=entry.Key;
            var d=Put(id,"release");
            int hp=Book.Get(id).HitPoints;
            check(d.Brain.Hp==hp && hp>0 && p.Bag.Count==0,id+" live");
            float x=d.X;
            RunTicks(10);
            check(d.Brain.Time>=.99f && d.Brain.Action!="出现" && float.IsFinite(d.X+d.Y+d.Z),id+" decision");
            if(entry.Value.Kind==Behavior.Swim)check(d.Z<0 && x!=d.X,id+" swims");
            if(entry.Value.Kind==Behavior.Watch)
            {
                check(x==d.X,id+" watched");s.Yaw=180;RunTicks(2);check(d.X<x,id+" stalks");
            }
            if(entry.Value.Kind==Behavior.Photograph)check(s.Flash>0,"scanner flash");
            if(entry.Value.Kind==Behavior.Predator)
            {
                check(s.Health==100 && d.Brain.Target=="","ignores dry target");
                s.Z=-22;s.Armor=15;RunTicks(6);check(s.Health==90 && s.Armor==0,"shark and armor");
            }
            var saved=Store.Decode(Sandbox.Json.Serialize(sea.Save)).Players["host"].Devices.Single();
            check(saved.Brain.Hp==hp && saved.Brain.Action==d.Brain.Action && saved.Id==d.Id,id+" persisted");
            if(Sea.IsGuarded(d))
            {
                Act("pickup",d.Id);Act("recall",d.Id);
                check(p.Devices.Contains(d),id+" protected");
            }
            sea.Strike(p,d,hp);
            int count=p.Bag.Count;
            sea.Strike(p,d,1);
            check(d.Brain.Hp==0 && p.Bag.Count==count,id+" dies once");
            if(id=="it_cscanner" || id=="cr_melon")
            {
                check(!p.Devices.Contains(d) && count>=3,id+" death loot");
                continue;
            }
            s.X=d.X;s.Y=d.Y;s.Z=d.Z;
            Act("revive",d.Id);check(d.Brain.Hp==0,id+" revival needs tool");
            p.Bag.Add("it_health");Act("revive",d.Id);
            check(d.Brain.Hp==hp && p.Bag.Count==0,id+" revive once");
        }
        Reset();
        var gull=Put("cr_seagull","release");Put("it_wood","drop");RunTicks(6);
        check(p.Devices.Count==1 && gull.Contents.Single()=="it_wood","bird swoop");
        Act("recall",gull.Id);Act("pickup",gull.Id);
        check(p.Devices.Contains(gull) && p.Bag.Count==0,"bird must be defeated");
        var view=Sandbox.Json.Serialize(Sight.From(gull));
        check(!view.Contains("it_wood") && !view.Contains("AnchorX"),"private cargo");
        Put("it_antibird");RunTicks(1);
        check(p.Devices.Count==1 && gull.Brain.Hp==0 && p.Bag.Single()=="it_wood","repel and return");
        Reset();
        var bread=Put("cr_bread","release");var fish=Put("cr_fish","release");RunTicks(9);
        check(fish.Brain.Hp==20 && bread.Brain.Action=="捕猎","living bread hunts nearby animals");
        Reset();
        var crow=Put("cr_crow","release");Put("it_wood","drop");Put("it_goldbar","drop");RunTicks(5);
        check(crow.Contents.Single()=="it_goldbar","crow prefers rare items");
        Reset();
        var corpse=Put("cr_fish","drop");s.Z=-600;Act("pickup",corpse.Id);
        check(corpse.Brain.Hp==0 && p.Devices.Contains(corpse),"dead drop and vertical reach");
        s.Z=1;p.Bag.Add("it_defib");Act("revive",corpse.Id);
        check(corpse.Brain.Hp>0,"defib");
        Reset();
        for(int i=0;i<32;i++)Put("it_wood","drop");
        p.Bag.Add("cr_fish|1.0|0");Act("release");
        check(p.Devices.Count==32 && p.Bag.Count==1,"cap conserves inventory");
        Reset();
        var pot=Put("it_pot");Feed(pot,"it_coal");Feed(pot,"it_coal");
        Act("activate",pot.Id);Act("recall",pot.Id);Act("take",pot.Id);
        check(pot.Contents.Count==2 && p.Bag.Count==0 && Sea.Busy(pot),"alchemy locks ingredients");
        RunTicks(52);Act("take",pot.Id);Act("take",pot.Id);
        check(p.Bag.Count==1 && p.Bag[0]=="it_coal","alchemy threshold");
        Reset();
        var junk=Put("it_junku");Feed(junk,"it_coal");var fruit=Put("it_orangebox");
        sea.Clock(sea.Now+119);RunTicks(1);
        check(fruit.Contents.Count==0 && junk.Contents.Single()=="it_junk","recycle");
        sea.Clock(sea.Now+1);RunTicks(2);
        check(fruit.Contents.Single()=="it_orange|0","orange timer");
        Reset();
        var camp=Put("it_campfire");Feed(camp,"cr_fish|1.4|0");RunTicks(10);
        check(Book.Meter(camp.Contents[0])==0,"no fire without fuel");
        Feed(camp,"it_wood");RunTicks(10);Act("toggle",camp.Id);RunTicks(10);
        check(camp.Fuel>18 && camp.Fuel<20 && camp.Contents[0]=="cr_fish|1.4|30","campfire size, fuel, pause");
        Reset();
        var stove=Put("it_stove4");Act("activate",stove.Id);Feed(stove,"it_wood");
        RunTicks(30);check(stove.Power==10 && Book.Meter(stove.Contents.Single())<0,"burnt");
        foreach(string id in new[]{"it_stove5","it_microwave"})
        {
            Reset();var oven=Put(id);Feed(oven,"it_wood");RunTicks(150);
            check(Book.Meter(oven.Contents.Single())==1 && !oven.Enabled,id+" stops at peak");
        }
        Reset();
        var fire=Put("it_runefire");var wood=Put("it_wood","drop");RunTicks(1);
        check(Book.Meter(wood.Item)>0,"rune heats nearby");
        Put("it_runeice");RunTicks(1);check(p.Devices.Single()==wood,"opposed runes");

        foreach(var weapon in Sea.Weapons)
        {
            Reset();var shark=Put("cr_cute","release");
            p.Ammo=5;p.Bag.Add(weapon.Key);Act("use");int hp=shark.Brain.Hp;
            Act("use");check(shark.Brain.Hp==hp && (hp<300 || weapon.Key=="it_firearm1" || weapon.Key=="it_chemical"),"cooldown "+weapon.Key);
        }
        foreach(string id in new[]{"it_pturre1","it_pturre2","it_cturret","it_tesla","it_ccore","it_cthumper","it_chopper","it_cheli","it_car","it_mine1","it_mine2","it_grenade","it_flashbang","it_bomb1","it_bomb2","it_combine","it_propane","it_pipebomb"})
        {
            Reset();var dummy=Put("cr_knight","release");var device=Put(id);
            if(id=="it_tesla")
            {
                RunTicks(1);check(dummy.Brain.Hp==128,"unpowered coil");
                Feed(device,"it_armor");RunTicks(1);check(device.Power==2,"coil charge");
            }
            if(Sea.Busy(device)){Act("recall",device.Id);check(p.Devices.Contains(device),"fuse "+id);}
            RunTicks(55);
            check(id=="it_cthumper"?dummy.X>100:dummy.Brain.Hp<128,id+" targeting");
            if(id=="it_flashbang")check(s.Flash>0,"flashbang fades");
        }
        Reset();
        var jump=Put("it_jumppad");s.X=jump.X;RunTicks(1);
        check(s.Lift==512,"jump pad queues a launch for the native motor");
        sea.Step(p,r,.02f);
        check(s.Z==WaterMap.Deck && s.Lift==512,"fishing ticks leave physical impulses for the controller");
        Reset();
        s.Health=35;Act("activate",Put("it_bust").Id);
        check(s.Health==100,"bust heal");
        s.Health=75;Act("activate",Put("it_cosmogram").Id);
        check(WaterMap.Starts.Any(a=>a.X==s.X&&a.Y==s.Y) && s.Health==75,"safe teleport");
        Reset();
        var pump=Put("it_gballoom");p.Money=100;Act("activate",pump.Id);Act("activate",pump.Id);RunTicks(5);
        check(p.Money==0 && p.Devices.Count==2 && p.Devices.Last().Z>30,"balloon purchase");
        var other=sea.Join("other","other");
        var guest=new Seat{Id="other",X=78,Y=0,Z=1};
        for(int j=1;j<=7;j++)
        {
            Reset();var chair=Put("it_chair"+j);s.X=chair.X;
            RunTicks(1);check(s.Chair==j && s.Efficiency==(j==1?5:j==2?20:j==7?12:0),"chair "+j);
            sea.Simulate(new[]{s,guest},.1f);
            if(j==6 || j==7)check(s.Efficiency==(j==6?5:0),"company "+j);
            s.X=0;RunTicks(1);check(s.Chair==0 && s.Efficiency==0,"step off "+j);
        }
        check(!Sea.ChairAllows(2,3) && Sea.ChairAllows(2,2) && !Sea.ChairAllows(4,3) && Sea.ChairAllows(4,4),"chair filters");
        Reset();
        sea.Hatch(other,sea.Make("cr_fish"),guest);
        var foreign=other.Devices.Single();
        Put("it_cturret");RunTicks(3);Act("hit",foreign.Id);
        check(foreign.Brain.Hp==25 && foreign.Brain.Time==0,"owner isolation and offline pause");
        Reset();s.Pitch=0;
        var egg=Put("it_egg","toss");Act("recall",egg.Id);RunTicks(1);
        check(egg.Motion!=null && egg.X>90 && egg.Z<56 && p.Bag.Count==0,"ballistic egg");
        var replay=new Sea(Store.Decode(Sandbox.Json.Serialize(sea.Save)),sea.Now,80);
        for(int t=0;t<10;t++)replay.Simulate(people,.1f);
        var hatched=replay.Save.Players["host"].Devices.Single();
        check(hatched.Brain?.Hp>0 && hatched.Brain.AnchorX>200 && hatched.Id!=egg.Id,"egg hatches after reload");
        foreach(var def in Book.Data.Items.Values.Where(v=>Sea.CanThrow(v.Id)))
        {
            Reset(735);s.Pitch=32;Put(def.Id,"toss");RunTicks(60);
            check(!p.Devices.Any(d=>d.Motion!=null) && p.Bag.All(x=>Book.Get(x)!=null),"impact "+def.Id);
            if(def.Id=="it_coconut")check(p.Bag.Count==2 && p.Bag.All(x=>x=="it_coconut_half"),"coconut halves");
            if(def.Id=="it_brick")check(p.Devices.Single().Loose,"recover brick");
        }
        Reset();s.Pitch=0;
        var plate=Put("it_plate");Feed(plate,"it_apple");check(Sight.From(plate).Exhibit=="it_apple","display plate");
        var box=Put("it_gnome","drop");
        for(int j=0;j<10;j++)Act("hit",box.Id);
        check(p.Devices.Any(x=>x.Brain?.Hp==200 && Book.Id(x.Item)=="cr_gnome"),"gnome awakens");
        Reset();p.Ammo=0;var target=Put("cr_knight","release");p.Bag.Add("it_firearm2");Act("use");
        check(target.Brain.Hp==128,"empty firearm");p.Bag.Add("it_ammo");Act("use",1);Act("use");
        check(target.Brain.Hp==108 && p.Ammo==199 && p.Bag.Count==1,"ammunition");
        Reset();s.Health=10;p.Bag.Add("it_orange|100");Act("use");
        check(s.Health==26,"baked orange heal");
        s.Health=100;s.Armor=5;p.Bag.Add("it_mush2");Act("use");
        check(s.Health==55 && s.Armor==0,"poison and armor");
        foreach(string station in new[]{"it_chealth","it_carmor","it_csuper"})
        {
            Reset();s.Health=10;p.Money=0;p.Bag.Add(station);Act("use");
            check(s.Health==10 && s.Armor==0 && p.Bag.Count==1,station+" insufficient");
            p.Money=200;Act("use");Act("use");
            check(p.Money==(station=="it_chealth"?0:station=="it_carmor"?100:50) && p.Bag.Count==1,station+" charge once");
        }
        Reset();s.Health=10;p.Bag.Add("it_mush2");Act("use");
        sea.Step(p,r,.02f);
        check(Sea.Pier(s.X,s.Y) && s.Health==100 && !s.Returned,"poison respawn");
        var legacy=new SaveGame();legacy.Players["m"]=new Profile{Devices=new(){new Device{Item="it_wood",Id=1,Loose=true,Z=32}}};
        var upgraded=new Sea(legacy,sea.Now,1);
        check(upgraded.Save.Map=="gm_water" && upgraded.Save.Players["m"].Devices[0].Z==WaterMap.Deck,"existing pier save upgraded");
        // Fill the per-player limit in one process. No real account, socket or client is used.
        var crowded=new Sea(new SaveGame(),1800000000,606);
        var party=new Seat[4];
        for(int i=0;i<party.Length;i++)
        {
            string name="angler"+i;
            var player=crowded.Join(name,name);
            var angler=new Rod();var pose=party[i]=angler.Pose;
            pose.Id=name;pose.X=735;pose.Y=-90+i*60;pose.Z=1;
            player.Bag.Clear();
            for(int j=0;j<16;j++)
                crowded.Hatch(player,crowded.Make(j%2==0?"cr_fish":"cr_perch"),pose,j);
            for(int j=0;j<16;j++)
            {
                player.Bag.Add(j%2==0?"it_orangebox":"it_stove3");
                crowded.Act(name,angler,"use");
            }
        }
        var active=crowded.Save.Players.Values.SelectMany(x=>x.Devices).ToList();
        check(active.Count==128 && active.Select(o=>o.Id).Distinct().Count()==128,"four full placement limits");
        for(int n=1;n<=120;n++)
        {
            crowded.Simulate(party,.1f);
            if(n%10!=0)continue;
            crowded.Clock(crowded.Now+1);
            foreach(var profile in crowded.Save.Players.Values)crowded.Second(profile);
        }
        var frame=new Frame{People=party.ToList(),Objects=active.Select(Sight.From).ToList()};
        var wire=Sandbox.Json.Serialize(frame);
        check(active.Count(x=>x.Brain?.Time>11.9f)==64 && active.All(x=>float.IsFinite(x.X+x.Y+x.Z)),"64 wildlife and 64 devices");
        check(!wire.Contains("Contents") && !wire.Contains("Baits") && !wire.Contains("Money") &&
            Sandbox.Json.Deserialize<Frame>(wire).Objects.Count==128,"public world state excludes private data");
        var reopened=Store.Decode(Sandbox.Json.Serialize(crowded.Save));
        check(reopened.Players.Count==4 && reopened.Players.Values.All(x=>x.Devices.Count==32),"save four full profiles");
        var corrupt=reopened.Players["angler0"].Devices[0];
        corrupt.Brain.Hp=-1;
        bool refused=false;try{Store.Decode(Sandbox.Json.Serialize(reopened));}catch{refused=true;}
        check(refused,"invalid wildlife health rejected");
    }
}
