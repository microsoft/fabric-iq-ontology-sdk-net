@echo off
REM Build and test script for Microsoft FabricIQ Ontology SDK

echo === Building solution ===
dotnet build Microsoft.FabricIQ.Ontology.sln --configuration Release
if %ERRORLEVEL% neq 0 (
    echo Build failed!
    exit /b %ERRORLEVEL%
)

echo.
echo === Verifying format and analyzers ===
dotnet format Microsoft.FabricIQ.Ontology.sln --verify-no-changes --severity warn
if %ERRORLEVEL% neq 0 (
    echo Format/analyzer verification failed!
    exit /b %ERRORLEVEL%
)

echo.
echo === Running tests ===
dotnet test Microsoft.FabricIQ.Ontology.sln --configuration Release --no-build
if %ERRORLEVEL% neq 0 (
    echo Tests failed!
    exit /b %ERRORLEVEL%
)

echo.
echo === Packing NuGet package ===
dotnet pack src\Microsoft.FabricIQ.Ontology\Microsoft.FabricIQ.Ontology.csproj --configuration Release --no-build --output artifacts
if %ERRORLEVEL% neq 0 (
    echo Pack failed!
    exit /b %ERRORLEVEL%
)

echo.
echo === Build, test, and pack completed successfully ===
