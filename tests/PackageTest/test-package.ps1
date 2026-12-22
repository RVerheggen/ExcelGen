<#
.SYNOPSIS
Installs the ExcelGen package into a new project and runs an export with one specific .NET SDK.
.PARAMETER Package
Folder with the package to test. Without it, the script packs the current code.
.EXAMPLE
./test-package.ps1 -Sdk 8
.EXAMPLE
./test-package.ps1 -Sdk 8 -Package ./artifacts
#>
param(
    [Parameter(Mandatory)] [int] $Sdk,
    [string] $Package,
    [int] $Framework = $Sdk
)

$ErrorActionPreference = 'Stop'

# Outside the repository, so that its build settings cannot influence the result.
$folder = Join-Path ([IO.Path]::GetTempPath()) "excelgen-$([Guid]::NewGuid().ToString('N'))"
$project = Join-Path $folder 'project'

if ($Package) {
    if (-not (Test-Path $Package -PathType Container)) {
        throw "Package folder '$Package' does not exist. Leave out -Package to test the current code."
    }
    $source = (Resolve-Path $Package).Path
}
else {
    $source = Join-Path $folder 'package'
}

New-Item -ItemType Directory $project | Out-Null
Push-Location $PSScriptRoot
try {
    if (-not $Package) {
        Write-Host 'Packing the current code'
        dotnet pack ../../src/ExcelGen.Runtime --configuration Release --output $source --verbosity quiet
        if ($LASTEXITCODE -ne 0) { throw 'Packing ExcelGen failed.' }
    }

    $file = @(Get-ChildItem $source -Filter 'ExcelGen.*.nupkg')
    if ($file.Count -ne 1) { throw "Expected one ExcelGen package in $source, found $($file.Count)." }
    $version = $file[0].BaseName.Substring('ExcelGen.'.Length)

    Copy-Item 'Program.cs' $project

    Set-Content (Join-Path $project 'global.json') "{ `"sdk`": { `"version`": `"$Sdk.0.100`", `"rollForward`": `"latestFeature`" } }"
    # Its own package folder, because a cached package with the same version would hide changes.
    Set-Content (Join-Path $project 'nuget.config') @"
<configuration>
  <config><add key="globalPackagesFolder" value="packages" /></config>
  <packageSources>
    <clear />
    <add key="local" value="$source" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
"@
    Set-Content (Join-Path $project 'PackageTest.csproj') @"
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

    Set-Location $project
    Write-Host "ExcelGen $version, SDK $(dotnet --version), net$Framework.0"
    dotnet run --configuration Release
    if ($LASTEXITCODE -ne 0) { throw "Package test failed for SDK $Sdk and net$Framework.0." }
}
finally {
    Pop-Location
    Remove-Item $folder -Recurse -Force -ErrorAction SilentlyContinue
}
