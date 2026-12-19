namespace Fishing;

// Produces left/right (0/1), a landing (2), or silence (-1) from physical travel.
// Position samples can repeat at render rates above the physics tick.
public sealed class Footfalls
{
    float phase,fallSpeed;
    int next;
    public void Reset(){phase=fallSpeed=0;next=0;}
    public int Advance(float distance,float speed,float vertical,bool grounded,bool swimming,bool crouched)
    {
        if(swimming || distance>96 || !float.IsFinite(distance+speed+vertical))
        {
            Reset();
            return -1;
        }
        if(!grounded)
        {
            phase=0;
            fallSpeed=Math.Max(fallSpeed,-vertical);
            return -1;
        }
        bool land=fallSpeed>145;
        fallSpeed=0;
        if(land)return 2;
        if(speed<10){phase=0;return -1;}
        if(distance<=0)return -1;
        float length=crouched?38:Math.Clamp(29+.21f*speed,42,96);
        phase+=distance/length;
        if(phase<1)return -1;
        phase%=1;
        int foot=next;
        next=1-next;
        return foot;
    }
}
