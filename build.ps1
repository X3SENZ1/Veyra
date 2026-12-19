param([switch]$Stage,[switch]$Offline,[switch]$CompileOnly)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$PSScriptRoot\Brand\MakeIcon.ps1"
$common=@('/nologo','/platform:x64','/optimize+','/codepage:65001','/resource:Panel.xaml,Panel.xaml','/r:System.Xaml.dll','/r:System.Security.dll','/r:System.Web.Extensions.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll",'Profiles.cs','Engine.cs','Pulse.cs','Cloud.cs','Appearance.cs','Interaction.cs','ServerRows.cs','RouteCheck.cs','Brand\Metadata.cs')
$outputName=if($Stage){'Veyra.next.exe'}else{'Veyra.exe'}
& "$fx\csc.exe" /utf8output /target:winexe /win32icon:Brand\Veyra.ico "/out:$outputName" @common
if($LASTEXITCODE){throw 'build failed'}
if($CompileOnly){return}
& "$fx\csc.exe" /utf8output /target:exe /define:TEST /main:Pulse.Tests /out:Tests.exe @common Tests.cs
if($LASTEXITCODE){throw 'test build failed'}
& "$fx\csc.exe" /nologo /target:winexe /out:Fixture.exe Fixture.cs
if($LASTEXITCODE){throw 'fixture build failed'}
if($Offline){& .\Tests.exe --offline}else{& .\Tests.exe @args}
if($LASTEXITCODE){throw 'tests failed'}
