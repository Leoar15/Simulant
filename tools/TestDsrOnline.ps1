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
$supportPresets=@($presets | Where-Object { $support.IsAssignableFrom($_) })
if($supportPresets.Count -ne 8){throw 'Expected eight support presets'}
if($presets.Count -ne 38){throw 'Expected 38 DSR presets'}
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
                if ($support.IsAssignableFrom($t)) {
                    if($t.Name -eq '全程减伤奶轴'){
                        Set-TestOption $p StartPhase (1+($slot%7))
                        Set-TestOption $p PhaseCooldown ($slot%2)
                        Set-TestOption $p Scenery ($slot%2)
                    }
                    Set-TestOption $p SupportPath ("test" + $slot + ".xlsx")
                    Set-TestOption $p Coverage $slot
                    Set-TestOption $p Job0 (19,21)[$slot%2]
                } elseif ($t.Name -eq '骑神至龙威连练') {
                    # Single-player retry preferences cannot split a multiplayer party.
                    Set-TestOption $p RetryMode ($slot % 2)
                    $state=$t.GetMethod('CaptureOptions',$ins).Invoke($p,[object[]]@(,$null))
                    $st=$state.GetType()
                    if($st.GetField('Support',$ins).GetValue($state) -or $st.GetField('Course',$ins).GetValue($state)){throw 'Unexpected spreadsheet'}
                    $idx=$st.GetField('First',$ins).GetValue($state)
                    foreach($expected in 1,2,3,4,5,6,7,8,11){
                        if($idx -ne $expected){throw "Wrong chapter $idx"}
                        $child=$st.GetMethod('Chapter',$ins).Invoke($state,[object[]]@($idx))
                        if($cfg.GetField('Slot',$ins).GetValue((Get-TestSettings $child)) -ne $slot){throw 'Lost role'}
                        if($idx -eq 8 -and $child.GetType().Name -ne 'P6双龙全程'){throw 'Missing full P6'}
                        if($idx -eq 11 -and $child.GetType().Name -ne 'P7完整'){throw 'Missing full P7'}
                        $idx=$st.GetMethod('Finish',$ins).Invoke($state,[object[]]@($idx))
                    }
                    if($idx -ne -1){throw 'Did not finish at P7'}
                } elseif ($t.BaseType.GetProperty('PhaseNumber',$ins)) {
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
            if($g -eq 1 -or $support.IsAssignableFrom($t)){
                foreach($option in $p.Options){
                    if($option.PropertyName -in @('BaitOrder','FireStrategy','TowerGroups')){
                        $option.Control.SelectedIndex=$option.Control.Items.Count-1
                        $after=$cfg.GetField('Config',$ins).GetValue((Get-TestSettings $p))
                        if($after -ne $key){throw "Invisible P7 options changed config for $t"}
                    }
                }
            }
            $hashes[$key]=$t.Name
            if($t.Name -eq '骑神至龙威连练'){$plainKey=$key}
        }
        if($support.IsAssignableFrom($t)){
            $mode=$p.Options|Where-Object PropertyName -eq 'PlayEnrage'
            if($mode){
                $mode.Control.Checked=!$mode.Control.Checked
                if($cfg.GetField('Config',$ins).GetValue((Get-TestSettings $p)) -eq $key){throw "Mismatched enrage allowed"}
            }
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
    if($count -ne 504){throw "Incomplete coverage: $count"}
    "PASS 38 presets, $($hashes.Count) strategy combinations, $count role selections, solo overrides rejected, UI initialized."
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
$modeType=$a.GetType('Simulant.Simulation.Runtime.AiMovementMode',$true)
if([Enum]::GetName($modeType,3) -cne 'Blind'){throw 'Missing blind mode or incorrect wire value'}
$modeCount=[Enum]::GetValues($modeType).Length
$syncMode=$round.GetMethod('SyncMovementMode',$ins)
$active=[Delegate]::CreateDelegate([Func[bool]],[Environment].GetProperty('Is64BitProcess').GetGetMethod())
function Assert-RoomMovementMode($peersInRound,[int]$ownerSlot,[int]$selected,$challengeStart=$null){
    # Start the receivers first. Local guest preferences intentionally differ from the host.
    $tasks=@()
    $guestStart=$null
    if($null -ne $challengeStart){$guestStart=1}
    foreach($controller in $peersInRound){
        if($round.GetProperty('Owner',$ins).GetValue($controller)){continue}
        $guestMode=[Enum]::ToObject($modeType,[int](($selected+1)%$modeCount))
        $tasks+=$syncMode.Invoke($controller,[object[]]@($guestMode,$active,$guestStart))
    }
    $chosen=[Enum]::ToObject($modeType,$selected)
    $tasks+=$syncMode.Invoke($peersInRound[0],[object[]]@($chosen,$active,$challengeStart))
    $watch=[Diagnostics.Stopwatch]::StartNew()
    foreach($task in $tasks){
        while(!$task.IsCompleted){
            if($watch.ElapsedMilliseconds -gt 8000){throw 'AI movement mode not received'}
            [Windows.Forms.Application]::DoEvents()
            Start-Sleep -Milliseconds 8
        }
        $null=$task.GetAwaiter().GetResult()
    }
    foreach($controller in $peersInRound){
        if($round.GetProperty('MovementMode',$ins).GetValue($controller) -ne $chosen -or
           $round.GetProperty('HostSlot',$ins).GetValue($controller) -ne $ownerSlot){
            throw 'Room AI movement mode or host slot disagrees'
        }
        if($round.GetProperty('ChallengeStart',$ins).GetValue($controller) -ne $challengeStart){
            throw "Challenge start differs from host selection ($challengeStart)"
        }
    }
}
function Start-DsrRound($members,$controllers,[int]$number){
    foreach($peer in $members){$room.GetMethod('Ready',$ins).Invoke($peer,[object[]]@($number))}
    for($i=0;$i -lt $members.Count;$i++){
        $null=Read-DsrEvent $members[$i] "GO $number"
        $round.GetField('Go',$ins).SetValue($controllers[$i],$true)
    }
}
function Read-DsrCheckpoint($controller,[int]$previous,[int]$expected){
    $checkpoint=$round.GetMethod('ChallengeCheckpoint',$ins).Invoke($controller,[object[]]@($previous))
    if($checkpoint -ne $expected){throw "Expected checkpoint $expected after $previous, got $checkpoint"}
    return $checkpoint
}
$addr=[Net.IPAddress]::Loopback
if(!$plainKey){throw 'Missing P2-P7 movement preset'}
$key=$plainKey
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
        }
        Start-DsrRound $peers $controllers 1
        foreach($tick in 1..65) {
            foreach($ctl in $controllers) { $round.GetMethod('Probe',$ins).Invoke($ctl,$null) }
            Start-Sleep -Milliseconds 32
        }
        foreach($slot in 1..$n){
            $null=Read-DsrEvent $peers[$slot-1] "END 1 "
            if ($round.GetField('Seen',$ins).GetValue($controllers[$slot-1]) -ne $mask){throw 'Incomplete poses'}
        }
        $null=Read-DsrCheckpoint $controllers[0] 7 7
        $supportPlan=$a.GetType('Simulant.Multiplayer.SupportPlan',$true)
        $sheet=$a.GetType('Simulant.Content.U6a.Presets.P2Sheet',$true)
        $job=$a.GetType('Simulant.Game.FFCS.Client.Game.Character.Job',$true)
        $jobs=[Array]::CreateInstance($job,8)
        $ix=0
        foreach($j in 'WAR DRK WHM SCH DRG SAM BRD RDM'.Split(' ')){$jobs[$ix]=[Enum]::Parse($job,$j);$ix++}
        $file=(Resolve-Path "$PSScriptRoot/../DSR-P1-P7-WAR-DRK-WHM-SCH.xlsx").Path
        $run=$a.GetType('Simulant.Content.U6a.Presets.P2SupportRun',$true)
        $castType=$run.GetNestedType('Cast',[Reflection.BindingFlags]'NonPublic')
        $timer=$a.GetType('Simulant.Simulation.Timeline.SimScheduler',$true)
        $scheduler=$timer.GetConstructors()[0].Invoke([object[]]@(,$null))
        # Detached actors exercise the network event path without calling the game renderer.
        $managerType=$a.GetType('Simulant.Simulation.Runtime.SimEntityManager',$true)
        $actorType=$a.GetType('Simulant.Simulation.Runtime.SimActor',$true)
        $manager=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($managerType)
        $partyField=$managerType.GetField('<Party>k__BackingField',$ins)
        $party=[Activator]::CreateInstance($partyField.FieldType)
        foreach($j in 1..8) {
            $actor=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($actorType)
            $actorType.GetField('_detached',$ins).SetValue($actor,1)
            $party.Add($actor)
        }
        $partyField.SetValue($manager,$party)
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
        $segments=@{1=@(8);2=@(8,14,35,41);3=@(8,10);4=@(138,8);5=@(8,13,36);6=@(8);7=@(8,11,12)}
        foreach($phase in 1..7){
            $rn=$phase+1
            $room.GetMethod('Begin',$ins).Invoke($peers[0],$null)
            $msg=Read-DsrEvent $peers[0] "PREPARE $rn "
            if($msg.Split(' ')[2] -eq 0){throw 'Real practice selected a probe seed'}
            foreach($i in 1..($n-1)){ $null=Read-DsrEvent $peers[$i] $msg }
            $plan=$sheet.GetMethod('LoadPhase',$static).Invoke($null,[object[]]@($file,$jobs,7,$phase))
            $ctrl=@(foreach($slot in 1..$n){$round.GetConstructors($ins)[0].Invoke([object[]]@($peers[$slot-1],$rn,$slot,$mask))})
            Assert-RoomMovementMode $ctrl 1 ($rn%$modeCount)
            # Add synthetic DY values, including both P4 pages. P7 deliberately spans multiple packets.
            $floors=$sheet.GetField('Floors',$ins).GetValue($plan)
            $damage=$sheet.GetField('Damage',$ins).GetValue($plan)
            $rows=if($phase -eq 7){8..99}elseif($phase -eq 4){138,156,8,45}else{@(0,86,55,37,45,56,73,99)[$phase]}
            foreach($r in $rows){$floors.Add($r,0.2);$damage.Add($r,(-join [char[]]@(0x9b54,0x6cd5)))}
            $supportPlan.GetMethod('Publish',$static).Invoke($null,[object[]]@($ctrl[0],$plan))
            $sims=@()
            foreach($i in 0..($n-1)){
                $decoded=$plan
                if($i -gt 0){
                    $task=$supportPlan.GetMethod('Receive',$static).Invoke($null,[object[]]@($ctrl[$i],$phase,$active))
                    $watch=[Diagnostics.Stopwatch]::StartNew()
                    while(!$task.IsCompleted){
                        if($watch.ElapsedMilliseconds -gt 8000){throw 'Missing plan'}
                        [Windows.Forms.Application]::DoEvents()
                        Start-Sleep -Milliseconds 8
                    }
                    $decoded=$task.GetAwaiter().GetResult()
                }
                $count=$sheet.GetField('Items',$ins).GetValue($decoded).Count
                if($count -ne @(0,35,42,26,29,42,48,79)[$phase]){throw "P$phase lost assignments"}
                $limits=$sheet.GetField('Floors',$ins).GetValue($decoded)
                foreach($r in $rows){if($limits[$r] -ne 0.2){throw "P$phase lost DY $r"}}
                $sim=$run.GetConstructors($ins)[0].Invoke([object[]]@($decoded,$i,$manager,$scheduler))
                $run.GetField('Link',$ins).SetValue($sim,$ctrl[$i])
                $sims+=$sim
            }
            Start-DsrRound $peers $ctrl $rn
            $total=0
            foreach($part in $segments[$phase]){
                foreach($sim in $sims){$run.GetMethod('BeginSegment',$ins).Invoke($sim,[object[]]@($part,$null))}
                foreach($i in 1..($n-1)){
                    $cast=[Activator]::CreateInstance($castType,$true)
                    $castType.GetField('Slot',$ins).SetValue($cast,$i)
                    $castType.GetField('Id',$ins).SetValue($cast,[uint32]188)
                    $castType.GetField('Hits',$ins).SetValue($cast,[int[]]@(0,1,2,4))
                    $castType.GetField('Ground',$ins).SetValue($cast,[Numerics.Vector2]::new(94,100))
                    $run.GetMethod('Announce',$ins).Invoke($sims[$i],[object[]]@($cast))
                }
                $total+=($n-1)
                $watch=[Diagnostics.Stopwatch]::StartNew()
                $history=$run.GetField('history',$ins).GetValue($sims[0])
                while($history.Count -lt $total){
                    if($watch.ElapsedMilliseconds -gt 6000){throw "Missing P$phase cast $part"}
                    $run.GetMethod('Pump',$ins).Invoke($sims[0],$null)
                    Start-Sleep -Milliseconds 8
                }
                $seen=0
                foreach($entry in ($history | Select-Object -Last ($n-1))){
                    $seen=$seen -bor (2 -shl $castType.GetField('Slot',$ins).GetValue($entry))
                    if($castType.GetField('Ground',$ins).GetValue($entry).X -ne 94 -or $castType.GetField('Hits',$ins).GetValue($entry).Length -ne 4){throw 'Ground/target mismatch'}
                }
                if($seen -ne ($mask-2)){throw 'Wrong cast sources'}
                $dual=$phase -eq 1 -or ($phase -eq 4 -and $part -eq 138) -or $phase -eq 6
                if($dual){
                    $bossCast=[Activator]::CreateInstance($castType,$true)
                    $castType.GetField('Slot',$ins).SetValue($bossCast,0)
                    $castType.GetField('Id',$ins).SetValue($bossCast,[uint32]7535)
                    $castType.GetField('Hits',$ins).SetValue($bossCast,[int[]]@())
                    $castType.GetField('AlternateTarget',$ins).SetValue($bossCast,$true)
                    $run.GetMethod('Announce',$ins).Invoke($sims[0],[object[]]@($bossCast))
                }
                $index= -(@($rows)[0])
                $run.GetMethod('PublishResult',$ins).Invoke($sims[0],[object[]]@($index,$false,[int[]]@(1),7))
                foreach($i in 1..($n-1)){
                    foreach($k in 1..($n-1)){
                        $pkt=Read-SupportPacket $ctrl[$i] 17
                        if($pkt[3] -ne $part){throw 'Wrong segment'}
                    }
                    if($dual){
                        $pkt=Read-SupportPacket $ctrl[$i] 17
                        if($pkt[11] -ne 2 -or $pkt[3] -ne $part){throw 'Lost second boss target'}
                    }
                    $pkt=Read-SupportPacket $ctrl[$i] 18
                    if([BitConverter]::ToInt16($pkt,2) -ne $index -or $pkt[4] -ne 0 -or $pkt[5] -ne 2 -or $pkt[6] -ne 7){throw 'Wrong verdict'}
                }
            }
            "PASS P${phase}: $n clients, $count assignments, $total casts, ground placement, replays and verdicts."
            foreach($peer in $peers){$room.GetMethod('ChapterReady',$ins).Invoke($peer,[object[]]@($rn,3))}
            $watch=[Diagnostics.Stopwatch]::StartNew()
            foreach($peer in $peers){
                while($room.GetProperty('ReleasedChapter',$ins).GetValue($peer) -ne 3){
                    if($watch.ElapsedMilliseconds -gt 6000){throw 'Chapter did not advance'}
                    Start-Sleep -Milliseconds 20
                }
            }
            $result=-join ([char[]]@(0x623f,0x4e3b,0x5224,0x5b9a))
            $room.GetMethod('Finish',$ins).Invoke($peers[0],[object[]]@($rn,$result))
            foreach($peer in $peers){$null=Read-DsrEvent $peer "END $rn "}
            $null=Read-DsrCheckpoint $ctrl[0] 7 7
            if($Cloud){Start-Sleep -Milliseconds 500}
        }
        # Two more attempts on these same sockets. Deliver one workbook before GO,
        # then interleave actual casts with the exact chapter boundaries of the route.
        $courseType=$a.GetType('Simulant.Content.U6a.Presets.DsrSupportCourse',$true)
        foreach($rn in 9,10){
            $reset=$rn -eq 10
            $start=if($reset){4}else{1}
            $room.GetMethod('Begin',$ins).Invoke($peers[0],$null)
            $msg=Read-DsrEvent $peers[0] "PREPARE $rn "
            foreach($i in 1..($n-1)){$null=Read-DsrEvent $peers[$i] $msg}
            $ctrl=@(foreach($slot in 1..$n){$round.GetConstructors($ins)[0].Invoke([object[]]@($peers[$slot-1],$rn,$slot,$mask))})
            # Run the entire course blind, then switch back to teaching in the same room.
            Assert-RoomMovementMode $ctrl 1 $(if($reset){0}else{3})
            $course=$courseType.GetMethod('Load',$static).Invoke($null,[object[]]@($file,$jobs,1,7,$start,$reset,1))
            $supportPlan.GetMethod('PublishCourse',$static).Invoke($null,[object[]]@($ctrl[0],$course))
            $sims=@()
            foreach($i in 0..($n-1)){
                $received=$course
                if($i -gt 0){
                    $task=$supportPlan.GetMethod('ReceiveCourse',$static).Invoke($null,[object[]]@($ctrl[$i],$active))
                    $watch=[Diagnostics.Stopwatch]::StartNew()
                    while(!$task.IsCompleted){
                        if($watch.ElapsedMilliseconds -gt 8000){throw 'Missing course'}
                        [Windows.Forms.Application]::DoEvents()
                        Start-Sleep -Milliseconds 8
                    }
                    $received=$task.GetAwaiter().GetResult()
                }
                if($courseType.GetField('ResetCooldowns',$ins).GetValue($received) -ne $reset -or $courseType.GetField('Start',$ins).GetValue($received) -ne $start){throw 'Course settings changed'}
                $initial=$courseType.GetProperty('Initial',$ins).GetValue($received)
                $sim=$run.GetConstructors($ins)[0].Invoke([object[]]@($initial,$i,$manager,$scheduler))
                $run.GetField('Link',$ins).SetValue($sim,$ctrl[$i])
                $run.GetField('Course',$ins).SetValue($sim,$received)
                $sims+=$sim
            }
            Start-DsrRound $peers $ctrl $rn
            $history=$run.GetField('history',$ins).GetValue($sims[0])
            $total=0;$barriers=0
            foreach($phase in $start..7){
                foreach($sim in $sims){
                    $reload=$run.GetMethod('EnterPhase',$ins).Invoke($sim,[object[]]@($phase))
                    if($reload -ne ($phase -gt $start -and $reset)){throw 'Wrong cooldown transition'}
                }
                if($reset){$total=0}
                if($history.Count -ne $total){throw 'Unexpected cooldown record count'}
                $part=$segments[$phase][0]
                foreach($sim in $sims){$run.GetMethod('BeginSegment',$ins).Invoke($sim,[object[]]@($part,$null))}
                foreach($i in 1..($n-1)){
                    $cast=[Activator]::CreateInstance($castType,$true)
                    $castType.GetField('Slot',$ins).SetValue($cast,$i)
                    $castType.GetField('Id',$ins).SetValue($cast,[uint32]7405)
                    $castType.GetField('Hits',$ins).SetValue($cast,[int[]](0..7))
                    $run.GetMethod('Announce',$ins).Invoke($sims[$i],[object[]]@($cast))
                }
                $total+=($n-1)
                $watch=[Diagnostics.Stopwatch]::StartNew()
                while($history.Count -lt $total){
                    if($watch.ElapsedMilliseconds -gt 6500){throw "Missing course casts in P$phase"}
                    $run.GetMethod('Pump',$ins).Invoke($sims[0],$null)
                    Start-Sleep -Milliseconds 8
                }
                $run.GetMethod('PublishResult',$ins).Invoke($sims[0],[object[]]@(0,$true,[int[]]@(),8))
                $run.GetMethod('PublishResult',$ins).Invoke($sims[0],[object[]]@(-32768,$true,[int[]]@(),0))
                foreach($i in 1..($n-1)){
                    foreach($k in 1..($n-1)){
                        $pkt=Read-SupportPacket $ctrl[$i] 17
                        if(($pkt[11] -shr 2) -ne $phase){throw 'Wrong cast phase'}
                    }
                    foreach($index in 0,-32768){
                        $pkt=Read-SupportPacket $ctrl[$i] 18
                        if($pkt.Length -ne 8 -or $pkt[7] -ne $phase -or [BitConverter]::ToInt16($pkt,2) -ne $index){throw 'Course verdict mismatch'}
                    }
                }
                foreach($sim in $sims){$null=$run.GetMethod('FinishScore',$ins).Invoke($sim,$null)}
                $chapters=@{1=@(2);2=@(3,4);3=@(5);4=@(6,7);5=@(8,9);6=@(12);7=@(13)}
                foreach($chapter in $chapters[$phase]){
                    foreach($peer in $peers){$room.GetMethod('ChapterReady',$ins).Invoke($peer,[object[]]@($rn,$chapter))}
                    $watch=[Diagnostics.Stopwatch]::StartNew()
                    foreach($peer in $peers){
                        while($room.GetProperty('ReleasedChapter',$ins).GetValue($peer) -ne $chapter){
                            if($watch.ElapsedMilliseconds -gt 6500){throw "Lost chapter $chapter"}
                            Start-Sleep -Milliseconds 15
                        }
                    }
                    if($chapter -ne 13){$barriers++}
                }
                if($Cloud){Start-Sleep -Milliseconds 230}
            }
            $room.GetMethod('Finish',$ins).Invoke($peers[0],[object[]]@($rn,$result))
            foreach($peer in $peers){$null=Read-DsrEvent $peer "END $rn "}
            $null=Read-DsrCheckpoint $ctrl[0] 7 7
            "PASS course: $n peers, P$start-P7, reset=$reset, $barriers transitions, one plan, one round, final barrier."
        }
        $scheduler.Dispose()
        # Keep all sockets open. Only a released barrier may advance the host checkpoint.
        $checkpoint=0
        $rn=10
        foreach($step in @(
            @{Barriers=@(3,4,5,6,7,8,9,12,13);Expected=0}
            @{Barriers=3..8;Pending=9;Expected=7}  # P5B, one player still finishing the chapter
            @{CancelBeforeGo=$true;Expected=7}     # Failed P2 restart must not erase P5B
            @{Resume=$true;Barriers=@(9,12);Expected=11}
            @{Resume=$true;Expected=11}            # Enter P7 directly, then stop before completion
            @{Expected=1}                          # Explicit P2 restart overrides P7 once GO arrives
            @{Resume=$true;Barriers=@(3,4,5,6,7,8,9,12);Expected=11}
            @{Resume=$true;Barriers=@(13);Expected=0}
        )){
            $rn++
            $start=if($step.Resume){$checkpoint}else{1}
            $room.GetMethod('Begin',$ins).Invoke($peers[0],$null)
            $msg=Read-DsrEvent $peers[0] "PREPARE $rn "
            foreach($i in 1..($n-1)){$null=Read-DsrEvent $peers[$i] $msg}
            $ctrl=@(foreach($slot in 1..$n){$round.GetConstructors($ins)[0].Invoke([object[]]@($peers[$slot-1],$rn,$slot,$mask))})
            Assert-RoomMovementMode $ctrl 1 ($rn%$modeCount) $start
            if($step.CancelBeforeGo){
                $room.GetMethod('Ready',$ins).Invoke($peers[0],[object[]]@($rn))
            }else{
                Start-DsrRound $peers $ctrl $rn
            }
            foreach($chapter in $step.Barriers){
                foreach($peer in $peers){$room.GetMethod('ChapterReady',$ins).Invoke($peer,[object[]]@($rn,$chapter))}
                $watch=[Diagnostics.Stopwatch]::StartNew()
                foreach($peer in $peers){
                    while($room.GetProperty('ReleasedChapter',$ins).GetValue($peer) -ne $chapter){
                        if($watch.ElapsedMilliseconds -gt 6500){throw "Missing movement barrier $chapter"}
                        Start-Sleep -Milliseconds 20
                    }
                }
            }
            if($step.Pending){
                foreach($i in 0..($n-2)){
                    $room.GetMethod('ChapterReady',$ins).Invoke($peers[$i],[object[]]@($rn,$step.Pending))
                }
            }
            if($step.Barriers -contains 13){
                $room.GetMethod('Finish',$ins).Invoke($peers[0],[object[]]@($rn,$result))
            }else{
                $room.GetMethod('Abort',$ins).Invoke($peers[0],[object[]]@($rn))
            }
            foreach($peer in $peers){$null=Read-DsrEvent $peer "END $rn "}
            $checkpoint=Read-DsrCheckpoint $ctrl[0] $checkpoint $step.Expected
            if($rn -eq 11){"PASS P2-P7 movement: $n clients, one round, no workbook, eight transitions and final barrier."}
        }
        "PASS P2-P7 retries: $n clients, same room, partial barrier, cancelled preparation, P5B and P7 resume, P2 restart, clear."
        $rn++
        $room.GetMethod('Begin',$ins).Invoke($peers[0],$null)
        foreach($peer in $peers){$null=Read-DsrEvent $peer "PREPARE $rn "}
        $peers[-1].Dispose()
        foreach($i in 0..($n-2)){$null=Read-DsrEvent $peers[$i] "END $rn "}
        "PASS actual DLL: $n peers, all AI movement modes, poses, chapter barrier, host finish, restart, disconnect."
    } finally {foreach($peer in $peers){$peer.Dispose()}}
}

