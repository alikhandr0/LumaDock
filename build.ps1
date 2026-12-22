param([string]$OutDir = "$PSScriptRoot\dist",[switch]$Test)
$ErrorActionPreference = 'Stop'
$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$compiler = Join-Path $framework "csc.exe"
$null=New-Item -ItemType Directory -Force -Path $OutDir
$OutDir = (Resolve-Path -LiteralPath $OutDir).Path
$refs = @('System.dll','System.Core.dll','System.Xml.dll','System.Drawing.dll','System.Management.dll','System.Xaml.dll','System.Windows.Forms.dll','Microsoft.CSharp.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll') | ForEach-Object { "/reference:$framework\$_" }
$options = @('/nologo','/platform:x64','/codepage:65001','/optimize+','/langversion:5',"/win32manifest:$PSScriptRoot\app.manifest") + $refs
function Invoke-LumaCompiler {
    & $compiler @options @args
    if($LASTEXITCODE -ne 0){throw 'C# compilation failed'}
}
function Invoke-LumaBinary([string]$File,[string]$Params) {
    $p = Start-Process -FilePath $File -ArgumentList $Params -WindowStyle Hidden -Wait -PassThru
    if($p.ExitCode -ne 0){throw "$File exited with $($p.ExitCode)"}
}
$mark = "$PSScriptRoot\art\Mark.cs"
Invoke-LumaCompiler /target:exe /define:MAKEICON "/out:$OutDir\MakeIcon.exe" $mark
Invoke-LumaBinary "$OutDir\MakeIcon.exe" ('"'+$OutDir+'\Luma.ico"')
$options += "/win32icon:$OutDir\Luma.ico"
$files = @(Get-ChildItem -LiteralPath "$PSScriptRoot\src" -Filter '*.cs' | ForEach-Object { $_.FullName })
Invoke-LumaCompiler /target:winexe "/out:$OutDir\LumaDock.exe" $mark @files
if(Test-Path "$PSScriptRoot\setup\Installer.cs"){
    Invoke-LumaCompiler /target:winexe "/out:$OutDir\LumaDock-Setup.exe" "/resource:$OutDir\LumaDock.exe,LumaDock.exe" $mark "$PSScriptRoot\src\Ui.cs" "$PSScriptRoot\setup\Installer.cs"
}
if($Test){
    $checks = @(Get-ChildItem -LiteralPath "$PSScriptRoot\tests" -Filter '*.cs' | ForEach-Object { $_.FullName })
    Invoke-LumaCompiler /target:exe /main:Luma.Tests "/out:$OutDir\Checks.exe" $mark @files @checks
    & "$OutDir\Checks.exe" $OutDir
    if($LASTEXITCODE -ne 0){throw 'Tests failed'}
}
