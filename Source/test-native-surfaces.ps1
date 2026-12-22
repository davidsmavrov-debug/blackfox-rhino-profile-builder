param([string]$Build=(Join-Path $PSScriptRoot 'build'))
$ErrorActionPreference='Stop'
$sys='C:\Program Files\Rhino 8\System'
$env:PATH="$sys;$env:PATH"
[void][Reflection.Assembly]::LoadFrom("$sys\RhinoCommon.dll")
try {
 $core=[Rhino.Runtime.InProcess.RhinoCore]::new([string[]]@('/nosplash','/notemplate'), [Rhino.Runtime.InProcess.WindowStyle]::NoWindow)
 [void][Reflection.Assembly]::LoadFrom((Join-Path $Build 'BlackFox.ProfileCore.dll'))
 function P($x,$y,$z){[Rhino.Geometry.Point3d]::new($x,$y,$z)}
 $line=[Rhino.Geometry.LineCurve]::new((P 0 0 0),(P 0 0 1000))
 $miter=[Rhino.Geometry.PolylineCurve]::new([Rhino.Geometry.Point3d[]]@((P 0 0 0),(P 1000 0 0),(P 1000 1000 0)))
 $axis=[Rhino.Geometry.Line]::new((P 0 0 0),(P 0 0 1000))
 $opts=New-Object BlackFox.ProfileRhino.Options
 foreach($label in @('CHS-CF / CHS 48.3x3','USA · AISC 16 HSS Round / HSS1.660X0.140','IPE / IPE 200','RHS-CF / RHS 100x50x4','FLAT / FLAT 160x5')){
  $s=[BlackFox.ProfileRhino.Library]::Find($label,.001)
  $curves=[BlackFox.ProfileRhino.Engine]::ProfileCurves($s,$opts,1)
  $b=[BlackFox.ProfileRhino.Engine]::Sweep($s,$line,$opts,1,.001)
  $cyl=@($b.Faces | Where-Object {$_.IsCylinder(.001)}).Count
  if(!$b.IsSolid -or !$b.IsValid){throw "Invalid straight solid $label"}
  if($label -match 'CHS|HSS Round|Pipe' -and ($b.Faces.Count -ne 4 -or $cyl -ne 2)){throw "Not a clean hollow cylinder: $label"}
  if($label -match 'Circles Metric' -and ($b.Faces.Count -ne 3 -or $cyl -ne 1)){throw "Not a clean cylinder: $label"}
  if($label -match '^IPE /|^RHS' -and $cyl -lt 4){throw "Fillets missing: $label"}
  $m=[BlackFox.ProfileRhino.Engine]::Sweep($s,$miter,$opts,1,.001)
  if(!$m.IsSolid -or !$m.IsValid){throw "Invalid miter $label"}
  "$label : straight faces $($b.Faces.Count), cylindrical faces $cyl; miter faces $($m.Faces.Count)"
  foreach($angle in @(360,90)){
   $rev=[BlackFox.ProfileRhino.Engine]::Revolve($s,$axis,$angle,48,1,.001)
   if(!$rev.IsSolid -or !$rev.IsValid){throw "Invalid native revolution $label $angle"}
   "  Revolution $angle : $($rev.Faces.Count) faces"
  }
 }
 # True imported/custom curves survive normalization and the stored member recipe.
 $circle=[Rhino.Geometry.Circle]::new((P 0 0 0),50).ToNurbsCurve()
 $custom=[BlackFox.ProfileRhino.Library]::FromCurves([Rhino.Geometry.Curve[]]@($circle),'Custom circle',1,.001)
 $recipe=New-Object BlackFox.ProfileRhino.MemberRecipe
 $recipe.Section=$custom;$recipe.Options=$opts;$recipe.Stations=[System.Collections.Generic.List[Rhino.Geometry.Point3d]]::new([Rhino.Geometry.Point3d[]]@((P 0 0 0),(P 0 0 1000)))
 $decoded=[BlackFox.ProfileRhino.MemberRecipe]::Decode($recipe.Encode())
 $b=[BlackFox.ProfileRhino.Engine]::Sweep($decoded.Section,$line,$opts,1,.001)
 if($b.Faces.Count -ne 3 -or !$b.IsSolid){throw 'Custom recipe lost circular curve'}
 'PASS: custom native circular profile and member metadata round trip'
 $doc=[Rhino.RhinoDoc]::CreateHeadless($null)
 try {
  foreach($unit in @([Rhino.UnitSystem]::Millimeters,[Rhino.UnitSystem]::Meters,[Rhino.UnitSystem]::Inches)){
   $doc.ModelUnitSystem=$unit
   $scale=[BlackFox.ProfileRhino.ModelUnits]::ForDocument($doc)
   $s=[BlackFox.ProfileRhino.Library]::Find('CHS-CF / CHS 48.3x3',.001)
   $route=[Rhino.Geometry.LineCurve]::new((P 0 0 0),(P 0 0 (1000*$scale)))
   $b=[BlackFox.ProfileRhino.Engine]::Sweep($s,$route,$opts,$scale,.001*$scale)
   if(!$b.IsSolid -or !$b.IsValid -or $b.Faces.Count -ne 4){throw "Unit-specific native solid failed $unit"}
   $box=$b.GetBoundingBox($true); $width=($box.Max.X-$box.Min.X)/$scale
   if([Math]::Abs($width-48.3) -gt .005){throw "Wrong model-unit diameter $width"}
   "PASS: $unit actual document, native tube diameter $width mm"
  }
 }finally{$doc.Dispose()}
} finally { if($core){$core.Dispose()} }