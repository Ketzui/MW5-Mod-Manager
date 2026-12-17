$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe "/out:$PSScriptRoot\MW5Manager.exe" /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll "$PSScriptRoot\Manager.cs"
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
