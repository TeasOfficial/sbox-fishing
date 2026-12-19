namespace Fishing;

public static class FishingChecks
{
    public static void Run(Action<bool,string> check)
    {
        double last=0;
        for(int level=0;level<=100;level++)
        {
            var q=Sea.Probability(50,level*.006f+.06f);
            check(q>last && q<.06,"smooth efficiency "+level);
            last=q;
        }
        check(Sea.Probability(1,1)==1 && Sea.Probability(50,-1)==.02 && Sea.Probability(50,10)<.201,"efficiency limits");
        var sea=new Sea(new SaveGame(),1800000000,901);
        var p=sea.Join("solo","solo");
        var rod=new Rod();
        var s=rod.Pose;
        void Tick(int n=1)
        {
            for(int k=0;k<n;k++){rod.InputAge=0;sea.Step(p,rod,.02f);}
        }
        void Cast(int practice=0)
        {
            rod.Clear();s.Fast=false;s.Drill=practice;s.X=735;s.Y=0;s.Z=1;
            sea.Control(p,rod,"charge");s.Charge=1;sea.Control(p,rod,"throw");
            Tick(35);
        }
        p.Up[6]=4;s.X=725;s.Y=0;s.Z=1;
        sea.Control(p,rod,"charge");sea.Control(p,rod,"throw");Tick(38);
        check(s.Lines.Count==5 && s.Lines.All(l=>WaterMap.Ocean(l.X,l.Y)) && s.Lines.Select(l=>l.Y).Distinct().Count()==5,
            "near-edge tap cast keeps every hook in open water");
        rod.Clear();p.Up[6]=0;
        foreach(var bait in Book.Get("it_bait1").Loot.Keys.Concat(new[]{"","ba_junk"}))
        {
            p.Bait=bait;Cast();Tick(65);
            check(s.Stage==3 && p.Bait==bait,"no instant first bite "+bait);
            Tick(70);
            check(s.Bites==1 && rod.Catch.Single().Item=="cr_fish|1.0|0" && s.Gull==0 && s.Sonar=="","first fish "+bait);
            check(s.Lines[0].Visible=="" && !Sandbox.Json.Serialize(s).Contains("cr_fish"),"deep identity hidden");
            sea.Control(p,rod,"reset");
            check(p.TCatch==0 && p.TExp==0 && s.Lines.Count==0,"abort does not pay");
        }
        p.Bait="";Cast();Tick(136);rod.Wind=true;Tick(140);
        check(s.Stage==0 && p.TCatch==1 && p.Devices.Single().Item=="cr_fish|1.0|0" && p.TExp==15,"first catch is a living fish");
        p.Bait="ba_forcedgold|5";
        string before=Sandbox.Json.Serialize(p);
        Cast(1);Tick(72);
        check(s.Bites==1 && s.Lines[0].Load==Pull.Rare,"practice golden fish");
        rod.Wind=true;s.Fast=true;
        Tick(110);
        check(s.Stage==0 && rod.Note.Contains("拉断"),"uninterrupted fast reel breaks on rare fish");
        for(int mode=1;mode<=3;mode++)
        {
            Cast(mode);Tick(mode==3?122:65);
            if(mode==3)
            {
                check(s.Lines.Count==6 && s.Bites==6 && s.Lines.Select(v=>v.Y).Distinct().Count()==6,"independent splash locations");
                check(s.Lines.Select(v=>v.Load).Distinct().Count()>=4,"mixed hook loads");
            }
            bool sawWarning=false,sawJump=false,sawRelief=false,different=false;
            float peak=0;
            for(int k=0;k<900 && s.Stage>0;k++)
            {
                var active=s.Lines.Where(l=>!l.Gone).ToArray();
                sawWarning|=active.Any(l=>l.Warn);
                sawJump|=active.Any(l=>l.Run && l.Visible!="");
                different|=active.Select(l=>l.Depth).Distinct().Count()>1;
                bool run=active.Any(l=>l.Run);
                rod.Pay=run && s.Tension>.02f;
                rod.Wind=!run; // React at the burst, after tension has built up.
                float old=s.Tension;
                Tick();
                if(s.Stage>0 && run && s.Tension<old)sawRelief=true;
                peak=Math.Max(peak,s.Tension);
            }
            check(s.Stage==0 && rod.Note.StartsWith("练习完成") && s.Drill==0,"controlled landing "+mode);
            check(sawWarning && sawJump && sawRelief && peak<1,$"telegraph, release, recovery {mode} warn={sawWarning} jump={sawJump} relief={sawRelief} peak={peak}");
            check(mode!=3 || different,"independent hook depth");
            check(Sandbox.Json.Serialize(p)==before,"practice has no rewards, consumption or profile changes "+mode);
        }
        // Interruption after the easy hook reaches the pier must never settle it twice.
        Cast(3);Tick(122);rod.Wind=true;Tick(105);
        check(s.Lines.Any(v=>v.Gone) && s.Lines.Any(v=>!v.Gone) && s.Bites==6,"secured hooks wait for last line");
        sea.Control(p,rod,"reset");
        check(Sandbox.Json.Serialize(p)==before && s.Lines.Count==0,"practice cancelled mid-retrieve");
        p.Up[6]=2;Cast();
        check(s.Bites==3 && Book.Count(p.Bait)==2,"three distinct bait charges");
        for(int i=0;i<3;i++)rod.Tracks[i].Attach(new Bite("it_wood",5));
        s.Gull=0;
        s.Lines[1].Tension=.999f;s.Lines[1].X+=200;
        Tick();
        check(s.Stage==4 && s.Bites==2 && s.Lines[1].Gone,"one break leaves two hooks live");
        rod.Wind=true;Tick(120);
        check(s.Stage==0 && p.TCatch==3 && p.Journal["it_wood"]==2 && p.TExp==25,"settle survivors once");
        Tick(100);
        check(p.TCatch==3 && s.Bites==0 && s.Lines.Count==0,"no duplicate award");
        p.Up[6]=0;p.Bait="ba_forcedgold|1";
        Cast();rod.Tracks.Single().Attach(new Bite("it_wood",1));rod.Bird="cr_crow";s.Gull=1;rod.Threat=rod.Tracks[0];
        sea.Control(p,rod,"reset");
        rod.Wind=true;Tick(450);
        check(p.TCatch==5 && p.Journal["cr_crow"]==1 && p.Bait=="",$"repelled bird shares its hook total={p.TCatch} bait={p.Bait} result={rod.Note}");
        Cast(2);Tick(72);rod.Wind=true;Tick(40);
        rod.InputAge=1.01f;sea.Step(p,rod,.02f);
        check(!rod.Wind && !rod.Pay && !s.Fast,"stale input stops winding");
        s.Oxygen=.01f;s.Z=-140;Tick();
        check(s.Stage==0 && s.Lines.Count==0 && p.TCatch==5,"oxygen reset releases every hook");
    }
}
