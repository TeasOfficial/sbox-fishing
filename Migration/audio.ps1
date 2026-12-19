# Copy only audio references resolved inside the supplied resource addon.
param([Parameter(Mandatory)][string]$ResourceRoot)
$ErrorActionPreference='Stop'
$dst=Join-Path (Split-Path -Parent $PSScriptRoot) 'Assets/sounds/fishing'
New-Item -ItemType Directory -Path $dst -Force | Out-Null
$paths=Import-Csv (Join-Path $PSScriptRoot 'references.csv') | Where-Object { $_.'定位结果' -eq '资源包' -and $_.'Lua 静态引用路径' -like 'sound/*.wav' } | ForEach-Object { $_.'Lua 静态引用路径' }
$paths=@($paths)+@('sound/buttons/achievement_earned.wav','sound/buttons/blip2.wav')
$seen=@{}
foreach($path in $paths){
    if ($path -notmatch '^sound/[a-z0-9_/]+\.wav$') { throw "Unexpected sound path $path" }
    $file=Split-Path -Leaf $path
    if ($seen.ContainsKey($file)){throw "Duplicated name $file"}
    $seen[$file]=$true
    $src=Join-Path $ResourceRoot $path
    $out=Join-Path $dst $file
    if(Test-Path -LiteralPath $out){
        if((Get-FileHash -LiteralPath $out).Hash -ne (Get-FileHash -LiteralPath $src).Hash){throw "Existing file differs $file"}
    }else{Copy-Item -LiteralPath $src -Destination $out}
}
Write-Output "PASS $($seen.Count) sounds"
