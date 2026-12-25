#requires -Version 5.1
# Tests the shipped assembly directly. No game connection, credentials or relay.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$AssemblyPath,[ValidateRange(1,10000)][int]$Seeds=64)
$ErrorActionPreference='Stop'
if($PSVersionTable.PSEdition -ne 'Desktop' -or ![Environment]::Is64BitProcess){throw 'Use x64 Windows PowerShell 5.1 -STA'}
Add-Type -AssemblyName System.Numerics,System.Windows.Forms
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$flags=[Reflection.BindingFlags]'Instance,Public,NonPublic'
$stat=[Reflection.BindingFlags]'Static,Public,NonPublic'
$ns='Simulant.Content.UltimateRoutes.'
$logic=$asm.GetType($ns+'UltimateLogic',$true)
$phase=$asm.GetType('Simulant.Core.Environment.PhaseData',$true)
$editor=[Activator]::CreateInstance($asm.GetType('Simulant.UI.PresetControl',$true))
function Set-Choice($preset,$name,$value){
    $item=$preset.Options | Where-Object PropertyName -eq $name
    $item.GetType().GetMethod('RestoreValue',$flags).Invoke($item,[object[]]@([string]$value))
}
$tested=0
try {
    foreach($entry in @(@('CoilCourse',733,10),@('UltimaCourse',777,8),@('AlexanderCourse',887,7))){
        $type=$asm.GetType($ns+$entry[0],$true)
        $preset=[Activator]::CreateInstance($type)
        if($preset.TerritoryId -ne $entry[1] -or !$preset.IsImplemented -or $preset.SimLogicType -ne $logic){throw 'Preset mismatch'}
        $null=$phase.GetMethod('GetPhases',$stat).Invoke($null,[object[]]@($preset.TerritoryId))
        $null=$editor.GetType().GetMethod('LoadPreset',$flags).Invoke($editor,[object[]]@($preset))
        $stages=$type.GetField('Build',$flags).GetValue($preset).Invoke([Random]::new(0))
        if($stages.Count -ne $entry[2]){throw 'Chapter count mismatch'}
        $f=$stages[0].GetType().GetField('Phase',$flags)
        $old=$stages[0].GetType().GetField('Legacy',$flags)
        foreach($i in 0..($stages.Length-1)){
            Set-Choice $preset StartChapter $i
            foreach($slot in 1..8){
                Set-Choice $preset PlayerSlot $slot
                foreach($mode in 0..2){
                    Set-Choice $preset CourseMode $mode
                    Set-Choice $preset Guidance $mode
                    $settings=$type.GetMethod('CaptureOptions',$flags).Invoke($preset,[object[]]@($null))
                    $expected=$i
                    if($mode -eq 0){$expected=$stages.Length-1}
                    if($mode -eq 1){
                        while($expected+1 -lt $stages.Length -and $f.GetValue($stages[$expected+1]) -eq $f.GetValue($stages[$i])){$expected++}
                    }
                    $end=$settings.GetType().GetMethod('End',$flags).Invoke($settings,[object[]](,$stages))
                    if($end -ne $expected -or $settings.GetType().GetField('Slot',$flags).GetValue($settings) -ne $slot -or $settings.GetType().GetField('Guidance',$flags).GetValue($settings) -ne $mode){throw 'Option snapshot mismatch'}
                    $envPhase=$type.GetMethod('GetInitialPhase',$flags).Invoke($preset,[object[]]@($settings))
                    if(!$envPhase -or ($entry[1] -eq 887 -and $envPhase.Name -ne ('P'+$f.GetValue($stages[$i])))){throw 'Start environment mismatch'}
                    $legacy=$old.GetValue($stages[$i])
                    if($legacy){
                        $part=$logic.GetMethod('Mahjong',$stat).Invoke($null,[object[]]@($legacy,$settings))
                        foreach($o in $part.Options){
                            $value=$o.GetType().GetMethod('GetValue',$flags).Invoke($o,$null)
                            if($o.PropertyName -eq 'PlayerSlot' -and $value -ne $slot){throw 'Embedded slot mismatch'}
                            if($o.PropertyName -eq 'Guidance' -and $value -ne [Math]::Min(1,$mode)){throw 'Embedded guidance mismatch'}
                        }
                    }
                    $tested++
                }
            }
        }
    }
} finally { $editor.Dispose() }
"PASS WinForms, starts, phase boundaries, legacy options: $tested"
Add-Type -Path (Join-Path $PSScriptRoot 'UltimateRouteChecks.cs') -ReferencedAssemblies System.dll,System.Core.dll,System.Numerics.dll
[UltimateRouteChecks]::Run($asm,$Seeds)
