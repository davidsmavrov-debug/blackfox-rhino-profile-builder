param([string]$Build=(Join-Path $PSScriptRoot 'build'),[string]$Rhino='C:\Program Files\Rhino 8')
$ErrorActionPreference='Stop'
$compiler=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$common=Join-Path $Rhino 'System\RhinoCommon.dll'
$exe=Join-Path $Build 'MemberEditingRegression.exe'
& $compiler /nologo /target:exe /optimize+ "/reference:$common" "/reference:$(Join-Path $Build 'BlackFox.ProfileCore.dll')" "/out:$exe" (Join-Path $PSScriptRoot 'MemberEditingRegression.cs')
if($LASTEXITCODE -ne 0){throw 'Regression compilation failed'}
& $exe $Rhino $Build
if($LASTEXITCODE -ne 0){throw "Native member editing regression failed (exit $LASTEXITCODE)"}