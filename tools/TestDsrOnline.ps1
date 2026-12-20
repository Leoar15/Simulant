#requires -Version 5.1
# Run under x64 Windows PowerShell -STA with the build output and its ACT references.
[CmdletBinding()]param([Parameter(Mandatory=$true)][string]$AssemblyPath, [string]$Preview, [switch]$Cloud, [int]$TunnelPort)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$ins=[Reflection.BindingFlags]'Instance,NonPublic,Public'
$static=[Reflection.BindingFlags]'Static,NonPublic,Public'
$cfg=$a.GetType('Simulant.Multiplayer.DsrSettings',$true)
$room=$a.GetType('Simulant.Multiplayer.DsrTransport',$true)
$round=$a.GetType('Simulant.Multiplayer.DsrRound',$true)
$pc=$a.GetType('Simulant.UI.PresetControl',$true)
$base=$a.GetType('Simulant.Content.U6a.Presets.DsrGuidePreset',$true)
$presets=@($a.GetTypes() | Where-Object { !$_.IsAbstract -and $base.IsAssignableFrom($_) })
$support=$a.GetType('Simulant.Content.U6a.Presets.DsrSupportPreset',$true)
$solo=@($presets | Where-Object { $support.IsAssignableFrom($_) })
if($solo.Count -ne 7){throw 'Expected seven support presets'}
foreach($type in $solo){
    if($cfg.GetMethod('Supports',$static).Invoke($null,[object[]]@([Activator]::CreateInstance($type))) -ne $type.Name.StartsWith("P2")){throw "Online support enabled for $type"}
}
$presets=@($presets | Where-Object { !$support.IsAssignableFrom($_) })
if($presets.Count -ne 29){throw 'Expected 29 DSR presets'}
$editor=[Activator]::CreateInstance($pc)
function Get-TestSettings($preset){
    $cfg.GetConstructors($ins)[0].Invoke([object[]]@($preset))
}
function Set-TestOption($preset,$key,$value){
    $opt=$preset.Options | Where-Object PropertyName -eq $key
    $opt.GetType().GetMethod('RestoreValue',$ins).Invoke($opt,[object[]]@([string]$value))
}
$hashes=@{}
$count=0
try {
    foreach($t in $presets){
        $p=[Activator]::CreateInstance($t)
        $pc.GetMethod('LoadPreset',$ins).Invoke($editor,[object[]]@($p))
        if(!$cfg.GetMethod('Supports',$static).Invoke($null,[object[]]@($p))){throw "Unsupported $t"}
        $guide=$p.Options|Where-Object PropertyName -eq 'UseMoogleGuide'
        for($g=0;$g -lt $guide.Control.Items.Count;$g++){
            $guide.Control.SelectedIndex=$g
            $key=$null
            foreach($slot in 1..8){
                Set-TestOption $p PlayerSlot $slot
                if ($t.BaseType.GetProperty('PhaseNumber',$ins)) {
                    $phase=$t.BaseType.GetProperty('PhaseNumber',$ins).GetValue($p)
                    $state=$t.GetMethod('CaptureOptions',$ins).Invoke($p,[object[]]@(,$null))
                    $st=$state.GetType()
                    $first=$st.GetField('First',$ins).GetValue($state)
                    $last=$st.GetField('Last',$ins).GetValue($state)
                    if ($phase -notin 2,4,5 -or $last -ne $first+1) {throw 'Wrong single-phase bounds'}
                    foreach($idx in $first..$last){
                        $child=$st.GetMethod('Chapter',$ins).Invoke($state,[object[]]@($idx))
                        if ($child.Phase -ne $p.Phase) {throw 'Phase mismatch'}
                        $childSlot=$child.Options | Where-Object PropertyName -eq 'PlayerSlot'
                        if(($childSlot.GetType().GetMethods($ins) | Where-Object { $_.Name -eq 'GetValue' -and !$_.IsGenericMethod }).Invoke($childSlot,$null) -ne $slot){throw 'Lost role'}
                        $next=$st.GetMethod('Finish',$ins).Invoke($state,[object[]]@($idx))
                        if (($idx -eq $first -and $next -ne $last) -or ($idx -eq $last -and $next -ne -1)){throw 'Route did not stop correctly'}
                    }
                }
                $settings=Get-TestSettings $p
                if($cfg.GetField('Slot',$ins).GetValue($settings) -ne $slot){throw 'Role mismatch'}
                $digest=$cfg.GetField('Config',$ins).GetValue($settings)
                if(!$key){$key=$digest}
                if($key -ne $digest){throw "Hash depends on local slot: $t"}
                $count++
            }
            if($hashes.ContainsKey($key)){throw "Conflicting preset fingerprints: $t"}
            if($g -eq 1){
                foreach($option in $p.Options){
                    if($option.PropertyName -in @('BaitOrder','FireStrategy','TowerGroups')){
                        $option.Control.SelectedIndex=$option.Control.Items.Count-1
                        $after=$cfg.GetField('Config',$ins).GetValue((Get-TestSettings $p))
                        if($after -ne $key){throw "Invisible P7 options changed config for $t"}
                    }
                }
            }
            $hashes[$key]=$t.Name
        }
        $personal=$p.Options | Where-Object PropertyName -in @('MyDuty','Mark','MyDoom','MyMark','MyNumber','Duty','SwordDuty','SecondMark','InterruptTask')
        foreach($opt in $personal){
            $opt.Control.SelectedIndex=1
            $refused=$false
            try { $null=Get-TestSettings $p } catch { $refused=$true }
            if(!$refused){throw "Forced assignment was accepted on $t"}
            $opt.Control.SelectedIndex=0
        }
    }
    $windowType=$pc.GetNestedType('DsrWindow',[Reflection.BindingFlags]'NonPublic')
    $window=$windowType.GetConstructors($ins)[0].Invoke([object[]]@($editor))
    try {
        $window.CreateControl()
        $window.PerformLayout()
        if($Preview){
            $body=$window.Controls[0]
            $create=[Windows.Forms.Control].GetMethod('CreateControl',$ins,$null,[type[]]@([bool]),$null)
            $create.Invoke($window,[object[]]@($true))
            $body.PerformLayout()
            $bmp=[Drawing.Bitmap]::new($body.Width,$body.Height)
            try { $body.DrawToBitmap($bmp,$body.ClientRectangle);$bmp.Save($Preview,[Drawing.Imaging.ImageFormat]::Png) }
            finally { $bmp.Dispose() }
        }
    } finally {$window.Dispose()}
    if($count -ne 432){throw "Incomplete coverage: $count"}
    "PASS 29 presets, $($hashes.Count) strategy combinations, $count role selections, solo overrides rejected, UI initialized."
} finally {$editor.Dispose()}

