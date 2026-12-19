namespace Fishing;

public sealed partial class Coast
{
    readonly Model[] shaft=Enumerable.Range(0,8).Select(i=>Model.Load($"models/tackle/pole{i}.vmdl")).ToArray();
    readonly Model crank=Model.Load("models/tackle/crank.vmdl");
    readonly Model floatBody=Model.Load("models/fishing/lamp001a_2e8ef8.vmdl");
    readonly Model barb=Model.Load("models/fishing/meathook001a_01e90d.vmdl");
    static readonly float[] Joints={-39,-26,-15,-4,7,18,29,40,47.27f};
    static readonly Vector3 Center=new(-1.1834f,-1.9497f,0);
    static readonly Vector3 Axle=new(1.68f,.851f,-34.488f);
    static readonly Vector3 Knob=new(3.2f,-2.45f,-36.29f);
    static readonly Rotation Mount=new Angles(90,0,0).ToRotation()*new Angles(0,48,0).ToRotation();
    float raise,stride,motion,flex,wheel,reach;

    void Piece(string key,Model mesh,Vector3 origin,Rotation rotation,Vector3 size)
    {
        if(mesh==null || mesh.IsError)return;
        seen.Add(key);
        if(!dynamicParts.TryGetValue(key,out var ob) || !ob.IsValid())
        {
            ob=scene.CreateObject(false);ob.Name=key;
            ob.Flags|=GameObjectFlags.NotSaved|GameObjectFlags.NotNetworked;
            ob.AddComponent<ModelRenderer>().Model=mesh;
            dynamicParts[key]=ob;ob.Enabled=true;
        }
        ob.WorldRotation=rotation;
        ob.WorldScale=size;
        ob.WorldPosition=Offset+origin;
    }

    Vector3 Pole(string key,Vector3 grip,Rotation rot,float scale,float bend,float angle,out Vector3 knob)
    {
        // The handle stays hand-sized. Upgrades extend the blank without scaling the reel.
        float handle=Math.Min(scale,.68f);
        float length=(scale*86.27f-handle*13)/73.27f;
        Vector3 root=grip, guide=grip;
        var baseRotation=rot*Mount;
        var anchor=grip-baseRotation*((Center+Vector3.Up*Joints[0])*handle);
        var turn=baseRotation*new Angles(0,0,angle).ToRotation();
        var hub=anchor+baseRotation*(Axle*handle);
        knob=hub+turn*((Knob-Axle)*handle);
        Piece(key+"handle",crank,hub-turn*(Axle*handle),turn,Vector3.One*handle);
        for(int i=0;i<shaft.Length;i++)
        {
            float u=i/7f;
            var segment=rot*new Angles(bend*u*(.6f+.4f*u),0,0).ToRotation();
            var rotation=segment*Mount;
            float step=i==0?handle:length;
            var size=new Vector3(handle,handle,step);
            var pivot=Center*handle+Vector3.Up*(Joints[i]*step);
            Piece(i==0?key:key+i,shaft[i],root-rotation*pivot,rotation,size);
            root+=segment.Forward*((Joints[i+1]-Joints[i])*step);
            var end=root+rotation*(Vector3.Left*.776f*handle);
            if(i==0)guide=hub;
            Beam(key+"guide"+i,guide,end,.06f,cream);
            guide=end;
        }
        return guide;
    }

