#requires -Version 5.1
# Run under x64 Windows PowerShell -STA with the build output and its ACT references.
param([Parameter(Mandatory=$true)][string]$AssemblyPath,[Parameter(Mandatory=$true)][string]$file)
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
$sheet=$a.GetType('Simulant.Content.U6a.Presets.P2Sheet',$true)
$run=$a.GetType('Simulant.Content.U6a.Presets.P2SupportRun',$true)
$job=$a.GetType('Simulant.Game.FFCS.Client.Game.Character.Job',$true)
$jobs=[Array]::CreateInstance($job,8)
$i=0
foreach($j in 'WAR DRK WHM SCH DRG SAM BRD RDM'.Split(' ')){$jobs[$i]=[Enum]::Parse($job,$j);$i++}
$ed=[Activator]::CreateInstance($pc)
$clock=$a.GetType('Simulant.Content.U6a.Presets.DsrSupportClock',$true)
function Read-Plan($file,$phase){
 $p=$sheet.GetMethod('LoadPhase',$static).Invoke($null,[object[]]@($file,$jobs,8,$phase))
 $list=$sheet.GetField('Items',$ins).GetValue($p)
 foreach($e in $list){
 $t=$e.GetType()
 $r=$t.GetField('Row',$ins).GetValue($e)
 $slot=$t.GetField('Slot',$ins).GetValue($e)
 $name=$t.GetField('Name',$ins).GetValue($e)
 $time=$clock.GetMethod('At',$static).Invoke($null,[object[]]@($phase,$r))
 if($time -lt 0){throw "bad time $phase $r"}
 "$r-$slot-$name"
 }
}
foreach($phase in 1..7){
 $pt=$a.GetType("Simulant.Content.U6a.Presets.P${phase}减伤奶轴",$true)
 $preset=[Activator]::CreateInstance($pt)
 $pc.GetMethod('LoadPreset',$ins).Invoke($ed,[object[]]@($preset))
 $items=@(Read-Plan $file $phase)
 $sample=@(Read-Plan '' $phase)
 $count=@(0,35,42,26,29,42,48,79)[$phase]
 if($count -ne $items.Count){throw "P$phase counts $($items.Count)"}
 if($phase -ne 2){$diff=Compare-Object $items $sample;if($diff){$diff;throw 'mismatch'}}
 "P$phase $count pass"
}
$ed.Dispose()
$tt=$a.GetType('Simulant.Simulation.Timeline.SimTimeline',$true)
$segments=@{
 1=@('8,86,166.75,0')
 2=@('8,13,0,0','14,34,0,0','35,40,0,0','41,55,76.91,0')
 3=@('8,9,0,5','10,37,120.8,0')
 4=@('138,156,0,0','8,45,49,0')
 5=@('8,12,0,0','13,35,0,0','36,56,91.6,0')
 6=@('8,73,179.95,0')
 7=@('8,10,0,0','11,11,0,38','12,99,237.93,0')
}
foreach($i in 1..7){
 $p=$sheet.GetMethod('LoadPhase',$static).Invoke($null,[object[]]@($file,$jobs,8,$i))
 $list=$sheet.GetField('Items',$ins).GetValue($p)
 foreach($me in 0..7){
  $session=$run.GetConstructors($ins)[0].Invoke([object[]]@($p,$me,$null,$null))
  $checks=0;$prompts=0;$ai=0;$sum=0
  foreach($seg in $segments[$i]){
   $start,$last,$end,$shift=$seg.Split(',')
   $tl=[Activator]::CreateInstance($tt)
   $run.GetMethod('Append',$ins).Invoke($session,[object[]]@($tl,[int]$start,[int]$last,$null,$null,[double]$end,$null,[double]$shift))
   foreach($node in $tt.GetMethod('Snapshot',$ins).Invoke($tl,$null)){
    $name=$node.GetType().GetField('Name',$ins).GetValue($node)
    $seconds=$node.GetType().GetField('Seconds',$ins).GetValue($node)
    if($seconds -lt 0 -or ([double]$end -gt 0 -and $seconds -gt [double]$end)){throw "P$i $seconds overflow"}
    if($name -like '检查 *'){$checks++}
    if($name -eq '本人减奶提示'){$prompts++}
    if($name -like '队友 *'){$ai++}
    if($name -eq '减奶结果'){$sum++}
   }
  }
  $mine=@($list|Where-Object {$_.GetType().GetField('Slot',$ins).GetValue($_) -eq $me}).Count
  if($sum -ne 1 -or $checks -ne $list.Count -or $prompts -ne $mine -or ($ai+$prompts) -ne $list.Count){throw "P$i $me $checks $prompts $ai $sum"}
 }
 "P$i scheduling pass"
}
# Check every phase with a real encoded workbook, two participants and a full party.
$net=$a.GetType('Simulant.Multiplayer.SupportPlan',$true)
$timer=$a.GetType('Simulant.Simulation.Timeline.SimScheduler',$true)
$scheduler=$timer.GetConstructors()[0].Invoke([object[]]@(,$null))
$routes=$a.GetType('Simulant.Content.U6a.Presets.DsrRouteProgress',$true)
$checksDone=0
foreach($phase in 1..7){
 $p=$sheet.GetMethod('LoadPhase',$static).Invoke($null,[object[]]@($file,$jobs,7,$phase))
 $list=$sheet.GetField('Items',$ins).GetValue($p)
 $bytes=$net.GetMethod('Encode',$static).Invoke($null,[object[]]@($p))
 $wrong=$false
 try {$null=$net.GetMethod('Decode',$static).Invoke($null,[object[]]@($bytes,1,(1+$phase%7)))}
 catch {$wrong=$true}
 if(!$wrong){throw "P$phase accepted another phase"}
 $preset=[Activator]::CreateInstance($a.GetType("Simulant.Content.U6a.Presets.P${phase}减伤奶轴",$true))
 $editor=[Activator]::CreateInstance($pc)
 $pc.GetMethod('LoadPreset',$ins).Invoke($editor,[object[]]@($preset))
 $opt=$preset.Options|Where-Object PropertyName -eq 'PlayerSlot'
 foreach($me in 0..7){
  $opt.GetType().GetMethod('RestoreValue',$ins).Invoke($opt,[object[]]@([string]($me+1)))
  $decoded=$net.GetMethod('Decode',$static).Invoke($null,[object[]]@($bytes,($me+1),$phase))
  $copy=$net.GetMethod('Encode',$static).Invoke($null,[object[]]@($decoded))
  if([Convert]::ToBase64String($copy) -cne [Convert]::ToBase64String($bytes)){throw "P$phase plan roundtrip"}
  $snapshot=$preset.GetType().GetMethod('CreateSnapshot',$ins).Invoke($preset,[object[]]@($decoded))
  if($phase -eq 7){
   if($snapshot -ne $decoded){throw "Bad P7 snapshot"}
  }elseif($routes.GetField('Support',$ins).GetValue($snapshot) -ne $decoded -or $routes.GetField('Phase',$ins).GetValue($snapshot) -ne $phase){throw "Bad route P$phase"}
  if($preset.GetType().GetMethod('GetInitialPhase',$ins).Invoke($preset,[object[]]@($snapshot)) -ne $preset.Phase){throw "P$phase wrong stage"}
  $received=$sheet.GetField('Items',$ins).GetValue($decoded)
  for($j=0;$j -lt $list.Count;$j++){
   $eventField=$list[$j].GetType().GetField('Event',$ins)
   if($eventField.GetValue($received[$j]) -cne $eventField.GetValue($list[$j])){throw "P$phase label $j : $($eventField.GetValue($received[$j])) vs $($eventField.GetValue($list[$j]))"}
  }
  foreach($owner in @($true,$false)){
   foreach($mask in @(((2 -shl $me) -bor (2 -shl (($me+3)%8))),510)){
    $wire=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($room)
    $room.GetField('owner',$ins).SetValue($wire,$owner)
    $ctl=$round.GetConstructors($ins)[0].Invoke([object[]]@($wire,1,($me+1),$mask))
    $session=$run.GetConstructors($ins)[0].Invoke([object[]]@($decoded,$me,$null,$scheduler))
    $run.GetField('Link',$ins).SetValue($session,$ctl)
    $checks=0;$ai=0;$prompts=0;$summaries=0;$anchors=0
    foreach($seg in $segments[$phase]){
     $start,$last,$end,$shift=$seg.Split(',')
     $tl=[Activator]::CreateInstance($tt)
     $run.GetMethod('Append',$ins).Invoke($session,[object[]]@($tl,[int]$start,[int]$last,$null,$null,[double]$end,$null,[double]$shift))
     foreach($node in $tt.GetMethod('Snapshot',$ins).Invoke($tl,$null)){
      $name=$node.GetType().GetField('Name',$ins).GetValue($node)
      if($name -like '检查 *'){$checks++}
      if($name -eq '本人减奶提示'){$prompts++}
      if($name -like '队友 *'){$ai++}
      if($name -eq '减奶结果'){$summaries++}
      if($name -eq '联机减奶开始'){
       $node.GetType().GetField('Action',$ins).GetValue($node).Invoke()
       if($run.GetField('segment',$ins).GetValue($session) -ne [int]$start){throw "P$phase clock anchor $start"}
       $anchors++
      }
     }
    }
    $mine=@($list|Where-Object {$_.GetType().GetField('Slot',$ins).GetValue($_) -eq $me}).Count
    $empty=@($list|Where-Object {!($mask -band (2 -shl $_.GetType().GetField('Slot',$ins).GetValue($_)))}).Count
    if(!$owner){$empty=0}
    if($ai -ne $empty -or $mine -ne $prompts -or $checks -ne ($list.Count*[int]$owner) -or $summaries -ne [int]$owner -or $anchors -ne $segments[$phase].Count){throw "Mismatch P$phase $me $owner $mask $ai $empty"}
    $checksDone++
   }
  }
 }
 $editor.Dispose()
 "P$phase linked party schedules and labels pass"
}
$scheduler.Dispose()
"PASS $checksDone host/guest schedules, no AI assigned to humans"
# The linked P7 exercise has its own snapshot and must let the final verdict arrive.
$baseLogic=$a.GetType('Simulant.Simulation.SimLogicBase',$true)
$sessionType=$a.GetType('Simulant.Simulation.Runtime.SimSession',$true)
$logicType=$a.GetType('Simulant.Content.U6a.Presets.P7完整Logic',$true)
$logic=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($logicType)
$gameSession=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($sessionType)
$baseLogic.GetProperty('Session',$ins).SetValue($logic,$gameSession)
$sessionType.GetField('<OptionsSnapshot>k__BackingField',$ins).SetValue($gameSession,$snapshot)
$sessionType.GetProperty('LinkedRound',$ins).SetValue($gameSession,$ctl)
foreach($enrage in $true,$false){
 $logicType.GetProperty('PlayEnrage',$ins).SetValue($logic,$enrage)
 $tl=$logicType.GetMethod('BuildExercise',$ins).Invoke($logic,$null)
 $nodes=$tt.GetMethod('Snapshot',$ins).Invoke($tl,$null)
 $finish=$nodes | Where-Object {$_.GetType().GetField('Name',$ins).GetValue($_) -eq '完成练习'}
 $when=$finish.GetType().GetField('Seconds',$ins).GetValue($finish)
 $summary=if($enrage){237.93}else{223.9}
 if($when -lt $summary+1){throw 'P7 insufficient time for final verdict'}
}
'PASS linked P7 exercise with both endings'
