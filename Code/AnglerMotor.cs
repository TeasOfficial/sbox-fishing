using Sandbox.Movement;
namespace Fishing;

// Each connection has one host-owned physics body. Clients still send controls, never coordinates.
public sealed class AnglerMotor : IDisposable
{
    readonly GameObject actor;
    readonly Rod rod;
    readonly MoveModeSwim swim;
    readonly Footfalls steps=new();
    readonly bool local;
    Vector3 published;
    bool jumped;
    public PlayerController Controller {get;}
    static readonly Vector3 Datum=Vector3.Up*WaterMap.Datum;

    public AnglerMotor(Scene scene,Rod r,bool localInput)
    {
        rod=r;local=localInput;
        actor=scene.CreateObject(false);
        actor.Name="Fishing · Walker";
        actor.Flags|=GameObjectFlags.NotSaved|GameObjectFlags.NotNetworked;
        published=Position(r.Pose);
        actor.WorldPosition=published+Datum;
        Controller=actor.AddComponent<PlayerController>();
        // Harbor owns the mouse, use key, camera and viewmodel. Do not install a second camera.
        Controller.UseCameraControls=false;
        Controller.UseLookControls=false;
        Controller.UseAnimatorControls=false;
        Controller.EnablePressing=false;
        Controller.UseInputControls=false;
        Controller.EnableFootstepSounds=true;
        Controller.EyeAngles=new Angles(r.Pose.Pitch,r.Pose.Yaw,0);
        actor.GetOrAddComponent<MoveModeWalk>();
        swim=actor.GetOrAddComponent<MoveModeSwim>();
        swim.SwimLevel=.42f;
        actor.Enabled=true;
    }

    public void Dispose()
    {
        if(actor.IsValid())actor.Destroy();
    }
    static Vector3 Position(Seat seat)=>new(seat.X,seat.Y,seat.Z);

    // Only explicit game events (teleports, respawns) move the body directly.
    void Relocate(Seat seat)
    {
        var requested=Position(seat);
        if(requested==published)return;
        swim.CancelExit();
        Controller.Body.Velocity=Vector3.Zero;
        Controller.WishVelocity=Vector3.Zero;
        actor.WorldPosition=requested+Datum;
        actor.Transform.ClearInterpolation();
        published=requested;
        steps.Reset();
        jumped=false;
    }

    public void Drive(bool blocked)
    {
        var pc=Controller;
        if(!pc.IsValid() || !pc.Body.IsValid())return;
        var s=rod.Pose;
        Relocate(s);
        pc.EyeAngles=new Angles(s.Pitch,s.Yaw,0);
        bool wet=pc.IsSwimming;
        bool disabled=blocked || rod.InputAge>1;
        bool up=!disabled && rod.Vertical>0;
        bool down=!disabled && rod.Vertical<0;
        bool rising=up && !jumped;
        jumped=up;

        // Native input handles local acceleration, jumping, coyote time and crouch transitions.
        pc.UseInputControls=local && !disabled && !wet;
        if(s.Lift>0)
        {
            pc.Jump(Vector3.Up*s.Lift);
            s.Lift=0;
        }
        if(pc.UseInputControls)return;

        var input=disabled?Vector3.Zero:new Vector3(rod.MoveX,rod.MoveY,0).ClampLength(1);
        var direction=new Angles(0,s.Yaw,0).ToRotation()*input;
        if(wet)
        {
            if(pc.IsDucking)pc.UpdateDucking(false);
            // Swim mode supplies water drag, contacts and ledge exits. Rest at the surface
            // when idle so browsing a fishing menu won't leave the angler submerged.
            float rise=down?-245:up && s.Z< -46?265:Math.Clamp((-40-s.Z)*9,-95,205);
            if(!swim.IsExitingWater)
                pc.WishVelocity=direction*(s.Fast?pc.RunSpeed:220)+Vector3.Up*rise;
            return;
        }
        if(!local && pc.IsDucking!=down)pc.UpdateDucking(down);
        float speed=pc.IsDucking?pc.DuckedSpeed:s.Fast?pc.RunSpeed:pc.WalkSpeed;
        pc.WishVelocity=direction*speed;
        if(!local && rising && pc.IsOnGround)pc.Jump(Vector3.Up*pc.JumpSpeed);
    }

    public void Sample()
    {
        var pc=Controller;
        if(!pc.IsValid() || !pc.Body.IsValid())return;
        var s=rod.Pose;
        Relocate(s);
        var at=actor.WorldPosition-Datum;
        if(!float.IsFinite(at.x+at.y+at.z) || at.z< -WaterMap.Bed-80 ||
            Math.Abs(at.x)>WaterMap.SeaExtent || Math.Abs(at.y)>WaterMap.SeaExtent)
        {
            WaterMap.Spawn(s,s.SpawnIndex);
            rod.Clear();
            Relocate(s);
            return;
        }
        var delta=(at-published).WithZ(0).Length;
        published=at;
        s.X=at.x;s.Y=at.y;s.Z=at.z;
        s.EyeHeight=Math.Clamp(pc.EyePosition.z-actor.WorldPosition.z,12,80);
        s.Grounded=pc.IsOnGround && !pc.IsSwimming;
        s.Swimming=pc.IsSwimming;
        // Fishing has no full-body animator, so drive the engine's footstep events by
        // actual ground travel. Walking into a wall, swimming and falling produce no gait.
        int foot=steps.Advance(delta,pc.Velocity.WithZ(0).Length,pc.Velocity.z,s.Grounded,s.Swimming,pc.IsDucking);
        if(foot<0 || pc.GroundSurface==null)return;
        float volume=pc.IsDucking?.32f:foot==2?.9f:s.Fast?.92f:.7f;
        // PlayerController already plays both feet on landing. Only remote listeners need that event.
        if(foot!=2 && !Application.IsHeadless && pc.EnableFootstepSounds)
            pc.PlayFootstepSound(actor.WorldPosition,volume,foot);
        if(Networking.IsActive && Connection.All.Any(c=>c!=Connection.Local))
            FishingNet.Footstep(actor.WorldPosition,pc.GroundSurface.ResourceName,foot,volume);
    }
}
