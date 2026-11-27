$ErrorActionPreference = 'Stop'

dotnet publish "$PSScriptRoot\ProxyGen\ProxyGen.csproj" `
  --configuration Release `
  --runtime win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:DebugType=None `
  -p:DebugSymbols=false `
  --output "$PSScriptRoot\dist"

Write-Host "Pronto: $PSScriptRoot\dist\ProxyGen.exe"
