# Revolve native regression tests (v1.0.1)

`RevolveRegression.cs` builds with Windows .NET Framework 4 C# compiler against the selected host's RhinoCommon.dll, Grasshopper.dll, Microsoft.CSharp.dll and the built BlackFox.ProfileCore.dll. Put the executable alongside the built plugin, then run with the Rhino installation path followed by optional `all` to test every catalog profile. E.g.:

```powershell
$rhino = 'C:\Program Files\Rhino 8'
$build = '.\build'
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe "/reference:$rhino\System\RhinoCommon.dll" "/reference:$rhino\Plug-ins\Grasshopper\Grasshopper.dll" /reference:Microsoft.CSharp.dll "/reference:$build\BlackFox.ProfileCore.dll" "/out:$build\RevolveRegression.exe" .\RevolveRegression.cs
& "$build\RevolveRegression.exe" $rhino all
```

The native RhinoCore test checks CHS, RHS, SHS, IPE and FLAT at zero gap, positive model-unit clearance, positive and negative 90/360 degree sweeps, mm/m/in equivalents, closed manifold edges, and actual Pappus volume versus exact area and radial centroid. It also checks invalid clearance rejection. Run the same executable compiled against the old plugin: baseline reports existing zero-gap cases and fails for the absent clearance overload. `GhRoundtrip.cs` independently serializes the old four-input Grasshopper component (`write`) and loads it with the updated component (`read`); compile against RhinoCommon, Grasshopper, GH_IO and System.Drawing. The read test populates persistent inputs, solves a GH document, validates a closed solid and checks its expected volume. Rhino6 native execution remains unverified; its backported source was tested with Rhino7 native runtime.