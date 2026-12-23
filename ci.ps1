# Build and test as GitHub does. Compiles against the .NET 4.0 libraries, so that nothing
# newer than old Windows has can slip in.
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force out, out\ref | Out-Null
Invoke-WebRequest -UseBasicParsing https://api.nuget.org/v3-flatcontainer/microsoft.netframework.referenceassemblies.net40/1.0.3/microsoft.netframework.referenceassemblies.net40.1.0.3.nupkg -OutFile out\ref\net40.zip
Expand-Archive out\ref\net40.zip out\ref\net40 -Force
$lib = 'out\ref\net40\build\.NETFramework\v4.0'
$csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$refs = 'mscorlib','System','System.Core','System.Drawing','System.Windows.Forms' | ForEach-Object { "/r:$lib\$_.dll" }
$core = 'Dyes','Tiff','Picture','Analysis','Scoring','Report','Csv' | ForEach-Object { "src\$_.cs" }

function Compile([string[]]$arguments) {
    & $csc /nologo /noconfig /nostdlib+ $refs $arguments
    if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }
}

Compile (@('/target:winexe', '/out:out\Lociscope.exe', '/win32icon:src\icon.ico', '/win32manifest:src\app.manifest', '/resource:src\example.png,example.png') + (Get-ChildItem src\*.cs | ForEach-Object { "src\$($_.Name)" }))
Compile (@('/out:out\Tests.exe') + $core + 'tests\Tests.cs', 'tests\Drawn.cs')
Compile @('/out:out\UiCheck.exe', '/r:out\Lociscope.exe', 'tests\UiCheck.cs', 'tests\Drawn.cs')

& out\Tests.exe tests\data src\example.png
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
& out\UiCheck.exe
if ($LASTEXITCODE -ne 0) { throw 'The window check failed.' }

Copy-Item LICENSE, NOTICE, README.md out
Compress-Archive -Force -Path out\Lociscope.exe, out\LICENSE, out\NOTICE, out\README.md -DestinationPath out\Lociscope-windows.zip
