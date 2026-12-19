using Sandbox.Network;
using Sandbox.UI;
namespace Fishing;

public sealed class Harbor : Component, Component.INetworkListener
{
    static WeakReference<Harbor> live;
    public static Harbor Current => live!=null && live.TryGetTarget(out var h)?h:null;
    public Sea World {get;private set;}
    public View State {get;private set;}
    public Frame Snapshot {get;private set;}=new();
    public Seat Local => Snapshot.People.FirstOrDefault(x=>x.Id==State?.Id);
    public bool Menu;
    public string Tab="背包";
    public float NoticeUntil;
    public int Revision;
    public string Notice="";
    public string Inspect="";
    public int Variant;
    public Sea.Cast Preview=>Sea.Aim(Local,look.yaw,look.pitch);
    int lastFlags,oldStage;
    float lastVertical;
    bool lastBurst,lastWarning;
    float oldCharge,oldLineSpeed;
    public string SavePrefix { get; private set; }
    readonly Dictionary<Connection,Rod> rods=new();
    Dictionary<Connection,AnglerMotor> walkers;
    readonly Dictionary<Connection,float> cooldown=new();
    readonly Dictionary<Connection,int> versions=new();
    readonly HashSet<Connection> acknowledged=new();
    readonly List<string> chat=new();
    readonly string[] music={"country_rock_am_radio_loop","cubanmusic1","flamenco","latin","looping_radio_mix","mirame_radio_thru_wall","piano1","piano2"};
    SoundHandle playing,reel;
    int station;
    float nextRadio;
    float tick,beat,send,worldSync,refresh,saveTimer,ecology;
    public Sight Nearest(bool alive=false)
    {
        var me=Local;
        if(me==null)return null;
        Sight best=null;float range=150;
        foreach(var d in Snapshot.Objects)
        {
            if(!d.Loose || !d.Enabled || alive && d.Hp<=0)continue;
            float dist=Sea.Distance(d,me);
            if(dist<=range && (!alive || State.Me.Devices.Any(v=>v.Id==d.Id))){range=dist;best=d;}
        }
        return best;
    }
    bool ready,locked,holding;
    Coast scenery;
    GameObject ui;
    Angles look=new(7,0,0);
    public static long Timestamp()=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    protected override void OnStart()
    {
        if(Scene.IsEditor)return;
        live=new WeakReference<Harbor>(this);
        SavePrefix=Game.IsEditor?(Checks.OnStartup?"fishing-editor-qa-":"fishing-preview-"):"fishing-";
        if(Networking.IsHost)
        {
            if(Checks.OnStartup) Log.Info("[Fishing] "+Checks.Run());
            var save=Store.Load(SavePrefix);
            // QA keeps the source snapshot intact, even if a test client is interrupted.
            if(Checks.OnStartup && Application.IsHeadless)SavePrefix="fishing-qa-";
            World=new Sea(save,Timestamp(),(int)Timestamp());
            if(!Networking.IsActive)
                Networking.CreateLobby(new LobbyConfig{Privacy=LobbyPrivacy.Private,MaxPlayers=4,Name="Fishing · 海风码头",DestroyWhenHostLeaves=true});
            Log.Info($"[Fishing] Host ready | {Book.Data.Items.Count} items | {save.Players.Count} profiles | {SavePrefix}");
        }
        ready=true;
        if(!Application.IsHeadless)
        {
            scenery=new Coast(Scene);
            ui=new GameObject(true,"Fishing UI");
            ui.Flags|=GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
            ui.AddComponent<ScreenPanel>();
            ui.AddComponent<HarborHud>();
            if(World!=null) Join(Connection.Local);
        }
    }
    void Join(Connection c)
    {
        if(World==null || c==null || rods.ContainsKey(c) || locked || rods.Count>=4) return;
        string id=((ulong)c.SteamId).ToString();
        if(Checks.OnStartup)id="qa-"+c.Id.ToString();
        if(id=="0" || Game.IsEditor) id="guest-"+c.Id.ToString();
        if(Game.IsEditor && c==Connection.Local) id="editor";
        if(rods.Values.Any(x=>x.Pose.Id==id)) return;
        var r=rods[c]=new Rod();
        var s=r.Pose;
        s.Id=id;s.Name=c.DisplayName??"渔友";
        s.SpawnIndex=Enumerable.Range(0,WaterMap.Starts.Length).OrderBy(index=>rods.Values.Count(other=>
            other!=r && Math.Abs(other.Pose.X-WaterMap.Starts[index].X)<48 && Math.Abs(other.Pose.Y-WaterMap.Starts[index].Y)<48)).First();
        WaterMap.Spawn(s,s.SpawnIndex);
        World.Join(id,s.Name);
        versions[c]=0;
        if(Checks.OnStartup || Game.IsEditor)Log.Info($"[Fishing] connected {rods.Count}/4");
        Reply(c,"GM_WATER   走到码头边缘，朝水面抛竿");
    }
    public void OnActive(Connection c)=>Join(c);
    public void OnDisconnected(Connection c)
    {
        if(walkers!=null && walkers.Remove(c,out var walker))walker.Dispose();
        if(rods.Remove(c)){versions.Remove(c);cooldown.Remove(c);acknowledged.Remove(c);Commit();}
    }
    void Commit()
    {
        if(World==null || locked) return;
        try{Store.Flush(World.Save,SavePrefix);}
        catch(Exception e){locked=true;Log.Error("[Fishing] 停止写入 "+e.Message);}
    }
    protected override void OnDestroy()
    {
        ready=false;
        if(Current==this)
        {
            Commit();
            live=null;
            if(!Application.IsHeadless) Mouse.Visibility=MouseVisibility.Auto;
        }
        playing?.Stop();
        playing=null;
        reel?.Stop();reel=null;
        if(ui.IsValid())ui.Destroy();
        ui=null;
        scenery?.Dispose();
        scenery=null;
        if(walkers!=null)foreach(var walker in walkers.Values)walker.Dispose();
        walkers=null;
        rods.Clear();cooldown.Clear();versions.Clear();acknowledged.Clear();
    }
    public void Reply(Connection c,string message)
    {
        if(!rods.TryGetValue(c,out var rod))return;
        string id=rod.Pose.Id;
        var v=new View{Id=id,Me=World.Save.Players[id],Message=locked?"存档写入失败，已暂停交易":message,Seq=versions[c],Sales=World.Save.Market,Chat=chat};
        v.Ranks=World.Save.Players.OrderByDescending(x=>x.Value.Level).ThenByDescending(x=>x.Value.TCatch).Take(100)
            .Select(x=>new Rank{Id=x.Key,Name=x.Value.Nick,Level=x.Value.Level,Catches=x.Value.TCatch,Earned=x.Value.TEarn}).ToList();
        var json=Sandbox.Json.Serialize(v);
        if(c==Connection.Local && !Application.IsHeadless) Apply(json);
        else using(Rpc.FilterInclude(c)) FishingNet.Profile(json);
    }
    public void Apply(string json)
    {
        var v=Sandbox.Json.Deserialize<View>(json);
        if(State!=null && v.Seq<State.Seq)return;
        bool redraw=State==null || State.Seq!=v.Seq || v.Message!="" || !State.Chat.SequenceEqual(v.Chat) ||
            !State.Sales.Select(x=>x.Id).SequenceEqual(v.Sales.Select(x=>x.Id)) || State.Me.Temp.Count!=v.Me.Temp.Count ||
            !State.Me.Bag.SequenceEqual(v.Me.Bag) ||
            (Tab=="设施" && !State.Me.Devices.Select(x=>(x.Id,x.Enabled,x.Contents.Count,x.Balance,x.Brain?.Hp,Sea.Busy(x))).SequenceEqual(v.Me.Devices.Select(x=>(x.Id,x.Enabled,x.Contents.Count,x.Balance,x.Brain?.Hp,Sea.Busy(x))))) ||
            (Tab=="委托" && State.Me.Seconds/60!=v.Me.Seconds/60);
        bool first=State==null;
        State=v;if(redraw)Revision++;
        if(first && !Networking.IsHost) FishingNet.Ack(v.Id);
        if(v.Message.Length>0)
        {
            Notice=v.Message;NoticeUntil=Time.Now+3.2f;
            if(Notice.Contains("上钩") || Notice.StartsWith("飞鸟来袭")) Audio("bell1");
            if(Notice.Contains("拉断"))Audio("drag_stop",.65f);
            if(Notice.StartsWith("收获")) Audio("achievement_earned");
            else if(Notice.StartsWith("礼物") || Notice.StartsWith("完成  ")) Audio("happy_birthday");
            else if(Notice.StartsWith("已购入") || Notice.StartsWith("已装备")) Audio("blip2");
        }
    }
    static SoundHandle Audio(string name,float volume=.34f)
    {
        var file=SoundFile.Load("sounds/fishing/"+name+".wav");
        return file==null?null:Sound.Play(new SoundEvent{UI=true,Sounds=new(){file},Volume=volume});
    }
    void RodAudio(Seat s)
    {
        var focus=s.Lines.Count>s.Focus?s.Lines[s.Focus]:null;
        bool burst=focus?.Run==true,warning=s.Tension>=.62f;
        if(burst && !lastBurst)Audio("bob_water",.6f);
        if(warning && !lastWarning)Audio("drag_stop",.55f);
        lastBurst=burst;lastWarning=warning;
        bool charging=s.Stage==1 && s.Charge<1;
        if(s.Stage==2 && oldStage!=2)Audio("cast_air",.54f);
        if(s.Stage>=3 && oldStage==2)Audio("bob_water",.52f);
        if((s.Stage==1 && s.Charge>=1 && oldCharge<1) ||
           (s.Stage>=3 && oldLineSpeed>0 && s.Length>=s.LineLimit && s.LineSpeed==0))
            Audio("drag_stop");
        if(Menu || Inspect!="" || (!charging && s.LineSpeed==0))
        {
            reel?.Stop();reel=null;
        }
        else
        {
            if(reel?.IsPlaying!=true)reel=Audio("reel",.20f);
            if(reel!=null)reel.Pitch=charging?1+s.Charge*.5f:s.Fast!=State.Me.FastReel?1.2f:1;
        }
        oldStage=s.Stage;oldCharge=s.Charge;oldLineSpeed=s.LineSpeed;
    }
    void Radio(Seat local)
    {
        if(Time.Now<nextRadio)return;
        nextRadio=Time.Now+1;
        var radio=Snapshot.Objects.FirstOrDefault(x=>!x.Loose && (x.Item=="it_radio" || x.Item=="it_pradio") && Sea.InRange(x,local.X,local.Y,400));
        if(radio==null || station!=radio.Id){playing?.Stop();playing=null;station=0;}
        if(radio==null || playing?.IsPlaying==true)return;
        station=radio.Id;
        string track=music[radio.Item=="it_pradio"?4:(station+(int)(Time.Now/24))%music.Length];
        var file=SoundFile.Load("sounds/fishing/"+track+".wav");
        if(file!=null)playing=Sound.Play(new SoundEvent{Sounds=new(){file},Volume=.18f},new Vector3(radio.X,radio.Y,WaterMap.Datum+radio.Z+18));
    }
    public void Receive(string json)=>Snapshot=Sandbox.Json.Deserialize<Frame>(json);
    public void Ack(Connection c,string id)
    {
        if(c!=null && rods.TryGetValue(c,out var r) && r.Pose.Id==id && acknowledged.Add(c) && (Checks.OnStartup || Game.IsEditor))
            Log.Info($"[Fishing] client profile confirmed {acknowledged.Count}/4");
    }
    public void Operation(Connection c,string op,int i,int n,string key,int seq)
    {
        if(World==null || c==null || op==null || op.Length>20 || key==null || key.Length>128 || locked) return;
        if(!rods.TryGetValue(c,out var r)){Join(c);return;}
        if(op is "charge" or "throw" or "reset")
        {
            if(op=="throw" && key=="aim" && r.Pose.Stage==1)
            {
                // Use the release frame's aim even if the latest unreliable movement packet was lost.
                r.Pose.Yaw=(i%36000)*.01f;
                r.Pose.Pitch=Math.Clamp(n,-8000,8500)*.01f;
            }
            var msg=World.Control(World.Save.Players[r.Pose.Id],r,op);
            if(msg!="") Reply(c,msg);
            return;
        }
        if(Time.Now<cooldown.GetValueOrDefault(c))return;
        cooldown[c]=Time.Now+.08f;
        if(op=="sync" || seq!=versions[c]){Reply(c,"");return;}
        string note="";
        if(op=="chat")
        {
            if(string.IsNullOrWhiteSpace(key)) return;
            chat.Add(r.Pose.Name+"  ·  "+key.Trim().Replace("\n"," "));
            if(chat.Count>12)chat.RemoveAt(0);
            cooldown[c]=Time.Now+.65f;
        }
        else
        {
            note=World.Act(r.Pose.Id,r,op,i,n,key);
            versions[c]++;
            Commit();
        }
        foreach(var other in rods.Keys) Reply(other,c==other?note:"");
    }
    // Editor host only. This is intentionally not an RPC or a saved profile setting.
    public bool CanPractice=>Game.IsEditor && World!=null && !locked && rods.Count==1 && Local?.Stage==0;
    public void Practice(int mode)
    {
        if(!CanPractice || mode<1 || mode>3 || !rods.TryGetValue(Connection.Local,out var rod))return;
        rod.Pose.Drill=mode;
        Menu=false;Revision++;
        Notice="本竿练习   ·   不消耗鱼饵，不发放奖励";
        NoticeUntil=Time.Now+2.5f;
    }
    public void Action(string op,int i=0,int n=0,string key="")
    {
        if(World!=null) Operation(Connection.Local,op,i,n,key,State?.Seq??0);
        else FishingNet.Request(op,i,n,key,State?.Seq??0);
    }
    public void Move(Connection c,float x,float y,float z,float yaw,float pitch,int flags)
    {
        if(c==null || !rods.TryGetValue(c,out var rod) || !float.IsFinite(x+y+z+yaw+pitch))return;
        rod.InputAge=0;
        rod.MoveX=Math.Clamp(x,-1,1);rod.MoveY=Math.Clamp(y,-1,1);rod.Vertical=Math.Clamp(z,-1,1);
        rod.Pay=rod.Pose.Stage>=2 && (flags&1)>0;rod.SetReel(rod.Pose.Stage>=2 && (flags&2)>0);rod.Pose.Fast=(flags&4)>0;
        rod.Pose.Yaw=yaw%360;rod.Pose.Pitch=Math.Clamp(pitch,-80,85);
    }
    protected override void OnFixedUpdate()
    {
        if(!ready || World==null)return;
        if(walkers==null)
        {
            walkers=new();
            var wood=Surface.FindByName("wood");
            if(wood!=null)
                foreach(var slab in Scene.GetAllComponents<BoxCollider>())
                    if(slab.GameObject.Name.StartsWith("Pier "))slab.Surface=wood;
        }
        foreach(var pair in rods)
        {
            bool local=pair.Key==Connection.Local && !Application.IsHeadless;
            if(!walkers.TryGetValue(pair.Key,out var walker))
                walkers[pair.Key]=walker=new AnglerMotor(Scene,pair.Value,local);
            walker.Drive(locked || local && (Menu || Inspect!=""));
        }
    }

