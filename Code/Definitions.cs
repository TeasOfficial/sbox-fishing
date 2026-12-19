global using System;
namespace Fishing;

public sealed class Catalog
{
    public Dictionary<string,Def> Items { get; set; } = new();
    public Dictionary<string,List<Pool>> Pools { get; set; } = new();
    public List<Dish> Wok { get; set; } = new();
    public Dictionary<string,Quest> Quests { get; set; } = new();
}

public sealed class Def
{
    public int HitPoints {get;set;}=10;
    public List<string> Sources { get; set; } = new();
    public Dictionary<string,int[]> Stock { get; set; } = new();
    public string Id { get; set; } = "";
    public string Type { get; set; } = "";
    public string Name { get; set; } = "";
    public string Hint { get; set; } = "";
    public List<string> Models { get; set; } = new();
    public List<string> Crafts { get; set; } = new();
    public int Price { get; set; }
    public int Rarity { get; set; }
    public int Durability { get; set; }
    public int Level { get; set; }
    public int Consume { get; set; }
    public int Forced { get; set; }
    public int Uses { get; set; }
    public int Hunger { get; set; }
    public int Amount { get; set; }
    public int BaitSlots { get; set; }
    public int SType { get; set; }
    public int Money { get; set; }
    public int Exp { get; set; }
    public int Duration { get; set; }
    public int HungerAdd { get; set; }
    public int Rolls { get; set; } = 1;
    public int MaxRolls { get; set; } = 1;
    public int ShopLevel { get; set; }
    public int Cost { get; set; } = -1;
    public int Boost { get; set; }
    public float MinSize { get; set; }
    public float MaxSize { get; set; }
    public bool NoSell { get; set; }
    public bool Secret { get; set; }
    public bool Carryable { get; set; } = true;
    public bool KillInWater { get; set; }
    public bool Cookable { get; set; }
    public bool CantCook { get; set; }
    public Dictionary<string,int> Loot { get; set; } = new();
    public Dictionary<string,int> Bonus { get; set; } = new();
    public Dictionary<string,float> Tags { get; set; } = new();
}

public sealed class Pool
{
    public List<string> Items { get; set; } = new();
    public int Chance { get; set; }
    public int Exp { get; set; }
    public int Level { get; set; }
    public float DepthMin { get; set; }
    public float DepthMax { get; set; } = 9999;
    public bool GroundOnly { get; set; }
}

public sealed class Dish
{
    public string Result { get; set; } = "";
    public int Priority { get; set; }
    public Dictionary<string,float> Exact { get; set; } = new();
    public Dictionary<string,float> Need { get; set; } = new();
}

public sealed class Quest
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Npc { get; set; } = "";
    public int Level { get; set; }
    public int Repeat { get; set; }
    public int Money { get; set; }
    public int Exp { get; set; }
    public int Count { get; set; }
    public int PrizeCount { get; set; }
    public List<string> Pre { get; set; } = new();
    public List<string> Rewards { get; set; } = new();
    public List<string> Pool { get; set; } = new();
    public List<string> Prizes { get; set; } = new();
    public List<Goal> Goals { get; set; } = new();
}

public sealed class Goal
{
    public string T { get; set; } = "";
    public string Key { get; set; } = "";
    public string Itm { get; set; } = "";
    public int N { get; set; }
}


public static class Book
{
    static Catalog definitions;
    static string imported;
    public static Catalog Data
    {
        get
        {
            if(definitions==null || !ReferenceEquals(imported,CatalogData.Source))
            {
                definitions=Sandbox.Json.Deserialize<Catalog>(CatalogData.Source);
                imported=CatalogData.Source;
            }
            return definitions;
        }
    }
    public static readonly string[] Skills = { "竿长", "线长", "收线", "韧性", "效率", "力量", "鱼钩", "布置" };
    public static readonly string[] Stars = { "", "普通", "绿色", "蓝色", "紫色", "金色", "炫彩" };
    public static readonly string[] Spices = { "it_salt", "it_sugar", "it_chili", "it_pepper", "it_peppersalt", "it_huajiao", "it_shenbispice" };
    public static string Id( string s ) => s?.Split('|')[0] ?? "";
    public static Def Get( string s ) => Data.Items.GetValueOrDefault( Id(s) );
    public static string Label( string s ) => Get(s)?.Name ?? "空";
    public static int Count( string s ) => int.TryParse(s?.Split('|').ElementAtOrDefault(1),out var n) ? n : 0;
    public static float Size( string s ) => float.TryParse(s?.Split('|').ElementAtOrDefault(1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n) && float.IsFinite(n) ? n : 1;
    public static int Season( string s ) => int.TryParse(s.Split("|s").ElementAtOrDefault(1),out var n) ? n : 0;
    public static double Meter(string s)
    {
        var d=Get(s);
        if(d==null || d.Type is "Bait" or "Recipe" || !int.TryParse(s.Split('|').Last(),out int m) || m<=0)return 0;
        int peak=d.Rarity*100;
        return m<=peak?(double)m/peak:-Math.Min(1,(double)(m-peak)/(peak/10));
    }
    public static int Value( string s )
    {
        var d=Get(s);
        if (d==null || d.NoSell) return 0;
        double v=d.Price;
        if(d.Type=="Creature") v=Math.Ceiling(v*Math.Round(Math.Clamp(Size(s),d.MinSize,d.MaxSize),2));
        if(d.Durability>0 && d.Type=="Recipe" && s.Contains('|')) v*=Math.Clamp( Count(s)/(double)d.Durability,0,1 );
        double m=Meter(s);
        v=m>=0?v+v*m*.5:v*(1+m)*1.5;
        return (int)Math.Ceiling(v);
    }
    public static string Detail( string s )
    {
        var d=Get(s);
        if(d==null) return "未装备";
        if(d.Type=="Creature") return $"体型 ×{Size(s):0.00}";
        if(d.Type=="Recipe") return $"耐久 {Count(s)}/{d.Durability}";
        if(d.Uses>0) return $"余 {Count(s)} 次";
        if(d.Type=="Food") return $"饱食 {d.Hunger:+0;-0;0}" + (Meter(s)>0?" · 熟":"") + (Season(s)>0?" · 调味":"");
        return Stars[d.Rarity];
    }
    public static string Cook( List<string> items )
    {
        var counts=items.GroupBy(Id).ToDictionary(g=>g.Key,g=>(float)g.Count());
        var tags=new Dictionary<string,float>();
        foreach(var s in items)
            foreach(var p in Get(s).Tags) tags[p.Key]=tags.GetValueOrDefault(p.Key)+p.Value;
        foreach(var r in Data.Wok)
            if(r.Exact.Count>0 ? r.Exact.Count==counts.Count && r.Exact.All(p=>counts.GetValueOrDefault(p.Key)==p.Value)
                : r.Need.Count>0 && r.Need.All(p=>tags.GetValueOrDefault(p.Key)>=p.Value)) return r.Result;
        return "it_dish_burnt";
    }
}
