$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try{
 g++ -std=c++17 -O3 -shared -static -static-libgcc -static-libstdc++ -s -o LiveGlass.dll LiveGlass.cpp -ld3d11 -ld3dcompiler_47 -lgdi32 -luser32
 if($LASTEXITCODE -ne 0){throw 'LiveGlass build failed'}
}finally{Pop-Location}
