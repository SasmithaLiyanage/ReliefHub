# Run from the /backend folder:  .\setup.ps1
$ErrorActionPreference = "Stop"
$sdk = (dotnet --version)
$major = $sdk.Split('.')[0]
$tfm = "$major.0"
$ver = "$major.*"
Write-Host "Detected .NET SDK $sdk -> net$tfm"

Get-ChildItem -Recurse -Filter *.csproj | ForEach-Object {
    (Get-Content $_.FullName) -replace '__TFM__', $tfm | Set-Content $_.FullName
}

if (-not (Test-Path ReliefHub.sln) -and -not (Test-Path ReliefHub.slnx)) { dotnet new sln -n ReliefHub }
Get-ChildItem -Recurse -Filter *.csproj | ForEach-Object { dotnet sln add $_.FullName }

dotnet add ReliefHub.Application package Microsoft.Extensions.DependencyInjection.Abstractions --version $ver
dotnet add ReliefHub.Infrastructure package Microsoft.EntityFrameworkCore.SqlServer --version $ver
dotnet add ReliefHub.Infrastructure package System.IdentityModel.Tokens.Jwt
dotnet add ReliefHub.Infrastructure package BCrypt.Net-Next
dotnet add ReliefHub.Api package Microsoft.AspNetCore.Authentication.JwtBearer --version $ver
dotnet add ReliefHub.Api package Microsoft.EntityFrameworkCore.Design --version $ver
dotnet add ReliefHub.Api package Swashbuckle.AspNetCore --version 6.9.0
dotnet add ReliefHub.Tests package Microsoft.NET.Test.Sdk
dotnet add ReliefHub.Tests package xunit
dotnet add ReliefHub.Tests package xunit.runner.visualstudio
dotnet add ReliefHub.Tests package Moq

dotnet tool update --global dotnet-ef
dotnet build
Write-Host "`nNext: create the first migration"
Write-Host "  dotnet ef migrations add Initial -p ReliefHub.Infrastructure -s ReliefHub.Api -o Persistence/Migrations"
Write-Host "  dotnet run --project ReliefHub.Api     (migrates + seeds in Development)"
