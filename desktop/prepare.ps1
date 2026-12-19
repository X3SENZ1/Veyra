$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
Copy-Item ..\Fonts\Inter-Inter-Regular.ttf ui\inter.ttf
Copy-Item ..\Fonts\Inter-InterDisplay-Regular.ttf ui\display.ttf
Copy-Item ..\Fonts\JetBrainsMono-Regular.ttf ui\mono.ttf
if(!(Test-Path .\icon.ico)){
  & ..\Brand\MakeIcon.ps1
  Copy-Item ..\Brand\Veyra.ico icon.ico
}
& npm.cmd run build
if($LASTEXITCODE){throw 'TypeScript compilation failed'}
