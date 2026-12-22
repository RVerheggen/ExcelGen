<#
.SYNOPSIS
Installs the packed ExcelGen package into a new project and runs an export with one specific .NET SDK.
.EXAMPLE
./test-package.ps1 -Package ./artifacts -Sdk 8
#>
param(
    [Parameter(Mandatory)] [string] $Package,
    [Parameter(Mandatory)] [int] $Sdk,
    [int] $Framework = $Sdk
)

$ErrorActionPreference = 'Stop'
$source = (Resolve-Path $Package).Path
$file = @(Get-ChildItem $source -Filter 'ExcelGen.*.nupkg')
if ($file.Count -ne 1) { throw "Expected one ExcelGen package in $source, found $($file.Count)." }
$version = $file[0].BaseName.Substring('ExcelGen.'.Length)

# Outside the repository, so that its build settings cannot influence the result.
$folder = Join-Path ([IO.Path]::GetTempPath()) "excelgen-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory $folder | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'Program.cs') $folder

Set-Content (Join-Path $folder 'global.json') "{ `"sdk`": { `"version`": `"$Sdk.0.100`", `"rollForward`": `"latestFeature`" } }"
# Its own package folder, because a cached package with the same version would hide changes.
Set-Content (Join-Path $folder 'nuget.config') @"
<configuration>
  <config><add key="globalPackagesFolder" value="packages" /></config>
  <packageSources>
    <clear />
    <add key="local" value="$source" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
"@
Set-Content (Join-Path $folder 'PackageTest.csproj') @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net$Framework.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <!-- Out-of-support warnings and known vulnerabilities of .NET itself are not what this tests. -->
    <CheckEolTargetFramework>false</CheckEolTargetFramework>
    <NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
  <ItemGroup><PackageReference Include="ExcelGen" Version="$version" /></ItemGroup>
</Project>
"@

Push-Location $folder
try {
    Write-Host "ExcelGen $version, SDK $(dotnet --version), net$Framework.0"
    dotnet run --configuration Release
    if ($LASTEXITCODE -ne 0) { throw "Package test failed for SDK $Sdk and net$Framework.0." }
}
finally {
    Pop-Location
    Remove-Item $folder -Recurse -Force -ErrorAction SilentlyContinue
}
