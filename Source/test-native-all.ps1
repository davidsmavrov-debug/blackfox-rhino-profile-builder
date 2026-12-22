param([string]$Build=(Join-Path $PSScriptRoot 'build'))
$ErrorActionPreference='Stop'
$sys='C:\Program Files\Rhino 8\System'; $env:PATH="$sys;$env:PATH"
[void][Reflection.Assembly]::LoadFrom("$sys\RhinoCommon.dll")
$core=[Rhino.Runtime.InProcess.RhinoCore]::new([string[]]@('/nosplash','/notemplate'), [Rhino.Runtime.InProcess.WindowStyle]::NoWindow)
try{
 [void][Reflection.Assembly]::LoadFrom((Join-Path $Build 'BlackFox.ProfileCore.dll'))
 $labels=@([BlackFox.ProfileRhino.Library]::Labels())
 if($labels.Count -ne 10531){throw "Wrong public catalog count"}
 $path=[Rhino.Geometry.LineCurve]::new([Rhino.Geometry.Point3d]::new(0,0,0),[Rhino.Geometry.Point3d]::new(0,0,1000))
 $opts=New-Object BlackFox.ProfileRhino.Options
 $passed=0; $fails=[Collections.Generic.List[string]]::new()
 foreach($label in $labels){
   try{
    $section=[BlackFox.ProfileRhino.Library]::Find($label,.001)
    $b=[BlackFox.ProfileRhino.Engine]::Sweep($section,$path,$opts,1,.001)
    try{if(!$b.IsSolid -or !$b.IsValid){throw 'Invalid native closed Brep'};$passed++}finally{if($b){$b.Dispose()}}
   }catch{$fails.Add("$label : $_")}
   if((($passed+$fails.Count)%1000) -eq 0){"Progress $($passed+$fails.Count)/$($labels.Count), $($fails.Count) failures"}
 }
 "PASS count: $passed; FAIL count: $($fails.Count)"
 $fails
 if($fails.Count){throw 'Native geometry regression failed'}
}finally{$core.Dispose()}