function Read-DsrEvent($peer,$prefix){
    $values=[object[]]@( $null )
    $clock=[Diagnostics.Stopwatch]::StartNew()
    while(!$room.GetMethod('TryRead',$ins).Invoke($peer,$values)){
        if($clock.ElapsedMilliseconds -gt 4000){throw "Missing control event: $prefix"}
        Start-Sleep -Milliseconds 8
    }
    if(!$values[0].StartsWith($prefix)){throw "Unexpected control event $($values[0])"}
    return $values[0]
}
$addr=[Net.IPAddress]::Loopback
foreach ($n in 2,8) {
    $secret=$room.GetMethod('NewCode',$static).Invoke($null,$null)
    $peers=@()
    $controllers=@()
    $mask=(1 -shl ($n+1))-2
    try {
        $port=0
        foreach($slot in 1..$n) {
            $f=if ($slot -eq 1) {'Host'}else{'Join'}
            if($TunnelPort){
                $args2=[object[]]@(($slot -eq 1),0,$slot,$key,[Net.IPEndPoint]::new($addr,$TunnelPort))
                if($slot -ne 1){$args2[1]=[int]$secret}
                $peer=($room.GetConstructors($ins)|Where-Object {$_.GetParameters().Length -eq 5}).Invoke($args2)
                $secret=$room.GetProperty('RoomCode',$ins).GetValue($peer)
            }elseif($Cloud){
                $peer=$room.GetMethod('Cloud',$static).Invoke($null,[object[]]@(($slot -eq 1),$secret,$slot,$key))
                $secret=$room.GetProperty('RoomCode',$ins).GetValue($peer)
                if($secret -notmatch '^[1-9][0-9]{5}$'){throw 'Invalid code'}
            }else{
                $peer=$room.GetMethod($f,$static).Invoke($null,[object[]]@($addr,$port,$secret,$slot,$key))
            }
            $port=$room.GetProperty('Port',$ins).GetValue($peer)
            $peers+=$peer
        }
        $room.GetMethod('BeginProbe',$ins).Invoke($peers[0],$null)
        foreach($slot in 1..$n){
            $peer=$peers[$slot-1]
            $null=Read-DsrEvent $peer "PREPARE 1 0 $mask"
            $ctl=$round.GetConstructors($ins)[0].Invoke([object[]]@($peer,1,$slot,$mask))
            $controllers+=$ctl
            $room.GetMethod('Ready',$ins).Invoke($peer,[object[]]@(1))
        }
        foreach($slot in 1..$n){
            $null=Read-DsrEvent $peers[$slot-1] "GO 1"
            $round.GetField('Go',$ins).SetValue($controllers[$slot-1],$true)
        }
        foreach($tick in 1..65) {
            foreach($ctl in $controllers) { $round.GetMethod('Probe',$ins).Invoke($ctl,$null) }
            Start-Sleep -Milliseconds 32
        }
        foreach($slot in 1..$n){
            $null=Read-DsrEvent $peers[$slot-1] "END 1 "
            if ($round.GetField('Seen',$ins).GetValue($controllers[$slot-1]) -ne $mask){throw 'Incomplete poses'}
        }
        $room.GetMethod('Begin',$ins).Invoke($peers[0],$null)
        $msg=Read-DsrEvent $peers[0] "PREPARE 2 "
        if($msg.Split(' ')[2] -eq 0){throw 'Real practice selected a probe seed'}
        foreach($i in 1..($n-1)){ $null=Read-DsrEvent $peers[$i] $msg }
        $supportPlan=$a.GetType('Simulant.Multiplayer.SupportPlan',$true)
        $sheet=$a.GetType('Simulant.Content.U6a.Presets.P2Sheet',$true)
        $job=$a.GetType('Simulant.Game.FFCS.Client.Game.Character.Job',$true)
        $jobs=[Array]::CreateInstance($job,8)
        $ix=0
        foreach($j in 'WAR DRK WHM SCH DRG SAM BRD RDM'.Split(' ')){$jobs[$ix]=[Enum]::Parse($job,$j);$ix++}
        $file=(Resolve-Path "$PSScriptRoot/../DSR-P1-P7-WAR-DRK-WHM-SCH.xlsx").Path
        $plan=$sheet.GetMethod('Load',$static).Invoke($null,[object[]]@($file,$jobs,8))
        $ctrl=@(foreach($slot in 1..$n){$round.GetConstructors($ins)[0].Invoke([object[]]@($peers[$slot-1],2,$slot,$mask))})
        $supportPlan.GetMethod('Publish',$static).Invoke($null,[object[]]@($ctrl[0],$plan))
        function Read-SupportPacket($ctl,$kind){
            $timer=[Diagnostics.Stopwatch]::StartNew()
            do {
                $pkt=$round.GetMethod('Take',$ins).Invoke($ctl,$null)
                if($timer.ElapsedMilliseconds -gt 6500){throw "Missing packet $kind"}
                if(!$pkt){Start-Sleep -Milliseconds 10}
            }until($pkt)
            if($pkt[0] -ne $kind){throw "Wrong packet $kind"}
            return ,$pkt
        }
        foreach($i in 1..($n-1)){
            $pkt=Read-SupportPacket $ctrl[$i] 15
            $decoded=$supportPlan.GetMethod('Decode',$static).Invoke($null,[object[]]@([byte[]]$pkt[4..($pkt.Length-1)],($i+1)))
            if($sheet.GetField('Items',$ins).GetValue($decoded).Count -ne 42){throw 'Missing plan rows'}
        }
        foreach($peer in $peers){$room.GetMethod('Ready',$ins).Invoke($peer,[object[]]@(2))}
        foreach($peer in $peers){$null=Read-DsrEvent $peer 'GO 2'}
        foreach($i in 1..($n-1)){
            $cast=[byte[]]::new(18)
            $cast[0]=$i;$cast[1]=8;$cast[2]=188;$cast[8]=255
            $round.GetMethod('Send',$ins).Invoke($ctrl[$i],[object[]]@([byte]16,$cast))
        }
        $seen=0
        foreach($i in 1..($n-1)){
            $pkt=Read-SupportPacket $ctrl[0] 16
            if($pkt[1] -ne ($pkt[2]+1)){throw 'Wrong sender'}
            $seen=$seen -bor (1 -shl $pkt[1])
            $round.GetMethod('Send',$ins).Invoke($ctrl[0],[object[]]@([byte]17,[byte[]]$pkt[2..19]))
        }
        if($seen -ne ($mask-2)){throw 'Missing casts'}
        $round.GetMethod('Send',$ins).Invoke($ctrl[0],[object[]]@([byte]18,[byte[]]@(1,0,1,0,8)))
        foreach($i in 1..($n-1)){
            foreach($k in 1..($n-1)){$null=Read-SupportPacket $ctrl[$i] 17}
            $pkt=Read-SupportPacket $ctrl[$i] 18
            if($pkt[6] -ne 8){throw 'Wrong verdict'}
        }
        "PASS P2: $n clients, 42 assignments, casts, replays and verdicts."
        foreach($peer in $peers){$room.GetMethod('ChapterReady',$ins).Invoke($peer,[object[]]@(2,3))}
        $watch=[Diagnostics.Stopwatch]::StartNew()
        foreach($peer in $peers){
            while($room.GetProperty('ReleasedChapter',$ins).GetValue($peer) -ne 3){
                if($watch.ElapsedMilliseconds -gt 6000){throw 'Chapter did not advance'}
                Start-Sleep -Milliseconds 20
            }
        }
        $result=-join ([char[]]@(0x623f,0x4e3b,0x5224,0x5b9a))
        $room.GetMethod('Finish',$ins).Invoke($peers[0],[object[]]@(2,$result))
        foreach($peer in $peers){$null=Read-DsrEvent $peer 'END 2 '}
        $room.GetMethod('Begin',$ins).Invoke($peers[0],$null)
        foreach($peer in $peers){$null=Read-DsrEvent $peer 'PREPARE 3 '}
        $peers[-1].Dispose()
        foreach($i in 0..($n-2)){$null=Read-DsrEvent $peers[$i] 'END 3 '}
        "PASS actual DLL: $n peers, poses, chapter barrier, host finish, restart, disconnect."
    } finally {foreach($peer in $peers){$peer.Dispose()}}
}
