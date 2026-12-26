param([string]$Rhino = 'C:\Program Files\Rhino 8',[string]$BuildDir='build')
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$system = Join-Path $Rhino 'System'
$gh = Join-Path $Rhino 'Plug-ins\Grasshopper'
$src = Join-Path $PSScriptRoot 'src'
$package = New-Item (Join-Path $PSScriptRoot $BuildDir) -ItemType Directory -Force
$misc = New-Item (Join-Path $package.FullName 'misc') -ItemType Directory -Force
$core = Join-Path $package.FullName 'BlackFox.ProfileCore.dll'
$common = Join-Path $system 'RhinoCommon.dll'

function Compile([string[]]$Arguments) {
    & $compiler /nologo /target:library /optimize+ "/reference:$common" @Arguments
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
}

$resource = Join-Path $src 'European.tsv'
Compile @("/out:$core", "/resource:$resource,European.tsv", "/resource:$(Join-Path $src 'Standardized.tsv'),Standardized.tsv", '/reference:System.Drawing.dll', (Join-Path $src 'ProfileIcons.cs'), (Join-Path $src 'Core.cs'), (Join-Path $src 'Recipes.cs'))
$rhp = Join-Path $package.FullName 'BlackFox.ProfileRhino.rhp'
Compile @("/out:$rhp", "/reference:$core", '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll', '/reference:System.Xml.dll', (Join-Path $src 'RhinoPlugin.cs'), (Join-Path $src 'ToolbarPlacement.cs'))
$gha = Join-Path $package.FullName 'BlackFox.ProfileGrasshopper.gha'
$ghRef = Join-Path $gh 'Grasshopper.dll'
$ghIo = Join-Path $gh 'GH_IO.dll'
Compile @("/out:$gha", "/reference:$core", "/reference:$ghRef", "/reference:$ghIo", '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll', (Join-Path $src 'Grasshopper.cs'))
Copy-Item (Join-Path $PSScriptRoot 'manifest.yml') $package.FullName
Copy-Item (Join-Path $PSScriptRoot 'BlackFox.ProfileRhino.rui') $package.FullName
foreach ($file in @('LICENSE','Steel Section Database LICENSE.txt','README.md','Standardized SOURCES.md','Standardized LICENSES.txt')) {
    Copy-Item (Join-Path $PSScriptRoot $file) $misc.FullName
}
$previous = Get-ChildItem -LiteralPath $package.FullName -Filter '*.yak' -File
foreach ($file in $previous) { Move-Item -LiteralPath $file.FullName -Destination $PSScriptRoot -Force }
Push-Location $package.FullName
try {
    & (Join-Path $system 'Yak.exe') build --platform win
    if ($LASTEXITCODE -ne 0) { throw 'Yak packaging failed.' }
} finally { Pop-Location }

