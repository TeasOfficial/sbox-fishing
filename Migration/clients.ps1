# Run after play_start in a private fishing editor session. Only joins the selected editor's local socket.
param([Parameter(Mandatory)][int]$EditorId,[ValidateRange(1,1)][int]$Guests=1)
$ErrorActionPreference='Stop'
if(Get-Process -Name sbox -ErrorAction SilentlyContinue){throw 'A game client is already running. No more guests will be launched.'}
$engine=$env:FACEPUNCH_ENGINE
$editor=Get-Process -Id $EditorId
if ($editor.ProcessName -ne 'sbox-dev') {throw 'Expected a local editor PID.'}
$log=Join-Path $engine 'logs/sbox-dev.log'
$clients=@()
$flag=Join-Path $PSScriptRoot "../../.sbox/fishing-dev/done-$PID"
Write-Output "Early stop marker $flag"
try{
    for($guest=1;$guest -le $Guests;$guest++) {
        $tcp=Get-NetTCPConnection -LocalPort 55333 -State Listen -ErrorAction SilentlyContinue|Where-Object OwningProcess -eq $EditorId
        if(!$tcp){throw 'Selected editor is not listening locally. Start Play first.'}
        $offset=(Get-Content $log).Count
        $client=Start-Process -FilePath (Join-Path $engine 'sbox.exe') -ArgumentList ("-joinlocal +instanceid "+($guest+1)+" -sw -720 -mcp +fps_max 24") -WorkingDirectory $engine -WindowStyle Hidden -PassThru
        $clients+=$client
        Write-Output "Launched $($client.Id)"
        $success=$false
        for($n=0;$n -lt 125;$n++){
            Start-Sleep -Seconds 1
            if($client.HasExited -or $editor.HasExited -or (Test-Path -LiteralPath $flag)){break}
            $lines=(Get-Content $log | Select-Object -Skip $offset) -join ' '
            if($lines.Contains("client profile confirmed $guest/4")){$success=$true;break}
        }
        if(!$success){throw "No profile acknowledgement from guest $guest"}
        Write-Output "Profile received by $guest guest(s)"
    }
    for($n=0;$n -lt 150;$n++){
        if($editor.HasExited -or (Test-Path -LiteralPath $flag)){break}
        Start-Sleep -Seconds 1
    }
}finally{
    foreach($client in $clients){if(!$client.HasExited){Stop-Process -InputObject $client}}
}
