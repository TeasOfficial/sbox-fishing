namespace Fishing;

public sealed class Flight
{
    public float Speed {get;set;}
    public float Up {get;set;}
}

public sealed partial class Sea
{
    public static bool CanThrow(string id)=>id is "it_egg" or "it_coconut" or "it_water" or "it_brick" or "it_shoe"
        or "it_chemical" or "it_grenade" or "it_flashbang" or "it_monitor" or "it_soda" or "it_potter1" or "it_potter2" or "it_potter3";

    string ThrowItem(Profile p,int slot,Seat s)
    {
        string item=p.Bag[slot],id=Book.Id(item);
        if(!CanThrow(id) || s.Z < -46 || p.Devices.Count>=32)return "无法投掷，请确认水位和布置上限";
        int speed=id switch{"it_brick"=>1500,"it_coconut"=>900,"it_grenade" or "it_flashbang"=>700,_=>1000};
        float pitch=Deg(s.Pitch);
        var d=new Device{Id=Save.NextId++,Item=item,X=s.X,Y=s.Y,Z=s.Z+55,
            Motion=new Flight{Speed=MathF.Cos(pitch)*speed,Up=-MathF.Sin(pitch)*speed}};
        Prepare(d,s);
        p.Devices.Add(d);p.Bag.RemoveAt(slot);
        return "已投出  "+Book.Label(item);
    }

    // Subdivide ballistic motion so even the fastest throw advances at most 15 map units per step.
    void Fly(Profile p,Device d,float seconds)
    {
        var m=d.Motion;
        float vx=MathF.Cos(d.Heading)*m.Speed,vy=MathF.Sin(d.Heading)*m.Speed;
        int steps=Math.Max(1,(int)MathF.Ceiling(seconds*100));
        float h=seconds/steps;
        for(int k=0;k<steps;k++)
        {
            float x=d.X+h*vx,y=d.Y+h*vy;
            d.X=SafeAxis(x);d.Y=SafeAxis(y);d.Z+=m.Up*h-310*h*h;m.Up-=620*h;
            var hit=Closest(p,d,30);
            if(hit==null && d.X==x && d.Y==y && d.Z>Surface(x,y)+3)continue;
            d.Motion=null;
            d.Z=Surface(d.X,d.Y);
            string id=Book.Id(d.Item);
            if(id is "it_grenade" or "it_flashbang")
            {
                d.Item=id; // Timed charge remains where it landed.
                return;
            }
            if(id is "it_shoe" or "it_brick")
            {
                if(hit!=null)Strike(p,hit,id=="it_brick"?50:1);
                d.Loose=true;return;
            }
            p.Devices.Remove(d);
            switch(id)
            {
                case "it_egg":
                    if(Book.Meter(d.Item)!=0)break;
                    var loot=Book.Get(id).Loot;
                    string bird=Weighted(loot.Keys,key=>loot[key]);
                    SpawnAt(p,Make(bird),d.X,d.Y,Wildlife.Kinds[bird]);break;
                case "it_coconut":
                    Give(p,"it_coconut_half");Give(p,"it_coconut_half");break;
                case "it_water":
                    if(hit!=null)Strike(p,hit,10);
                    foreach(var fire in p.Devices)
                        if(fire.Item=="it_campfire" && Range(fire,d)<70)fire.Fuel=0;
                    break;
                case "it_chemical":Area(p,d,rng.Next(51),64);break;
                case "it_monitor":Area(p,d,10,120);break;
                case "it_soda":Area(p,d,5,72);break;
                default:
                    var def=Book.Get(id);
                    for(int n=rng.Next(def.Rolls,def.MaxRolls+1);n>0;n--)Give(p,"it_pottery");
                    break;
            }
            return;
        }
    }
}
