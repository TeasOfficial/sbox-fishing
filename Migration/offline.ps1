# Run in PowerShell 7.7. In-process tests only. No engine, window, server, network, or profile writes.
$ErrorActionPreference = 'Stop'
$project=Split-Path -Parent $PSScriptRoot
$root=Split-Path -Parent $project
$code=Join-Path $project 'Code'
$compat=@'
global using System;
global using System.Collections.Generic;
global using System.Linq;
global using Sandbox;
namespace Sandbox {
    public static class Json {
        public static string Serialize<T>(T value)=>System.Text.Json.JsonSerializer.Serialize(value);
        public static T Deserialize<T>(string value)=>System.Text.Json.JsonSerializer.Deserialize<T>(value);
    }
    [AttributeUsage(AttributeTargets.Property)] public sealed class ConVarAttribute:Attribute {
        public ConVarAttribute(string name,ConVarFlags flags){}
    }
    public enum ConVarFlags { Server }
    public static class Log { public static void Warning(string s){} }
    public static class FileSystem { public static MemoryStore Data=new MemoryStore(); }
    public class MemoryStore {
        public Dictionary<string,string> Files=new();
        public bool FileExists(string path)=>Files.ContainsKey(path);
        public string ReadAllText(string path)=>Files[path];
        public void WriteAllText(string path,string data)=>Files[path]=data;
    }
}
'@
$tests=@'
namespace Fishing {
    public static class OfflineTests {
        public static void Disk() {
            var game=new Sea(new SaveGame(),1800000111,18);
            var profile=game.Join("a","player");
            const string prefix="qa-";
            Store.Flush(game.Save,prefix);
            profile.Money=762;
            Store.Flush(game.Save,prefix);
            if(Store.Load(prefix).Players["a"].Money!=762)throw new Exception("Newest snapshot not selected");
            FileSystem.Data.WriteAllText("qa-0.json","{invalid");
            if(Store.Load(prefix).Players["a"].Money!=0)throw new Exception("Backup recovery failed");
            FileSystem.Data.WriteAllText("qa-import.json",Json.Serialize(game.Save));
            FileSystem.Data.WriteAllText("qa-1.json","{invalid");
            bool refused=false;
            try {Store.Load(prefix);} catch {refused=true;}
            if(!refused)throw new Exception("Invalid snapshots fell back to obsolete import");
        }
        public static string Roundtrip(string content) {
            var state=Store.Decode(content);
            var local=Json.Serialize(state);
            if(Json.Serialize(Store.Decode(local))!=local) throw new Exception("Round trip mismatch");
            return $"PASS migration: {state.Players.Count} profiles, {state.Players.Values.Sum(v=>v.Vault.Count)} stored items, {state.Market.Count} listings";
        }
    }
}
'@
$units = 'CatalogData','WaterMap','Footfalls','Definitions','State','Angling','LineFight','Economy','Inventory','Wildlife','Specials','ThrownItems','BehaviorChecks','FishingChecks','Checks'
$parts=foreach($file in $units) {
    $src=Get-Content -LiteralPath (Join-Path $code ($file+'.cs')) -Raw
    $src=$src.Replace('global using System;','').Replace('namespace Fishing;','namespace Fishing {')
    $src+"}"
}
if (-not ('Fishing.OfflineTests' -as [type])) {
    Add-Type -TypeDefinition ($compat + [Environment]::NewLine + ($parts -join [Environment]::NewLine) + [Environment]::NewLine + $tests) -Language CSharp
}
[Fishing.Checks]::Run()
[Fishing.OfflineTests]::Disk()
Write-Output 'PASS in-memory save recovery: latest valid snapshot, damaged primary, damaged pair'
$source=Join-Path $root 'sbox dedicated server/data/local/fishing/fishing-import.json'
if(Test-Path -LiteralPath $source) { [Fishing.OfflineTests]::Roundtrip([System.IO.File]::ReadAllText($source)) }
