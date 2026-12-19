namespace Fishing;

// Pure domain tests: never touch active player state.
public static class Checks
{
    public static string Run()
    {
        int checks=0,recipes=0;
        void Check(bool condition,string reason)
        {
            if(!condition) throw new Exception($"Fishing check {checks+1}: {reason}");
            checks++;
        }
        FishingChecks.Run(Check);
        var db=Book.Data;
        Check(db.Items.Count==313 && db.Pools.Values.Sum(x=>x.Count)==119 && db.Wok.Count==11 && db.Quests.Count==3,"catalog");
        var game=new Sea(new SaveGame(),1800000050,12345);
        var rod=new Rod();rod.Pose.X=735;rod.Pose.Z=WaterMap.Deck;
        var player=game.Join("a","Test A");
        string Act(string op,int i=0,int n=0,string key="")=>game.Act("a",rod,op,i,n,key);
        foreach(var d in db.Items.Values)
        {
            var made=game.Make(d.Id);
            Check(Book.Get(made)==d && Book.Value(made)>=0 && d.Loot.Keys.All(db.Items.ContainsKey),d.Id);
            for(int r=0;r<d.Crafts.Count;r++)
            {
                var parts=d.Crafts[r].Split('&');
                player.Bag=new(){made};
                player.Bag.AddRange(parts.SkipLast(1).Select(game.Make));
                Act("craft",0,r);
                Check(Book.Id(player.Bag.Last())==parts.Last() && player.Bag.Count==(d.Type=="Recipe" && Book.Count(made)==1?1:2),d.Id+" craft "+r);
                recipes++;
            }
        }
        Check(recipes==251,"all recipes");
        foreach(var d in db.Wok.Where(x=>x.Exact.Count>0))
        {
            var input=d.Exact.SelectMany(pair=>Enumerable.Repeat(pair.Key,(int)pair.Value)).ToList();
            Check(Book.Cook(input)==d.Result,"wok "+d.Result);
        }
        Check(Book.Cook(new(){"it_egg","it_egg"})=="it_dish_omelette","exact before tags");
        Check(Book.Cook(new(){"it_rawmeat","it_potato","it_apple"})=="it_dish_feast","mixed dish");
        Check(Book.Cook(new(){"it_rawmeat","it_rawmeat"})=="it_dish_meatstew","meat");
        Check(Book.Cook(new(){"it_apple","it_orange","it_banana"})=="it_dish_fruitplate","fruit");
        Check(Book.Cook(new(){"it_potato","it_mush1"})=="it_dish_fryveg","veg");
        player.Bag=new(){"it_wok","it_salt","it_egg","it_pepper"};
        Act("cook",key:"1,2,3");
        Check(player.Bag.Last()=="it_dish_friedegg|s9","spice mask");
        player.Hunger=10;Act("use",1);
        Check(player.Hunger>=30 && game.Buff(player,"it_pepper"),"spices");
        player.Bag=new(){"it_bait1","re_basic|25"};
        Act("break");Check(player.Bag.Count==4 && player.Bag.Skip(1).All(x=>Book.Get(x).Type=="Bait"),"starter");
        Act("buy",key:"ba_junk");Act("use",4);Check(player.Bait=="ba_junk","equipment");
        string before=Sandbox.Json.Serialize(player.Bag);
        Act("craft",0,0);Act("craft",-999,0);Act("sell",999);Act("buy",key:"it_auto");
        Check(before==Sandbox.Json.Serialize(player.Bag),"invalid actions leave inventory intact");
        player.Bait=game.Make("ba_forcedgold");
        player.Up[6]=5;
        game.Control(player,rod,"charge");
        for(int j=0;j<80;j++)game.Step(player,rod,.02f);
        game.Control(player,rod,"throw");
        for(int j=0;j<50;j++)game.Step(player,rod,.02f);
        Check(rod.Catch.Count>=5 && rod.Catch.Take(5).All(x=>Book.Get(x.Item).Rarity==5) && player.Bait=="" && player.TCatch==0,"five charges, six hooks");
        rod.Wind=true;rod.InputAge=0;
        for(int j=0;j<125 && rod.Pose.Stage!=0;j++){rod.InputAge=0;game.Step(player,rod,.02f);}
        Check(player.TCatch>=5 && rod.Pose.Stage==0 && player.Journal.Values.Sum()==player.TCatch,"landing");
        var total=player.TCatch;
        game.Control(player,rod,"reset");
        Check(total==player.TCatch,"no double catch");
        var buyer=game.Join("b","Test B");var c=game.Join("c","Test C");var other=game.Join("d","Test D");
        buyer.Money=c.Money=1000;player.Money=1000;
        player.Bag=new(){"cr_fish|1.3|0"};
        Check(Book.Value(player.Bag[0])==130,"size pricing");
        Act("list",0,100);var id=game.Save.Market.Single().Id;
        game.Act("b",new Rod(),"trade",id);game.Act("c",new Rod(),"trade",id);
        Check(buyer.Money==900 && c.Money==1000 && buyer.Bag.Last()=="cr_fish|1.3|0" && player.Pending==100 && player.Money==995,"one settlement");
        Act("income");Act("income");
        Check(player.Money==1095 && player.Pending==0,"claim once");
        Act("quest",key:"tk_smm5py");Check(player.Active.Count==0,"merchant distance");
        rod.Pose.X=WaterMap.MerchantX;rod.Pose.Y=WaterMap.MerchantY;
        Act("quest",key:"tk_0eeul0");Check(player.Active.Count==0,"prerequisite");
        game.Experience(player,1000);
        Act("quest",key:"tk_smm5py");Act("quest",key:"tk_smm5py");Act("quest",key:"tk_smm5py");
        Check(player.Completed.Count==1 && player.Money==1195,"one quest payout");
        foreach(string q in new[]{"tk_0eeul0","tk_nildop"})
        {
            Act("quest",key:q);Act("quest",key:q);Check(player.Active.Contains(q),"hand missing");
            player.Bag.Add(game.Make("cr_fish"));Act("quest",key:q);Check(player.Completed.Contains(q),"hand");
        }
        player.Bag=Enumerable.Repeat("it_wood",20).ToList();game.Give(player,"it_stone");
        Check(player.Temp.Count==1,"overflow");
        Act("store");Act("claim");Check(player.Vault.Count==1 && player.Temp.Count==0 && player.Bag.Count==20,"vault");
        player.Seconds=3600;Act("daily");Act("daily");Check(player.Streak==1 && player.Temp.Count==1,"daily");
        rod.Pose.X=735;rod.Pose.Y=0;
        player.Bag=new(){"it_auto","ba_forcedblue|5"};Act("use");var device=player.Devices.Single();
        Act("put",device.Id,0);game.Clock(game.Now+1);game.Second(player);
        Check(device.Contents.Count==5 && device.Baits.Count==0,"automatic fishing");
        Act("recall",device.Id);Check(player.Devices.Count==0 && player.Bag.Count==6,"device recovery");
        game.Clock(game.Now+130000);game.Second(player);
        Check(player.Temp.Count==0 || Book.Value(player.Temp[0].Item)==0,"temp expiry");
        var saved=Store.Decode(Sandbox.Json.Serialize(game.Save));
        Check(saved.Players.Count==4 && saved.Players["a"].Bag.SequenceEqual(player.Bag) && saved.Players["a"].Money==player.Money,"four-profile round trip");
        var rods=new[]{new Rod(),new Rod(),new Rod(),new Rod()};
        var profiles=game.Save.Players.Values.ToArray();
        for(int i=0;i<4;i++)
        {
            var r=rods[i];var p=profiles[i];r.Pose.X=735;r.Pose.Y=i*60-90;r.Pose.Z=WaterMap.Deck;
            game.Control(p,r,"charge");r.Pose.Charge=.9f;game.Control(p,r,"throw");
        }
        for(int frame=0;frame<3000;frame++)for(int i=0;i<4;i++)
        {
            var r=rods[i];r.InputAge=0;r.Wind=r.Pose.Bites>0;
            game.Step(profiles[i],r,.02f);
        }
        Check(rods.All(x=>x.Pose.Stage==0) && profiles.All(x=>x.TCatch>0),"four simultaneous fishing sessions");
        var shopGame=new Sea(new SaveGame(),1800000050,100);
        var merchant=shopGame.Join("vendor","shop");
        var tradeRod=new Rod();tradeRod.Pose.X=735;tradeRod.Pose.Z=WaterMap.Deck;
        string Trade(string op,int i=0,int n=0,string key="")=>shopGame.Act("vendor",tradeRod,op,i,n,key);
        int offers=0;
        foreach(var def in db.Items.Values.Where(x=>x.Stock.Count!=0))
        {
            merchant.Bag=new(){def.Id};Trade("use");
            var vendor=merchant.Devices.Last();
            foreach(var offer in def.Stock)
            {
                merchant.Money=1000000;merchant.Level=100;
                Trade("vendor",vendor.Id,key:offer.Key);
                Check(merchant.Money==1000000-offer.Value[0] && Book.Id(merchant.Bag.Last())==Book.Id(offer.Key),"vendor "+offer.Key);
                offers++;
            }
        }
        Check(offers==23 && db.Items.Count==313 && db.Items.Values.All(x=>x.Sources.Count>0 && x.Models.Count==x.Sources.Count),"source meshes and vendors");
        merchant.Bag=new(){"it_drift","it_drift"};
        Trade("write",key:"海风");Check(Trade("read").Contains("海风") && shopGame.Save.Bottles.Count==0,"bottle once");
        merchant.Bag=new(){"it_wood","it_stove2","it_phone","it_runeice"};
        tradeRod.Pose.X=675;
        Trade("drop");var loose=merchant.Devices.Last();
        var guest=shopGame.Join("guest","guest");int guestCount=guest.Bag.Count;
        shopGame.Act("guest",tradeRod,"pickup",loose.Id);
        Check(guest.Bag.Count==guestCount && merchant.Devices.Contains(loose),"unowned drop");
        Trade("pickup",loose.Id);Trade("pickup",loose.Id);
        Check(merchant.Bag.Count==4 && merchant.Bag.Last()=="it_wood","unique pickup");
        Trade("use");Trade("use");Trade("use");
        int raw=Book.Value("it_wood");
        tradeRod.Pose.Id="vendor";
        Trade("grill");
        var grill=merchant.Devices.First(d=>d.Item=="it_stove2");
        Check(grill.Contents.Single()=="it_wood" && merchant.Bag.Count==0,"grill reserves item");
        for(int j=0;j<50;j++)shopGame.Simulate(new[]{tradeRod.Pose},.1f);
        Trade("take",grill.Id);
        Check(Book.Meter(merchant.Bag[0])==1 && Book.Value(merchant.Bag[0])==(int)Math.Ceiling(raw*1.5),"grill");
        Trade("cool");Check(merchant.Bag[0]=="it_wood","ice rune");
        merchant.Bait="ba_forcedblue|1";
        tradeRod.Pose.X=735;
        shopGame.Control(merchant,tradeRod,"charge");tradeRod.Pose.Charge=1;
        shopGame.Control(merchant,tradeRod,"throw");
        for(int j=0;j<60;j++)shopGame.Step(merchant,tradeRod,.02f);
        Check(tradeRod.Pose.Sonar.Length>0,"phone");
        shopGame.Control(merchant,tradeRod,"reset");tradeRod.Clear();
        tradeRod.Pose.X=980;tradeRod.Pose.Z=-90;
        for(int n=0;n<510;n++){tradeRod.Vertical=-1;tradeRod.InputAge=0;shopGame.Step(merchant,tradeRod,.02f);}
        Check(Sea.Pier(tradeRod.Pose.X,tradeRod.Pose.Y) && tradeRod.Pose.Oxygen>0,"respawn on pier");
        merchant.Bag=new(){"it_wood"};Trade("list",0,raw);
        shopGame.Clock(shopGame.Now+604801);
        Check(shopGame.Save.Market.Count==0 && merchant.Temp.Last().Item=="it_wood","return expired listing");
        bool invalid=false;
        try{Store.Decode("{\"Version\":1,\"Players\":{\"bad\":{\"Bag\":[\"it_absent\"]}}}");}
        catch{invalid=true;}
        Check(invalid,"unknown class refused");
        var lab=new Sea(new SaveGame(),1800000000,724);
        var account=lab.Join("solo","test");
        var hand=new Rod();
        hand.Pose.X=675;hand.Pose.Z=WaterMap.Deck;
        string Use(string op,int i=0,string key="")=>lab.Act("solo",hand,op,i,0,key);
        account.Bag=new(){"it_atm","it_miner","it_server","it_rock","it_wish"};
        account.Money=150;
        Use("use");Use("use");Use("use");
        int atm=account.Devices[0].Id;
        Use("deposit",atm);
        Check(account.Money==50 && account.Devices[0].Balance==100,"deposit conservation");
        for(int i=0;i<60;i++){lab.Clock(lab.Now+1);lab.Second(account);}
        Check(account.Devices[0].Balance==101 && account.Devices[1].Balance==30 && account.Devices[2].Balance==3,"device timers");
        Use("collect",atm);Use("recall",atm);Use("recall",atm);
        Check(account.Money==151,"interest and recall exactly once");
        Use("drop");int rock=account.Devices.Last().Id;
        account.Up[5]=10;
        Check(lab.Strength(account)==50,"crowbar level 10");
        account.Hunger=0;account.Buffs["it_chili"]=lab.Now+10;
        Check(lab.Strength(account)==30,"chili and hunger");
        int start=account.Bag.Count;
        for(int i=0;i<15;i++)Use("hit",rock);
        Check(account.Bag.Count>=start+3 && !account.Devices.Any(x=>x.Id==rock),"breakable");
        Use("wish",0,"it_wish");Use("wish",0,"it_wood");Use("wish",0,"it_auto");
        Check(account.Bag[0]=="it_wood","wish only once");
        var waters=new Sea(new SaveGame(),1800000010,580);
        var client=waters.Join("local","guest");
        var simulated=new Rod();
        simulated.Pose.X=735;simulated.Pose.Z=WaterMap.Deck;client.Bait="ba_forcedgold|5";
        waters.Control(client,simulated,"charge");
        simulated.Pose.Charge=.9f;
        waters.Control(client,simulated,"throw");
        for(int i=0;i<75;i++)waters.Step(client,simulated,.02f);
        Check(simulated.Pose.Bites==1,"remote bite");
        for(int i=0;i<120;i++)
        {
            if(i%3==0)simulated.SetReel(true);
            simulated.SetReel(false);
            simulated.InputAge=0;
            waters.Step(client,simulated,.02f);
        }
        Check(simulated.Pose.Stage==0 && client.TCatch==1 && Book.Count(client.Bait)==4,"reel with interleaved inputs");
        foreach(var offer in db.Items.Values.Where(d=>d.Cost>=0))
        {
            client.Bag.Clear();client.Money=1000000; client.Level=100;
            waters.Act("local",simulated,"buy",key:offer.Id);
            Check(client.Bag.Count==1 && Book.Id(client.Bag[0])==offer.Id && client.Money==1000000-offer.Cost,"shop "+offer.Id);
        }
        foreach(var crate in db.Items.Values.Where(d=>d.Loot.Count!=0 && !d.NoSell))
        {
            client.Bag=new(){crate.Id};client.Temp.Clear();client.Devices.Clear();
            waters.Act("local",simulated,"break");
            int amount=client.Bag.Count+client.Temp.Count+client.Devices.Count;
            Check(amount>=crate.Rolls && amount<=crate.MaxRolls && client.Bag.All(x=>Book.Get(x)!=null),"open "+crate.Id);
        }
        BehaviorChecks.Run(Check);
        return $"PASS {checks} checks | {recipes} crafts | 11 wok dishes | {offers} vendor offers | 4 simulated anglers | {profiles.Sum(x=>x.TCatch)} landed | 21 species | gm_water";
    }

    [ConVar("fishing_selftest",ConVarFlags.Server)]
    public static bool OnStartup {get;set;}
}
