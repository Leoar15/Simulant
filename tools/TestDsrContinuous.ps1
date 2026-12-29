#requires -Version 5.1
# Offline. Only exercise the compiled route, options and timeline definitions.
[CmdletBinding()]param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$ns='Simulant.Content.U6a.Presets.'
$flags=[Reflection.BindingFlags]'Public,NonPublic,Instance,Static'
$presetType=$a.GetType($ns+'骑神至龙威连练',$true)
$progress=$a.GetType($ns+'DsrRouteProgress',$true)
$attempt=$a.GetType($ns+'DsrRouteAttempt',$true)
$catalog=$a.GetType('Simulant.Content.U6a.U6a',$true)
$p7=$a.GetType($ns+'P7ExerciseLogic',$true)
$indices=1,2,3,4,5,6,7,8,11
$phases=2,2,3,4,4,5,5,6,7
function Assert-Route($ok,[string]$message){if(!$ok){throw $message}}
function New-Route([int]$seat,[int]$retry,[int]$scenery,[int]$linkedChapter){
    $preset=[Activator]::CreateInstance($presetType)
    $values=@{PlayerSlot=$seat;RetryMode=$retry;Scenery=$scenery}
    foreach($opt in $preset.Options){
        if($values.ContainsKey($opt.PropertyName)){
            $null=$opt.GetType().GetMethod('RestoreValue',$flags).Invoke($opt,[object[]]@([string]$values[$opt.PropertyName]))
        }
    }
    if($PSBoundParameters.ContainsKey('linkedChapter')){
        return $presetType.GetMethod('CaptureLinked',$flags).Invoke($preset,[object[]]@($linkedChapter))
    }
    $presetType.GetMethod('CaptureOptions',$flags).Invoke($preset,[object[]]@(,$null))
}
function Get-Start($state){$progress.GetProperty('AttemptStart',$flags).GetValue($state)}
function Resume-Route($state,$previous){
    $null=$progress.GetMethod('ResumeSolo',$flags).Invoke($state,[object[]]@($previous))
    Get-Start $state
}
function Assert-Node($tl,[string]$name,[double]$time){
    $nodes=$tl.GetType().GetMethod('Snapshot',$flags).Invoke($tl,$null)
    $hits=@($nodes|Where-Object {$_.GetType().GetField('Name',$flags).GetValue($_) -eq $name})
    Assert-Route ($hits.Count -eq 1) "Expected exactly one $name"
    Assert-Route ([math]::Abs($hits[0].GetType().GetField('Seconds',$flags).GetValue($hits[0])-$time) -lt .0001) "Wrong time: $name"
}
$parent=[Activator]::CreateInstance($presetType)
$count=0
foreach($seat in 1..8){
  foreach($retry in 0,1){
    foreach($scene in 0,1){
        $state=New-Route $seat $retry $scene
        $run=$attempt.GetConstructors($flags)[0].Invoke([object[]]@($state))
        $index=Get-Start $state
        foreach($i in 0..8){
            Assert-Route ($index -eq $indices[$i]) "Wrong section $index"
            # Room restarts use the host chapter even when the local solo option says P2.
            $linked=New-Route $seat $retry $scene $index
            $initial=$presetType.GetMethod('GetInitialPhase',$flags).Invoke($parent,[object[]]@($linked))
            Assert-Route ((Get-Start $linked) -eq $index -and $progress.GetField('First',$flags).GetValue($linked) -eq $index) 'Lost host checkpoint'
            Assert-Route ($initial -eq $catalog.GetField("P$($phases[$i])",$flags).GetValue($null) -and
                $progress.GetField('Phase',$flags).GetValue($linked) -eq $phases[$i]) 'Wrong room spawn or stage'
            Assert-Route ($progress.GetField('Slot',$flags).GetValue($linked) -eq $seat -and
                $progress.GetField('Scenery',$flags).GetValue($linked) -eq $scene) 'Room restart lost slot or scenery'
            $remaining=$index
            foreach($expectedChapter in $indices[$i..8]){
                Assert-Route ($remaining -eq $expectedChapter) "Incorrect room sequence after $index"
                $remaining=$progress.GetMethod('Finish',$flags).Invoke($linked,[object[]]@($remaining))
            }
            Assert-Route ($remaining -eq -1) 'Room retry did not finish at P7'
            $expected=if($retry){1}else{$index}
            Assert-Route ((Get-Start $state) -eq $expected) "Automatic restart $index"
            $copy=New-Route $seat $retry $scene
            Assert-Route ((Resume-Route $copy $state) -eq $expected) "Manual retry $index"
            $first=$presetType.GetMethod('GetInitialPhase',$flags).Invoke($parent,[object[]]@($copy))
            $phase=if($retry){2}else{$phases[$i]}
            Assert-Route ($first -eq $catalog.GetField("P$phase",$flags).GetValue($null)) "Incorrect retry scene"
            $score=$progress.GetField('_mistakes',$flags).GetValue($copy)
            $sum=($score|Measure-Object -Sum).Sum
            Assert-Route ($sum -eq ($i*(1-$retry))) "Retry score $sum"
            $other=New-Route (1+($seat%8)) 0 $scene
            Assert-Route ((Resume-Route $other $state) -eq 1) 'Switched role kept a checkpoint'
            $chapter=$progress.GetMethod('Chapter',$flags).Invoke($state,[object[]]@($index))
            Assert-Route ($chapter.Phase -eq $catalog.GetField("P$($phases[$i])",$flags).GetValue($null)) 'Incorrect phase'
            $logic=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($chapter.SimLogicType)
            foreach($o in $chapter.Options|Where-Object PropertyName -in @('PlayerSlot','PlayEnrage','UseMoogleGuide','Section','FirstOnly')){
                $o.GetType().GetMethod('ApplyTo',$flags).Invoke($o,[object[]]@($logic,$null))
            }
            Assert-Route ($logic.PlayerSlot -eq $seat -and $logic.UseMoogleGuide) 'Lost seat or strategy'
            if($index -eq 6){Assert-Route ($logic.FirstOnly -eq 0) 'Shortened Wrath'}
            if($index -eq 8){Assert-Route ($logic.Section -eq 0) 'Shortened double dragons'}
            if($index -eq 11){
                Assert-Route $logic.PlayEnrage 'P7 enrage disabled'
                $tl=$p7.GetMethod('BuildIntro',$flags).Invoke($logic,[object[]]@($null,$true,($retry -eq 0)))
                Assert-Node $tl '苦闷咆哮' 5
                Assert-Node $tl '冲击波' 22
                Assert-Node $tl '开场准备' 33
                Assert-Node $tl '异史终结' 38
                $clock=$chapter.SimLogicType.GetMethod('BuildExercise',$flags).Invoke($logic,$null)
                Assert-Node $clock '无尽顿悟剑' 219.828
                Assert-Node $clock '完成练习' 238.028
            }
            $ticket=$attempt.GetMethod('Begin',$flags).Invoke($run,[object[]]@($index))
            $finish=$attempt.GetMethod('Finish',$flags)
            $skip=[Action]{throw 'Retired stale chapter'}
            Assert-Route ($null -eq $finish.Invoke($run,[object[]]@($ticket,$true,$skip))) 'Advanced after halt'
            $next=$finish.Invoke($run,[object[]]@($ticket,$false,[Action]{}))
            Assert-Route ($null -eq $finish.Invoke($run,[object[]]@($ticket,$false,$skip))) 'Repeated chapter'
            $progress.GetMethod('RecordCompleted',$flags).Invoke($state,[object[]]@($index,1,1))
            $index=$next
            ++$count
        }
        Assert-Route ($index -eq -1) 'Did not finish'
        Assert-Route ((Resume-Route (New-Route $seat 0 $scene) $state) -eq 1) 'Resumed a cleared run'
    }
  }
}
foreach($invalid in -1,0,9,10,12,255){
    $denied=$false
    try{$null=New-Route 3 0 0 $invalid}
    catch{$denied=$_.Exception.GetBaseException() -is [ArgumentOutOfRangeException]}
    Assert-Route $denied "Invalid room checkpoint accepted: $invalid"
}
"PASS $count linked starts: host override, exact opening phase, seat, scenery, remaining chapters and invalid checkpoints."
$seen=[Collections.Generic.List[int]]::new()
$restore=[Func[uint32,uint16,bool]]{param($slot,$mask)
    if($mask -ne 4){throw 'Invalid P7 effect'}
    $seen.Add($slot)
    return $slot -notin 0,4,8
}
$method=$p7.GetMethod('ApplyArenaFlags',$flags)
$left=$method.Invoke($null,[object[]]@(511,$restore))
Assert-Route ($left -eq 273 -and $seen.Count -eq 9) 'Unloaded effects not tracked'
$seen.Clear()
$retryRestore=[Func[uint32,uint16,bool]]{param($slot,$mask) $seen.Add($slot);return $true}
$left=$method.Invoke($null,[object[]]@($left,$retryRestore))
Assert-Route ($left -eq 0 -and ($seen -join ',') -eq '0,4,8') 'Replayed a successful P7 effect'
"PASS $count chapters: seats, partial progress, repeat, score, role change, stale callbacks, P7 timings and arena retries."
