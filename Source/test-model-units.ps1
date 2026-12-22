param([string]$Core=(Join-Path $PSScriptRoot 'build\BlackFox.ProfileCore.dll'))
$ErrorActionPreference='Stop'
[void][Reflection.Assembly]::LoadFrom('C:\Program Files\Rhino 8\System\RhinoCommon.dll')
[void][Reflection.Assembly]::LoadFrom($Core)
$s=[BlackFox.ProfileRhino.Library]::Find('IPE / IPE 200',.001)
$o=New-Object BlackFox.ProfileRhino.Options
$o.X=25
foreach($case in @(@('Millimeters',1),@('Centimeters',.1),@('Meters',.001),@('Inches',(1/25.4)),@('Feet',(1/304.8)),@('CustomUnits',.0005))){
 $unit=[Rhino.UnitSystem]$case[0]
 $scale=[BlackFox.ProfileRhino.ModelUnits]::FromMillimeters($unit,2)
 if([Math]::Abs($scale-$case[1]) -gt 1e-10){throw "Unexpected scale for $unit"}
 $r=[BlackFox.ProfileRhino.Engine]::TransformSection($s,$o,$scale)
 $x=@($r[0] | ForEach-Object {$_.X});$y=@($r[0] | ForEach-Object {$_.Y})
 $xmin=($x|Measure-Object -Minimum).Minimum;$xmax=($x|Measure-Object -Maximum).Maximum
 $height=($y|Measure-Object -Maximum).Maximum-($y|Measure-Object -Minimum).Minimum
 $width=$xmax-$xmin
 if([Math]::Abs($width-100*$scale) -gt 1e-7 -or [Math]::Abs($height-200*$scale) -gt 1e-7 -or [Math]::Abs(($xmin+$xmax)/2-25*$scale) -gt 1e-7){throw "Wrong geometry in $unit"}
 "PASS: $unit - IPE 200 section is $width x $height model units; offset scaled consistently"
}