# An extra loopback room with non-contiguous seats. No MT is present. A 12,000-byte
# plan must leave one of the relay's 24 preparation frames for the mode selection.
if(!$Cloud -and !$TunnelPort){
    $peers=@()
    try {
        $secret=$room.GetMethod('NewCode',$static).Invoke($null,$null)
        $peers+=$room.GetMethod('Host',$static).Invoke($null,[object[]]@($addr,0,$secret,7,$key))
        $port=$room.GetProperty('Port',$ins).GetValue($peers[0])
        $peers+=$room.GetMethod('Join',$static).Invoke($null,[object[]]@($addr,$port,$secret,3,$key))
        $mask=(1 -shl 7) -bor (1 -shl 3)
        $room.GetMethod('Begin',$ins).Invoke($peers[0],$null)
        foreach($peer in $peers){$null=Read-DsrEvent $peer 'PREPARE 1 '}
        $ctrl=@(foreach($i in 0,1){$round.GetConstructors($ins)[0].Invoke([object[]]@($peers[$i],1,@(7,3)[$i],$mask))})
        Assert-RoomMovementMode $ctrl 7 3
        $data=[byte[]]::new(12000)
        $supportPlan.GetMethod('PublishBytes',$static).Invoke($null,[object[]]@($ctrl[0],$data))
        $parts=0
        $size=0
        do {
            $packet=Read-SupportPacket $ctrl[1] 15
            if($packet[1] -ne 7 -or $packet[2] -ne $parts -or $packet.Length -gt 602){throw 'Bad preparation frame'}
            $size+=$packet.Length-4
            $parts++
        } until($packet[3] -eq 1)
        if(($parts+1) -gt 24 -or $size -ne $data.Length){throw 'Relay preparation budget exceeded'}
        "PASS D3 host and H1 guest, movement settings plus $parts plan frames, $size bytes."
    }finally{foreach($peer in $peers){$peer.Dispose()}}
}
