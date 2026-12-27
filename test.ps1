$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (!(Test-Path .\发布\伴伴光标.exe)){ & .\build.ps1 }
    $palResources=foreach($i in 0..8){"/resource:build\pals\$i.png,pal$i";"/resource:build\pals\t$i.png,thumb$i"}
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:exe /main:Tests /define:SESSION_TEST /optimize+ /platform:x64 /out:build\tests.exe /win32icon:build\star.ico /lib:"$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:UIAutomationClient.dll,UIAutomationTypes.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll /resource:build\pals\card.png,deck /resource:src\Panel.xaml,panel src\QuickPanel.cs /resource:art\小猫娘.png,star /resource:build\push.png,push /resource:build\cat0.png,cat0 /resource:build\cat1.png,cat1 @palResources src\Companions.cs src\PointerArt.cs src\DragContact.cs /resource:build\atlas.png,atlas /resource:art\原照头像.png,portrait src\Atlas.cs src\Character.cs src\Program.cs src\Overlay.cs src\Volume.cs src\Motion.cs src\Tests.cs
    if ($LASTEXITCODE) { throw "Test compiler failed" }
    & .\build\tests.exe
    if ($LASTEXITCODE) { throw "Tests failed" }
    $testFile = Join-Path $PSScriptRoot ("build\" + [guid]::NewGuid().ToString() + ".txt")
    $p=Start-Process -FilePath '.\发布\伴伴光标.exe' -ArgumentList ('--smoke "' + $testFile + '"') -WindowStyle Hidden -PassThru
    if (!$p.WaitForExit(6000)) {throw "Window test timed out"}
    $log = [IO.File]::ReadAllText($testFile)
    Write-Output $log
    if($log -notmatch "ticks=32 raw=True .*drawErrors=0 .*overlay=True"){throw "Window test failed"}
} finally {
    Pop-Location
}
