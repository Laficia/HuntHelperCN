[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$projectPath = Join-Path $repoRoot 'HuntHelper/HuntHelper.csproj'
[xml]$project = [IO.File]::ReadAllText($projectPath)
$internalName = $project.SelectSingleNode('/Project/PropertyGroup/AssemblyName').InnerText
$devDirectory = Join-Path $repoRoot "obj/dev/$internalName"

# Dalamud's saved watcher reloads this exact DLL after a successful rebuild.
& dotnet build $projectPath -c Release -t:Rebuild --nologo "-p:OutputPath=$devDirectory/"
if ($LASTEXITCODE -ne 0) { throw 'Developer build failed; inspect the build output before testing.' }
Write-Host "Developer DLL: $(Join-Path $devDirectory "$internalName.dll")"