    protected override void OnUpdate()
    {
        if(!ready)return;
        var dt=Math.Min(Time.Delta,.1f);
        if(World!=null && !locked)
        {
            if(walkers!=null)foreach(var walker in walkers.Values)walker.Sample();
            tick+=dt;
            while(tick>=.02f)
            {
                tick-=.02f;
                foreach(var pair in rods)
                {
                    var rod=pair.Value;
                    if(World.Step(World.Save.Players[rod.Pose.Id],rod,.02f))
                    {
                        versions[pair.Key]++;
                        Commit();
                    }
                    if(rod.Note!=""){Reply(pair.Key,rod.Note);rod.Note="";}
                }
            }
            if((ecology+=dt)>=.1f)
            {
                ecology-=.1f;
                World.Simulate(rods.Values.Select(r=>r.Pose).ToArray(),.1f);
            }
            if((beat+=dt)>=1)
            {
                beat-=1;World.Clock(Timestamp());
                foreach(var pair in rods)
                {
                    World.Second(World.Save.Players[pair.Value.Pose.Id]);
                    World.Contact(pair.Value.Pose);
                    var profile=World.Save.Players[pair.Value.Pose.Id];
                    if(saveTimer%5==0 || profile.Devices.Any(d=>d.Brain!=null || Sea.ProcessInput(d) || d.Cool>0 || d.Item=="it_orangebox")) Reply(pair.Key,"");
                }
                if(++saveTimer>=20 && rods.Count>0){saveTimer=0;Commit();}
            }
            if((worldSync+=dt)>=.066f)
            {
                worldSync=0;
                Snapshot=new Frame{People=rods.Values.Select(r=>r.Pose).ToList(),Hour=World.Hour,Weather=World.Weather,
                    Objects=rods.Values.SelectMany(r=>World.Save.Players[r.Pose.Id].Devices)
                    .Select(Sight.From).ToList()};
                if(rods.Keys.Any(c=>c!=Connection.Local)) FishingNet.Report(Sandbox.Json.Serialize(Snapshot));
            }
        }
        if(Application.IsHeadless)return;
        if(State==null && (refresh-=dt)<=0){refresh=1;Action("sync");}
        if(Inspect!="" && (Input.Pressed("Score")||Input.Pressed("Use")||Input.Pressed("Attack2")))
        {
            Inspect="";Menu=true;Revision++;
        }
        else if(Inspect!="" && Input.Pressed("Attack1"))
        {
            Variant=(Variant+1)%Math.Max(1,Book.Get(Inspect).Sources.Count);
        }
        else if(Input.Pressed("Score") || Input.Pressed("Use"))
        {
            var nearest=Nearest();
            if(!Menu && Input.Pressed("Use") && nearest!=null) Action("pickup",nearest.Id);
            else
            {
                Menu=!Menu;
                if(Menu){Action("sync");if(holding) Action("reset");holding=false;}
                Revision++;
            }
        }
        Mouse.Visibility=Menu?MouseVisibility.Visible:MouseVisibility.Hidden;
        if(!Menu && Inspect=="")
        {
            look+=Input.AnalogLook;
            look.pitch=Math.Clamp(look.pitch,-80,85);look.roll=0;
            if(Input.Pressed("Attack1") && (Local?.Stage??0)==0){holding=true;Action("charge");}
            if(holding && Input.Released("Attack1"))
            {
                holding=false;Action("throw",(int)MathF.Round((look.yaw%360)*100),(int)MathF.Round(look.pitch*100),"aim");
            }
            if(Input.Pressed("Reload")){holding=false;Action("reset");}
            if(Input.Pressed("Attack2") && Local?.Stage==0 && Nearest(true) is Sight prey)Action("hit",prey.Id);
        }
        bool paused=Menu || Inspect!="";
        int flags=paused?0:(Input.Down("Attack1")?1:0)|(Input.Down("Attack2")?2:0)|(Input.Down("Run")?4:0);
        float z=paused?0:Input.Down("Jump")?1:Input.Down("Duck")?-1:0;
        if(World!=null || (send-=dt)<=0 || flags!=lastFlags || z!=lastVertical)
        {
            lastFlags=flags;lastVertical=z;send=.033f;
            var m=paused?Vector3.Zero:Input.AnalogMove;
            if(World!=null)Move(Connection.Local,m.x,m.y,z,look.yaw,look.pitch,flags);
            else FishingNet.Drive(m.x,m.y,z,look.yaw,look.pitch,flags);
        }
        if(Local!=null)
        {
            RodAudio(Local);
            scenery?.Draw(Snapshot,Local,look,dt,Inspect,Variant,State.Me.Bait);
            Radio(Local);
        }
    }
}