    // Folded fingers encircle the handle. The support wrist follows the crank's actual axle.
    void Glove(string key,Vector3 center,Vector3 arm,Rotation rot,bool support)
    {
        var cloth=new Color(.055f,.17f,.23f);
        var leather=new Color(.12f,.21f,.24f);
        var rubber=new Color(.032f,.067f,.085f);
        var stripe=new Color(.95f,.56f,.14f);
        var x=rot.Forward;var y=rot.Right*(support?-1:1);var z=rot.Up;
        float k=support?.84f:1;
        Vector3 At(float a,float b,float c)=>center+k*(a*x+b*y+c*z);
        void Oval(string name,Vector3 pos,Vector3 size,Color color,Rotation rotation)
            =>Part(pos,size*k,color,true,key+name).WorldRotation=rotation;
        var wrist=At(-1,1.28f,-.7f);
        var along=(wrist-arm).Normal;
        var cuff=Rotation.LookAt(along);
        Oval("sleeve",(arm+wrist)*.5f-along*.6f,new((wrist-arm).Length/k+2,4.3f,4.4f),cloth,cuff);
        Oval("hem",wrist-along*.8f,new(2.4f,3.5f,3.5f),rubber,cuff);
        Oval("trim",wrist-along*.9f,new(1.15f,3.64f,3.64f),stripe,cuff);
        Oval("palm",At(-.06f,.91f,-.3f),new(3.55f,2.22f,2.75f),leather,rot);
        Oval("back",At(.15f,1.4f,-.12f),new(3.04f,1.5f,2.37f),rubber,rot);
        for(int i=0;i<4;i++)
        {
            float a=1.22f-i*.78f;
            Oval("knuckle"+i,At(a,.12f,-.86f),new(.86f,2.3f,1.1f),rubber,rot);
            Oval("finger"+i,At(a,-.75f,-.22f),new(.81f,.92f,1.8f-i*.1f),leather,rot);
            Oval("tip"+i,At(a,-.69f,.35f-.063f*i),new(.78f,.83f,.9f),rubber,rot);
        }
        Oval("thumb",At(.56f,.32f,.77f),new(2.4f,1.27f,1.2f),leather,rot*new Angles(-7,support?-28:28,0).ToRotation());
        Oval("thumbTip",At(1.4f,-.19f,.84f),new(1.3f,1.08f,1.02f),rubber,rot);
    }

