param([string]$Core=(Join-Path $PSScriptRoot 'build\BlackFox.ProfileCore.dll'))
$ErrorActionPreference='Stop'
[void][Reflection.Assembly]::LoadFrom('C:\Program Files\Rhino 8\System\RhinoCommon.dll')
[void][Reflection.Assembly]::LoadFrom($Core)
$labels=@([BlackFox.ProfileRhino.Library]::Labels())
function Assert-Order([string[]]$sequence){
 $previous=-1
 foreach($label in $sequence){
  $i=[Array]::IndexOf($labels,$label)
  if($i -lt 0 -or $i -le $previous){throw "Missing or out-of-order profile: $label"}
  $previous=$i
 }
}
Assert-Order @('IPE / IPE 80','IPE / IPE 100','IPE / IPE 120','IPE / IPE 600')
Assert-Order @('CHS-CF / CHS 21.3x1.5','CHS-CF / CHS 21.3x2','CHS-CF / CHS 21.3x2.3','CHS-CF / CHS 26.9x1.5')
Assert-Order @('RHS-CF / RHS 20x10x2','RHS-CF / RHS 25x15x1.5','RHS-CF / RHS 30x15x1.5','RHS-CF / RHS 30x15x2')
Assert-Order @('USA · AISC 16 W / W6X12','USA · AISC 16 W / W6X15','USA · AISC 16 W / W10X12','USA · AISC 16 W / W10X100')
Assert-Order @('USA · AISC 16 HSS Rect / HSS2X2X1⁄8','USA · AISC 16 HSS Rect / HSS2X2X3⁄16','USA · AISC 16 HSS Rect / HSS2X2X1⁄4')
$keys=@(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'src\European.tsv') | ForEach-Object {$a=$_ -split "\t"; "$($a[0]) / $($a[2])"})
$keys+=@(Get-Content -Encoding UTF8 -LiteralPath (Join-Path $PSScriptRoot 'src\Standardized.tsv') | ForEach-Object {$a=$_ -split "	"; "$($a[0]) / $($a[2])"})
$expected=@($keys | Sort-Object -Unique)
$actual=@($labels | Sort-Object -Unique)
$missing=@($expected | Where-Object{$_ -notin $actual})
if($missing.Count -or $labels.Count -ne 10531 -or @([BlackFox.ProfileRhino.Library]::Names()).Count -ne 83){throw "Public catalog mismatched: $($labels.Count) profiles / $($missing.Count) missing"}
"PASS: $($labels.Count) profiles across $(@([BlackFox.ProfileRhino.Library]::Names()).Count) libraries; all current catalog labels present and sample orders passed."