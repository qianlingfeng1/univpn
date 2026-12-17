# Read-only. Do not collect any gateway, account or credential data.
$ErrorActionPreference='Stop'
$base='C:\Program Files\UniDeskNative'
$device=Get-Content "$base\device.json" -Raw | ConvertFrom-Json
$adapters=Get-NetAdapter -IncludeHidden | Where-Object DriverFileName -eq 'tap0901.sys'
$tcp=Get-NetTCPConnection -ErrorAction Stop | Where-Object LocalAddress -eq '127.0.0.1'
$channels=@()
$expected=Join-Path $env:LOCALAPPDATA 'UniDeskPortable\ui\UniVPN.exe'
$fronts=@(Get-Process -Name UniVPN,UDskB2,UniDesk -ErrorAction SilentlyContinue)
$ui=$fronts | Where-Object Path -eq $expected | Select-Object -First 1
foreach($slot in 'A','B'){
 if($slot -eq 'A'){$tag='UDskA1';$guid=$device.Original;$rpc=29291;$port=19261}
 else{$tag='UDskB2';$guid=$device.Guid;$rpc=29292;$port=19262}
 $tap=$adapters | Where-Object InterfaceGuid -eq $guid
 $engine=Get-Process -Name ($tag+'CS') -ErrorAction SilentlyContinue
 $svc=Get-Process -Name ($tag+'PromoteService') -ErrorAction SilentlyContinue
 $listens=@($tcp | Where-Object { $_.State -eq 'Listen' -and (($_.OwningProcess -eq $engine.Id -and $_.LocalPort -eq $port) -or ($_.OwningProcess -eq $svc.Id -and $_.LocalPort -eq $rpc)) })
 $uiSockets=@($tcp | Where-Object { $_.State -eq 'Established' -and $_.OwningProcess -eq $ui.Id -and $_.RemotePort -in $rpc,$port })
 $ok=($listens.Count -eq 2 -and ($uiSockets | Where-Object RemotePort -eq $rpc) -and ($uiSockets | Where-Object RemotePort -eq $port))
 $r=@()
 if($tap){$r=@(Get-NetRoute -InterfaceIndex $tap.ifIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object {$_.DestinationPrefix -notmatch '^(224\.|255\.|169\.254\.)|/32$'} | Select-Object -ExpandProperty DestinationPrefix -Unique)}
 $channels+=[pscustomobject]@{Slot=$slot;UI=$ui.Id;Engine=$engine.Id;Service=$svc.Id;LocalChannelsOK=[bool]$ok;TapState=[string]$tap.Status;RouteCount=$r.Count;DefaultRoute=($r -contains '0.0.0.0/0')}
 if($slot -eq 'A'){$a=$r}else{$b=$r}
}
[pscustomobject]@{Observed=(Get-Date).ToString('s');HostRunning=[bool]$ui;UIProcessCount=$fronts.Count;OneUIBothEngines=($fronts.Count -eq 1 -and $ui -and $channels[0].LocalChannelsOK -and $channels[1].LocalChannelsOK -and $channels[0].Engine -ne $channels[1].Engine);Channels=$channels;SharedIPv4Prefixes=@($a | Where-Object {$_ -in $b}).Count} | ConvertTo-Json -Depth 4
