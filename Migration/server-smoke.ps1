# Run a short private dedicated QA instance and always stop just the child we started.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$dir = Join-Path $root 'sbox dedicated server'
$game = Join-Path $root 'fishing/fishing.sbproj'
$logs = Join-Path $root '.sbox/fishing-dev'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
if (Get-Process -Name sbox-server -ErrorAction SilentlyContinue) {throw 'A server is already running. Refusing to disturb it.'}
$stdout = Join-Path $logs 'smoke.log'
$stderr = Join-Path $logs 'smoke-error.log'
$proc = Start-Process -FilePath (Join-Path $dir 'sbox-server.exe') -WorkingDirectory $dir -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr -ArgumentList ('+game "'+$game+'" +hostname "Fishing QA" +fishing_selftest 1')
try {
    for($i=0;$i -lt 160;$i++) {
        Start-Sleep -Seconds 1
        $out = Get-Content -LiteralPath $stdout -Raw
        if ($out -match '\[Fishing\] Host ready' -and $out -match 'Server started!') {
            Start-Sleep -Seconds 1
            break
        }
        if ($proc.HasExited) {break}
    }
    if ($out -notmatch '\[Fishing\] PASS' -or $out -notmatch '\[Fishing\] Host ready' -or $out -notmatch 'Server started!') {throw "Host validation failed. Check $stdout and $stderr"}
    Start-Sleep -Seconds 2
} finally {
    Get-Content -LiteralPath $stdout | Select-String '\[Fishing\]|[Ee]rror \||[Ee]xception|game.load|Bootstrap Networking'|Select-Object -Last 16|ForEach-Object {$_.Line}
    if (!$proc.HasExited){Stop-Process -InputObject $proc}
}

