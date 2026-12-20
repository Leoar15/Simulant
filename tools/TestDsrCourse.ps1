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
$net=$a.GetType('Simulant.Multiplayer.SupportPlan',$true)
$ns='Simulant.Content.U6a.Presets.'
$courseType=$a.GetType($ns+'DsrSupportCourse',$true)
$routeType=$a.GetType($ns+'DsrRouteProgress',$true)
$routePlan=$a.GetType($ns+'DsrRoutePlan',$true)
$courseCtor=$routeType.GetConstructors($ins)|Where-Object {$_.GetParameters().Length -eq 1}
$presetType=$a.GetType($ns+'全程减伤奶轴',$true)
$preset=[Activator]::CreateInstance($presetType)
$simTimer=$a.GetType('Simulant.Simulation.Timeline.SimScheduler',$true)
$timer=$simTimer.GetConstructors()[0].Invoke([object[]]@(,$null))
$castType=$run.GetNestedType('Cast',[Reflection.BindingFlags]'NonPublic')
$tt=$a.GetType('Simulant.Simulation.Timeline.SimTimeline',$true)
$phaseCatalog=$a.GetType('Simulant.Content.U6a.U6a',$true)
function Check-Course([bool]$ok,[string]$label){if(!$ok){throw $label}}
function Get-CourseField($obj,$key){return ,$obj.GetType().GetField($key,$ins).GetValue($obj)}
$expected=@(0,35,42,26,29,42,48,79)
$routePhases=@(1,2,2,3,4,4,5,5,6,7)
$tested=0
foreach($start in 1..7){
 foreach($reset in $true,$false){
  $hostCourse=$courseType.GetMethod('Load',$static).Invoke($null,[object[]]@($file,$jobs,1,7,$start,$reset,1))
  $encoded=$net.GetMethod('EncodeCourse',$static).Invoke($null,[object[]]@($hostCourse))
  $corrupt=[byte[]]$encoded.Clone()
  $corrupt[6]=0
  $accepted=$true
  try{$null=$net.GetMethod('DecodeCourse',$static).Invoke($null,[object[]]@($corrupt,3));}catch{$accepted=$false}
  Check-Course (!$accepted) 'Wrong phase accepted'
  foreach($slot in 1..8){
   $course=$net.GetMethod('DecodeCourse',$static).Invoke($null,[object[]]@($encoded,$slot))
   $plans=Get-CourseField $course Plans
   $route=$courseCtor.Invoke([object[]]@($course))
   $current=$routeType.GetProperty('AttemptStart',$ins).GetValue($route)
   $initial=$presetType.GetMethod('GetInitialPhase',$ins).Invoke($preset,[object[]]@($route))
   Check-Course ($initial -eq $phaseCatalog.GetField("P$start",$static).GetValue($null)) 'Wrong initial phase'
   $flags=$presetType.GetMethod('GetInitialMapEffects',$ins).Invoke($preset,[object[]]@($route))
   Check-Course ($flags.Count -eq (9*[int]($start -eq 7))) 'Wrong initial arena'
   $simulation=$run.GetConstructors($ins)[0].Invoke([object[]]@($plans[$start],($slot-1),$null,$timer))
   $run.GetField('Course',$ins).SetValue($simulation,$course)
   $prior=0;$sum=0;$chapterList=@()
   while($current -ne -1){
    $phase=$routePlan.GetMethod('PhaseOf',$static).Invoke($null,[object[]]@($current))
    $chapterList+=$phase
    $chapter=$routeType.GetMethod('Chapter',$ins).Invoke($route,[object[]]@($current))
    Check-Course ($chapter.Phase -eq $phaseCatalog.GetField("P$phase",$static).GetValue($null)) 'Wrong child preset'
    $null=$routePlan.GetMethod('Heading',$static).Invoke($null,[object[]]@($current,$chapter))
    $child=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($chapter.SimLogicType)
    foreach($opt in $chapter.Options|Where-Object PropertyName -in @('PlayerSlot','PlayEnrage','UseMoogleGuide')){
     $opt.GetType().GetMethod('ApplyTo',$ins).Invoke($opt,[object[]]@($child,$null))
    }
    Check-Course ($child.PlayerSlot -eq $slot -and $child.UseMoogleGuide) "P$phase lost party assignment"
    if($phase -eq 7){Check-Course $child.PlayEnrage 'Missing final P7 checks'}
    if($phase -ne $prior){
     $shouldReset=$prior -ne 0 -and $reset
     $changed=$run.GetMethod('EnterPhase',$ins).Invoke($simulation,[object[]]@($phase))
     Check-Course ($changed -eq $shouldReset) 'Incorrect cooldown reset'
     $remaining=$run.GetMethod('RemainingCooldown',$ins).Invoke($simulation,[object[]]@(6,[uint32]7405,64.0,90.0))
     $want=if($prior -ne 0 -and !$reset){26}else{0}
     Check-Course ($remaining -eq $want) 'Carry or reset did not reach the AI recast check'
     $history=Get-CourseField $simulation history
     if($prior -gt 0 -and !$reset){
      Check-Course ((Get-CourseField $history[-1] Expired) -and !(Get-CourseField $history[-2] Expired)) 'Retired fields / party effects'
     }
     foreach($action in 7405,188){
      $cast=[Activator]::CreateInstance($castType,$true)
      $castType.GetField('Slot',$ins).SetValue($cast,6)
      $castType.GetField('Id',$ins).SetValue($cast,[uint32]$action)
      $history.Add($cast)
     }
     $p=$plans[$phase]
     $items=Get-CourseField $p Items
     Check-Course ($items.Count -eq $expected[$phase] -and (Get-CourseField $p Player) -eq $slot -and (Get-CourseField $p Minimum) -eq 7) "P$phase plan mismatch"
     if($phase -eq 4){
      $eyes=@($items|Where-Object {(Get-CourseField $_ Row) -ge 138})
      Check-Course ($eyes.Count -gt 0 -and $eyes.Count -lt $items.Count) 'P4 must span two worksheets'
     }
     $sum+=$items.Count
     $prior=$phase
    }
    $ends=$routeType.GetMethod('EndsPhase',$ins).Invoke($route,[object[]]@($current))
    $next=$routeType.GetMethod('Finish',$ins).Invoke($route,[object[]]@($current))
    $newPhase=$next -lt 0 -or $routePlan.GetMethod('PhaseOf',$static).Invoke($null,[object[]]@($next)) -ne $phase
    Check-Course ($newPhase -eq $ends) 'Unexpected phase boundary'
    if($ends){
     $run.GetField('ok',$ins).SetValue($simulation,($items.Count-1))
     $run.GetField('failed',$ins).SetValue($simulation,1)
     $null=$run.GetMethod('FinishScore',$ins).Invoke($simulation,$null)
    }
    $routeType.GetMethod('RecordCompleted',$ins).Invoke($route,[object[]]@($current,1,0))
    $current=$next
    if($chapterList.Count -gt 10){throw 'Route looped'}
   }
   $expectedChapters=@($routePhases|Where-Object {$_ -ge $start})
   Check-Course (($chapterList -join '/') -eq ($expectedChapters -join '/')) 'Skipped or duplicated chapter'
   $summary=$run.GetMethod('CourseSummary',$ins).Invoke($simulation,$null)
   Check-Course ($summary.Contains("共 $sum 项判定") -and $summary.Contains("失误 $(8-$start)")) 'Incorrect result'
   $tested++
  }
  "P$start-P7, reset=$reset, $sum assignments, $($encoded.Length) bytes"
 }
}
$timer.Dispose()
$dragonType=$a.GetType($ns+'P6双龙逻辑',$true)
$dragon=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($dragonType)
foreach($linked in $false,$true){
 $tl=[Activator]::CreateInstance($tt)
 $dragonType.GetMethod('AddTransition',$ins).Invoke($dragon,[object[]]@($tl,180.0,$linked))
 $nodes=$tt.GetMethod('Snapshot',$ins).Invoke($tl,$null)
 $pulses=@($nodes|Where-Object {(Get-CourseField $_ Name) -in '苦闷咆哮','冲击波','异史终结'})
 Check-Course ($pulses.Count -eq (3*[int](!$linked))) 'Duplicate P6-P7 transition'
}
"PASS $tested course combinations and both P6 endings"