    void Rig(Seat s,Vector3 origin,Rotation rot,bool local,float dt,string bait)
    {
        string id=s.Id;
        bool flying=s.Stage==2;
        var focus=s.Focus<s.Lines.Count?s.Lines[s.Focus]:null;
        float pull=s.Stage==1?s.Charge:flying?-.46f*(1-s.Flight):s.LineSpeed<0?.14f:0;
        float tug=s.Bites>0?MathF.Sin(clock*12)*(focus?.Run==true?.045f:.014f):0;
        float bend=(s.Bites>0?9:0)+s.Tension*29+(focus?.Run==true?20:0)+(flying?13*(1-s.Flight):0);
        float spin=clock*340;
        if(local)
        {
            raise+=(pull-raise)*(1-MathF.Exp(-dt*(flying?29:13)));
            flex+=(bend-flex)*(1-MathF.Exp(-dt*12));
            wheel=(wheel+Math.Clamp(-s.LineSpeed*3.6f,-660,730)*dt)%360;
            float hands=s.Stage>=3 && (s.LineSpeed!=0 || focus?.Run==true)?1:0;
            reach+=(hands-reach)*(1-MathF.Exp(-dt*13));
            pull=raise;bend=flex;spin=wheel;
            if(s.Stage==1)
            {
                var angle=rot.Angles();
                var target=Sea.Aim(s,angle.yaw,angle.pitch);
                for(int i=0;i<(target.Open?s.Hooks:1);i++)
                {
                    var mark=target.Open?Sea.AimHook(s,angle.yaw,angle.pitch,i):target;
                    Ring("aim"+i+"/",new Vector3(mark.X,mark.Y,2),Math.Clamp(mark.Reach*.044f,4,24),mark.Open?aqua:red,.48f);
                }
            }
        }
        else if(s.LineSpeed==0)spin=0;
        float sway=local?motion:0;
        var grip=origin+rot.Forward*(19-2*pull)+rot.Right*(9.65f+.25f*sway*MathF.Sin(stride))
            -rot.Up*(4.55f+.24f*sway*MathF.Cos(stride*2)+.065f*MathF.Sin(clock*2));
        var direction=rot.Forward-rot.Right*.075f+rot.Up*(.235f+pull*.38f+tug+.13f*s.Tension+.006f*MathF.Sin(clock*2));
        var held=Rotation.LookAt(direction.Normal,rot.Up);
        var tip=Pole(id+"grip",grip,held,s.RodScale,bend,spin,out var knob);
        if(local)
        {
            Glove(id+"right",grip,origin+rot.Forward*6+rot.Right*10-rot.Up*11,held,false);
            if(reach>.02f)
            {
                var palm=knob-(rot.Up*10+rot.Right*7)*(1-reach);
                Glove(id+"left",palm,origin+rot.Forward*6-rot.Right*1-rot.Up*14,held,true);
            }
        }
        if(s.Stage<2)
        {
            var resting=tip-Vector3.Up*10+rot.Right*(.6f*MathF.Sin(clock*3));
            Bobber(id,origin,rot,tip,resting,null,local,false,bait);
        }
        else for(int i=0;i<s.Lines.Count;i++)
        {
            var v=s.Lines[i];
            if(v.Gone)continue;
            var bob=new Vector3(v.X,v.Y,v.Z);
            Bobber(id+"hook"+i+"/",origin,rot,tip,bob,v,local,flying,"");
        }
        if(s.Gull>0)
        {
            var gull=new Vector3(s.FloatX+8*s.Gull,s.FloatY-33*s.Gull,s.FloatZ+15+20*s.Gull);
            Show(id+"gull","cr_seagull",gull,new Angles(0,90,MathF.Sin(clock*9)*11).ToRotation(),38);
        }
    }
    void Bobber(string id,Vector3 origin,Rotation rot,Vector3 tip,Vector3 bob,LinePose v,bool local,bool flying,string bait)
    {
        bool wet=v!=null && !flying && v.Z<2;
        bool loaded=v!=null && v.Load!=Pull.Empty;
        float dist=(bob-origin).Length;
        float scale=v==null?.32f:Math.Clamp(dist/165,.36f,1.7f);
        if(wet)
        {
            bob.z+=.42f*MathF.Sin(clock*4+bob.y*.01f);
            if(loaded)bob.z-=2.5f*MathF.Pow(MathF.Max(0,MathF.Sin(clock*8)),3);
            if(local && v.Splash<.65f)
            {
                float t=v.Splash/.65f;
                var splash=bob.WithZ(.85f);
                Ring(id+"ring",splash,4+t*18,cream,.52f*(1-t));
                for(int n=0;n<7;n++)
                {
                    float a=n*2.4f;
                    float r=3+(n+5)*t;
                    var drop=splash+new Vector3(MathF.Cos(a)*r,MathF.Sin(a)*r,(26+n*4)*t*(1-t));
                    Part(drop,new Vector3(1,1,2.7f)*(1-t),cream,true,id+"drop"+n);
                }
            }
        }
        float slack=wet && !loaded?Math.Clamp(dist*.028f,1,14):flying?3:0;
        var prev=tip;
        int segments=local && slack>0?5:1;
        for(int j=1;j<=segments;j++)
        {
            float u=(float)j/segments;
            var next=Vector3.Lerp(tip,bob+Vector3.Up*(9*scale),u)-Vector3.Up*(4*slack*u*(1-u));
            Beam(id+"line"+j,prev,next,Math.Max(.095f,(.095f+.065f*u)*scale),cream);
            prev=next;
        }
        Vector3 At(float h)=>bob+Vector3.Up*(h*scale);
        Color signal=v?.Run==true?gold:red;
        Piece(id+"float",floatBody,At(2.6f),Rotation.Identity,Vector3.One*(.57f*scale));
        Part(At(1),new Vector3(5.35f,5.35f,1.6f)*scale,cream,true,id+"band");
        Part(At(2.3f),new Vector3(4.76f,4.76f,2.5f)*scale,signal,true,id+"cap");
        Beam(id+"flag",At(6),At(9.6f),.85f*scale,signal);
        if(flying)return;
        var hook=v==null?At(-19):bob-Vector3.Up*Math.Max(2,v.Depth);
        bool jump=v?.Run==true && v.Splash<.5f;
        if(jump)hook=bob+Vector3.Up*(18*MathF.Sin(MathF.PI*2*v.Splash));
        Beam(id+"leader",At(-2),hook,.12f,cream);
        if(v==null || !loaded)
        {
            Piece(id+"barb",barb,hook-Vector3.Up*.83f,new Angles(0,rot.Angles().yaw-68,0).ToRotation(),Vector3.One*.044f);
            if(bait!="")Show(id+"bait",bait,hook-Vector3.Up*1.4f,rot,1.65f);
        }
        if(v!=null && v.Visible!="")
        {
            float size=Book.Get(v.Visible).Type=="Creature"?Math.Clamp(Book.Size(v.Visible),.6f,1.5f):1;
            float pitch=jump?(v.Splash-.25f)*205:0;
            var turn=new Angles(pitch,rot.Angles().yaw+90+MathF.Sin(clock*12)*9,0).ToRotation();
            float align=Book.Id(v.Visible) switch{"cr_fish" or "cr_gold"=>-90,"cr_perch" or "cr_perch2"=>90,_=>0};
            Show(id+"catch",v.Visible,hook,turn*new Angles(0,align,0).ToRotation(),Math.Clamp(dist*.16f,6,28)*size);
        }
    }
}