public static class FishingNet
{
    [Rpc.Host] public static void Ack(string id)=>Harbor.Current?.Ack(Rpc.Caller,id);
    [Rpc.Host] public static void Request(string op,int i,int n,string key,int seq)=>Harbor.Current?.Operation(Rpc.Caller,op,i,n,key,seq);
    [Rpc.Host(NetFlags.Unreliable)] public static void Drive(float x,float y,float z,float yaw,float pitch,int flags)=>Harbor.Current?.Move(Rpc.Caller,x,y,z,yaw,pitch,flags);
    [Rpc.Broadcast(NetFlags.HostOnly | NetFlags.Unreliable)]
    public static void Footstep(Vector3 at,string surface,int foot,float volume)
    {
        if(Networking.IsHost || Application.IsHeadless)return;
        var sounds=Surface.FindByName(surface)?.SoundCollection;
        var sound=foot==2?sounds?.FootLand:foot==0?sounds?.FootLeft:sounds?.FootRight;
        if(sound==null)return;
        var step=Sound.Play(sound,at);
        if(step!=null)step.Volume*=volume;
    }
    [Rpc.Broadcast(NetFlags.HostOnly)] public static void Profile(string json){if(!Networking.IsHost)Harbor.Current?.Apply(json);}
    [Rpc.Broadcast(NetFlags.HostOnly | NetFlags.Unreliable)] public static void Report(string json){if(!Networking.IsHost)Harbor.Current?.Receive(json);}
}
