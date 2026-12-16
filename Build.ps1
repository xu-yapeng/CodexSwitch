$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    if(Get-Command g++ -ErrorAction SilentlyContinue){ & .\Native\Compile.ps1 }
    elseif(!(Test-Path Native\LiveGlass.dll)){ throw 'Install x64 MinGW-w64 to build the Direct3D renderer.' }
    dotnet publish .\CodexSwitch.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableSingleFileAnalyzer=false -o .\bin\app
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
    dotnet .\bin\Release\net8.0-windows\win-x64\CodexSwitch.dll --test
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
    dotnet .\bin\Release\net8.0-windows\win-x64\CodexSwitch.dll --test --english
    if ($LASTEXITCODE -ne 0) { throw "English tests failed" }
    Copy-Item -LiteralPath .\README.md,.\README.en.md,.\NOTICE.md -Destination .\bin\app -Force
    Copy-Item -LiteralPath .\Upstream\LICENSE -Destination .\bin\app\LICENSE -Force
} finally {
    Pop-Location
}
