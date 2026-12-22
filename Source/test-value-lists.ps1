param([string]$Build=(Join-Path $PSScriptRoot 'build'))
$ErrorActionPreference='Stop'
[void][Reflection.Assembly]::LoadFrom('C:\Program Files\Rhino 8\System\RhinoCommon.dll')
[void][Reflection.Assembly]::LoadFrom('C:\Program Files\Rhino 8\Plug-ins\Grasshopper\GH_IO.dll')
[void][Reflection.Assembly]::LoadFrom('C:\Program Files\Rhino 8\Plug-ins\Grasshopper\Grasshopper.dll')
[void][Reflection.Assembly]::LoadFrom((Join-Path $Build 'BlackFox.ProfileCore.dll'))
[void][Reflection.Assembly]::LoadFrom((Join-Path $Build 'BlackFox.ProfileGrasshopper.gha'))
$c=New-Object BlackFox.ProfileGrasshopper.AssemblyComponent
$c.CreateAttributes()
$l=New-Object Grasshopper.Kernel.Special.GH_ValueList
$r=New-Object Grasshopper.Kernel.Special.GH_ValueList
$l.CreateAttributes();$r.CreateAttributes()
$c.Params.Input[1].AddSource($l);$c.Params.Input[2].AddSource($r)
$m=$c.GetType().GetMethod('SynchronizeValueLists',[Reflection.BindingFlags]'Instance,NonPublic')
$m.Invoke($c,@())
if(($c.Params.Input.NickName -join ' ') -ne 'P L R N Z G C S SS ES RZ E J'){throw 'Input order'}
if($l.ListItems.Count -ne @([BlackFox.ProfileRhino.Library]::Names()).Count){throw 'Missing libraries'}
if($r.ListItems.Count -ne 260 -or $l.FirstSelectedItem.Name -ne 'Europe · RHS-CF'){throw 'Default library or rail choices'}
$i=0;while($i -lt $l.ListItems.Count -and $l.ListItems[$i].Name -ne 'Europe · IPE'){$i++}
if($i -eq $l.ListItems.Count){throw 'IPE unavailable'}
$l.SelectItem($i)
$m.Invoke($c,@())
if($r.ListItems.Count -ne 18 -or $r.ListItems[0].Name -ne 'IPE 80' -or $r.ListItems[1].Name -ne 'IPE 100' -or $r.ListItems[17].Name -ne 'IPE 600'){throw 'Dependent profile list not sorted'}
if($r.FirstSelectedItem.Expression -ne '"IPE / IPE 80"'){throw 'No selected profile'}
$r.SelectItem(6)
$m.Invoke($c,@())
if($r.FirstSelectedItem.Expression -ne '"IPE / IPE 200"'){throw 'Selection was not preserved'}
if($r.FirstSelectedItem.Value.ToString() -ne 'IPE / IPE 200'){throw 'Value list output is not the catalog designation'}
"PASS: standard Value Lists populate from the installed catalog and switching library replaces available profiles; unchanged library preserves selected profile."