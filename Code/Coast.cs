namespace Fishing;

// Visuals stay local. Only the host's pier, line and depth calculations award items.
public sealed partial class Coast : IDisposable
{
    readonly Scene scene;
    readonly Model box=Model.Load("models/dev/box.vmdl");
    readonly Model ball=Model.Load("models/dev/sphere.vmdl");
    readonly Material white=Material.Load("materials/default/white.vmat");
    readonly Dictionary<string,GameObject> dynamicParts=new();
    readonly HashSet<string> seen=new();
    static readonly Vector3 Offset=new(0,0,WaterMap.Datum);
    readonly DirectionalLight sunlight;
    readonly Color wood=new(.56f,.32f,.15f), dark=new(.16f,.08f,.045f), gold=new(1,.58f,.12f),red=new(.88f,.12f,.06f),cream=new(1,.92f,.72f),navy=new(.045f,.14f,.21f),aqua=new(.06f,.56f,.54f);
    readonly HashSet<string> missingModels=new();
    Vector3 eye;
    float clock;
    public Coast(Scene sc)
    {
        scene=sc;
        sunlight=sc.GetAllComponents<DirectionalLight>().FirstOrDefault();
    }
    public void Dispose()
    {
        // Renderers own references to shared SDK assets. Only destroy our scene objects.
        foreach(var ob in dynamicParts.Values)
            if(ob.IsValid())ob.Destroy();
        dynamicParts.Clear();
        seen.Clear();
        missingModels.Clear();
    }
    GameObject Part(Vector3 pos,Vector3 size,Color color,bool round,string key)
    {
        seen.Add(key);
        if(!dynamicParts.TryGetValue(key,out var ob) || !ob.IsValid())
        {
            ob=scene.CreateObject(false);
            ob.Name=key;
            ob.Flags|=GameObjectFlags.NotSaved|GameObjectFlags.NotNetworked;
            var mr=ob.AddComponent<ModelRenderer>();
            mr.Model=round?ball:box;mr.MaterialOverride=white;mr.Tint=color;
            dynamicParts[key]=ob;
            ob.Enabled=true;
        }
        else
        {
            // The same ring can cross the pier edge several times during one cast.
            var mr=ob.GetComponent<ModelRenderer>();
            if(mr.Tint!=color)mr.Tint=color;
        }
        ob.WorldPosition=pos+Offset;
        ob.WorldScale=size/50;
        return ob;
    }
    void Beam(string key,Vector3 from,Vector3 to,float width,Color tint)
    {
        var len=(to-from).Length;
        if(len<.01f)return;
        var o=Part((from+to)*.5f,new(len,width,width),tint,false,key);
        o.WorldRotation=Rotation.LookAt((to-from).Normal);
    }
    void Firelight(int index,Vector3 pos)
    {
        string key="firelight"+index;
        seen.Add(key);
        if(!dynamicParts.TryGetValue(key,out var ob) || !ob.IsValid())
        {
            ob=scene.CreateObject(false);
            ob.Flags|=GameObjectFlags.NotSaved|GameObjectFlags.NotNetworked;
            var lamp=ob.AddComponent<PointLight>();
            lamp.Radius=210;lamp.LightColor=new Color(1,.46f,.15f)*2;lamp.Shadows=false;
            dynamicParts[key]=ob;ob.Enabled=true;
        }
        ob.WorldPosition=Offset+pos+Vector3.Up*(34+2*MathF.Sin(11*clock));
    }
    bool Show(string key,string item,Vector3 pos,Rotation rotation,float size,int variant=0,bool ground=false)
    {
        var d=Book.Get(item);
        if(d==null || d.Sources.Count==0)return false;
        int index=Math.Abs(variant%d.Sources.Count);
        key+=d.Id+"#"+index;
        seen.Add(key);
        if(!dynamicParts.TryGetValue(key,out var ob) || !ob.IsValid())
        {
            // The engine shares active models and expires idle ones, including gallery previews.
            var path=d.Sources[index];
            if(missingModels.Contains(path))return false;
            var model=Model.Load(path);
            if(model==null || model.IsError){missingModels.Add(path);return false;}
            ob=scene.CreateObject(false);
            ob.Name=d.Name;
            ob.Flags|=GameObjectFlags.NotSaved|GameObjectFlags.NotNetworked;
            var render=ob.AddComponent<ModelRenderer>();
            render.Model=model;
            render.Tint=d.Id switch
            {
                "cr_perch2"=>gold,
                "cr_cute"=>new(.12f,.37f,.44f),
                "it_copperbar"=>new(.8f,.37f,.16f),
                "it_leadbar" or "it_tungstenbar"=>new(.28f,.35f,.41f),
                "it_silverbar" or "it_steelbar"=>new(.69f,.77f,.84f),
                _=>Color.White
            };
            ob.WorldScale=Vector3.One*(size/Math.Max(.01f,model.Bounds.Size.Length));
            ob.Enabled=true;
            dynamicParts[key]=ob;
        }
        if(ground)
        {
            // The imported meshes are centered. Preserve the contact plane for short and tall props.
            var bounds=ob.GetComponent<ModelRenderer>().Model.Bounds;
            pos.z-=bounds.Mins.z*ob.WorldScale.z;
        }
        ob.WorldPosition=pos+Offset;ob.WorldRotation=rotation;
        return true;
    }
    void Creature(Sight o,Vector3 position)
    {
        string id=Book.Id(o.Item),key="life"+o.Id;
        bool live=o.Hp>0,bird=Wildlife.IsBird(id) || id=="cr_pigeon",crab=id.StartsWith("cr_crab");
        float scale=Math.Clamp(Book.Size(o.Item),.6f,2);
        float phase=live?clock*10+o.Id:0;
        // In the imported meshes river fish face +Y and perch face -Y. AI headings use +X.
        float align=id switch{"cr_fish" or "cr_gold"=>-90,"cr_perch" or "cr_perch2"=>90,_=>0};
        float swim=live && (align!=0 || id is "cr_fish2" or "cr_cute")?MathF.Sin(phase)*5:0;
        var rotation=new Angles(0,o.Heading*57.29578f+swim,live?MathF.Sin(phase)*5:180).ToRotation();
        var center=position+Vector3.Up*(scale*(id=="cr_cute"?18:crab?7:10));
        if(Show(key,o.Item,center,rotation*new Angles(0,align,0).ToRotation(),scale*(id=="cr_cute"?84:32),o.Id))return;
        Vector3 At(float x,float y,float z)=>center+rotation*new Vector3(x,y,z)*scale;
        void Body(string part,Vector3 pos,Vector3 size,Color tint,bool round=true)
        {
            Part(pos,size*scale,tint,round,key+part).WorldRotation=rotation;
        }
        if(bird)
        {
            var tint=id=="cr_crow"?navy:id=="cr_pigeon"?aqua:cream;
            Body("body",center,new(21,10,10),tint);
            Body("head",At(8,0,5),new(8,8,8),tint);
            Body("bill",At(13,0,4),new(6,3,2),gold,false);
            for(int hand=-1;hand<=1;hand+=2)
            {
                var elbow=At(0,hand*12,4+4*MathF.Sin(phase));
                Beam(key+"wing"+hand,center,elbow,4*scale,tint);
                Beam(key+"tip"+hand,elbow,At(-7,hand*26,11*MathF.Sin(phase-.7f)),3*scale,navy);
            }
        }
        else if(crab)
        {
            Color tint=id=="cr_crab"?red:id=="cr_crab2"?gold:navy;
            Body("shell",center,new(14,19,10),tint);
            for(int hand=-1;hand<=1;hand+=2)
            {
                Body("claw"+hand,At(8,hand*10,2),new(8,6,6),tint);
                Body("eye"+hand,At(5,hand*3,4),new(3,3,3),cream);
                for(int i=-1;i<=1;i++)
                    Beam(key+"leg"+hand+"/"+i,At(i*4,hand*6,0),At(i*8,hand*14,-6+MathF.Sin(phase+i)),2*scale,tint);
            }
        }
        else if(id=="it_cscanner")
        {
            Body("case",center,new(19,25,12),navy,false);
            Body("lens",At(10,0,0),new(6,7,7),red);
            Body("fin",At(-8,0,6),new(5,32,3),aqua,false);
        }
        else if(id=="cr_saw")
        {
            Body("disc",center,new(23,23,3),cream);
            for(int i=0;i<4;i++)
            {
                float a=phase*3+i*MathF.PI/4;
                var side=At(14*MathF.Cos(a),14*MathF.Sin(a),0)-center;
                Beam(key+"blade"+i,center-side,center+side,2*scale,navy);
            }
        }
        else if(id=="cr_melon")
        {
            Body("melon",center,new(23,19,19),aqua);
            Body("stripe",center,new(5,20,20),navy);
        }
        else
        {
            bool knight=id=="cr_knight";
            Body("torso",center,new(12,15,19),knight?navy:cream,false);
            Body("head",At(0,0,14),new(13,14,14),knight?aqua:gold);
            Body("visor",At(6,0,14),new(2,11,3),dark,false);
            if(knight)Body("shield",At(4,8,5),new(4,14,19),gold,false);
        }
    }
    void Ring(string key,Vector3 center,float radius,Color color,float width)
    {
        var last=center+Vector3.Forward*radius;
        for(int i=1;i<=16;i++)
        {
            float a=i*MathF.PI/8;
            var next=center+new Vector3(MathF.Cos(a),MathF.Sin(a),0)*radius;
            Beam(key+i,last,next,width,color);last=next;
        }
    }
    public void Draw(Frame f,Seat me,Angles look,float dt,string inspect,int variant,string bait)
    {
        clock+=dt;seen.Clear();
        var cam=scene.Camera;
        if(cam==null)return;
        var dest=new Vector3(me.X,me.Y,me.Z+me.EyeHeight);
        var speed=me.Grounded?Math.Clamp((dest-eye).WithZ(0).Length/6,0,1):0;
        motion+=(speed-motion)*(1-MathF.Exp(-dt*10));
        stride+=motion*dt*(me.Fast?13:9);
        eye=eye==Vector3.Zero || (dest-eye).Length>95?dest:Vector3.Lerp(eye,dest,1-MathF.Exp(-dt*26));
        cam.WorldPosition=eye+Offset;
        cam.WorldRotation=look.ToRotation();
        cam.FieldOfView=80;
        if(inspect!="") Show("preview",inspect,eye+cam.WorldRotation.Forward*60,cam.WorldRotation*Rotation.From(new Angles(4,clock*34,0)),33,variant);
        float daylight=.55f+.45f*Math.Clamp(MathF.Sin((f.Hour-6)*MathF.PI/12),0,1);
        if(sunlight!=null) sunlight.LightColor=new Color(.996f,1,.949f)*daylight*(f.Weather==1?.8f:1);
        foreach(var s in f.People)
        {
            var id=s.Id;
            var root=new Vector3(s.X,s.Y,s.Z);
            bool local=s.Id==me.Id;
            var rot=local?cam.WorldRotation:new Angles(s.Pitch,s.Yaw,0).ToRotation();
            if(local && inspect!="")continue;
            if(s.Display!="")
            {
                var loc=(local?eye:root+Vector3.Up*s.EyeHeight)+rot.Forward*36-rot.Right*8-rot.Up*2;
                Show("catch"+s.Id,s.Display,loc,rot*Rotation.From(new Angles(0,clock*70,0)),12);
            }
            if(!local)
            {
                float crouch=Math.Clamp((64-s.EyeHeight)/36,0,1);
                Part(root+Vector3.Up*(34-16*crouch),new(22,23,34-11*crouch),aqua,true,id+"coat");
                Part(root+Vector3.Up*(s.EyeHeight-7),new(16,16,18),cream,true,id+"head");
                Part(root+Vector3.Up*(s.EyeHeight+1),new(28,28,5),gold,true,id+"hat");
                for(int j=-1;j<=1;j+=2)
                    Part(root+Vector3.Up*(12-6*crouch)+rot.Right*j*5,new(9,9,24-12*crouch),navy,false,id+"leg"+j);
            }
            Rig(s,local?eye:root+Vector3.Up*s.EyeHeight,rot,local,dt,local?bait:"");
        }
        int lights=0;
        foreach(var o in f.Objects)
        {
            var root=new Vector3(o.X,o.Y,o.Z);
            if((root-eye).Length>3600)continue;
            if(o.Hp>=0)
            {
                if((root-eye).Length>1050)Part(root+Vector3.Up*10,new(20,14,12),aqua,true,"far"+o.Id);
                else Creature(o,root);
                continue;
            }
            if(o.Airborne)
            {
                if(!Show("thrown"+o.Id,o.Item,root,new Angles(clock*420,o.Heading*57.29578f,0).ToRotation(),15,o.Id))
                    Part(root,new(9,9,10),cream,true,"shot"+o.Id);
                continue;
            }
            if(o.Exhibit!="")
            {
                var top=root+Vector3.Up*39;
                if(!Show("plate"+o.Id,o.Exhibit,top,new Angles(0,clock*10,0).ToRotation(),24,o.Id))
                    Part(top,new(12,12,12),aqua,false,"exhibit"+o.Id);
            }
            if(o.TargetId!=0 && f.Objects.FirstOrDefault(x=>x.Id==o.TargetId && x.Hp>0) is Sight prey)
                Beam("beam"+o.Id,root+Vector3.Up*22,new(prey.X,prey.Y,prey.Z+10),1,o.Item=="it_tesla"?aqua:gold);
            if(o.Lit)
            {
                if(lights<2 && (root-eye).Length<640 && o.Item is "it_torch" or "it_campfire" or "it_runefire")
                    Firelight(lights++,root);
                var color=o.Item=="it_runeice"?aqua:Sea.Heater(o.Item) || o.Item=="it_torch"?gold:red;
                Part(root+Vector3.Up*32,new(8,8,10+5*MathF.Sin(clock*14)),color,true,"indicator"+o.Id);
            }
            float yaw=o.Loose?clock*30:o.Heading*57.29578f;
            if(Show("placed"+o.Id,o.Item,root+Vector3.Up*(o.Loose?1:0),Rotation.From(new Angles(0,yaw,o.Lit && o.Item=="it_hula"?25*MathF.Sin(clock*10):0)),o.Loose?18:48,o.Id,true))continue;
            if(!o.Loose && o.Item.StartsWith("it_chair"))
            {
                Part(root+Vector3.Up*4,new(34,34,8),wood,false,"seat"+o.Id);
                Part(root+Vector3.Up*9,new(32,32,3),aqua,false,"pad"+o.Id);
                continue;
            }
            if(!o.Loose && o.Item=="it_gballoon"){Part(root+Vector3.Up*16,new(23,23,30),red,true,"balloon"+o.Id);continue;}
            if(o.Loose){Part(root+Vector3.Up*7,new(12,12,12),gold,false,"loose"+o.Id);continue;}
            Part(root+Vector3.Up*14,new(31,31,28),o.Item=="it_auto"?aqua:wood,false,"device"+o.Id);
            Part(root+Vector3.Up*29,new(33,33,4),gold,false,"lid"+o.Id);
        }
        foreach(var k in dynamicParts.Keys.Where(k=>!seen.Contains(k)).ToList())
        {
            if(dynamicParts[k].IsValid())dynamicParts[k].Destroy();
            dynamicParts.Remove(k);
        }
    }
}
