$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
try {
    [void](New-Item -ItemType Directory -Force -Path build,发布)
    $csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $csc /nologo /codepage:65001 /optimize+ /out:build\render.exe /define:BAKE src\Atlas.cs
    if($LASTEXITCODE){throw 'Atlas compiler failed'}
    & .\build\render.exe
    if($LASTEXITCODE){throw 'Frame render failed'}
    & $csc /nologo /codepage:65001 /optimize+ /out:build\kitten.exe src\Kitten.cs
    if($LASTEXITCODE){throw 'Cat compile failed'}
    & .\build\kitten.exe
    if($LASTEXITCODE){throw 'Cat render failed'}
    & $csc /nologo /codepage:65001 /optimize+ /define:BAKE /out:build\tips.exe src\PointerArt.cs
    if($LASTEXITCODE){throw 'Pointer compiler failed'}
    & .\build\tips.exe
    if($LASTEXITCODE){throw 'Pointer render failed'}
    & $csc /nologo /codepage:65001 /optimize+ /define:BAKE /out:build\pals.exe src\Companions.cs
    if($LASTEXITCODE){throw 'Companion compiler failed'}
    & .\build\pals.exe
    if($LASTEXITCODE){throw 'Companion sprites failed'}
    $palResources=foreach($i in 0..8){"/resource:build\pals\$i.png,pal$i";"/resource:build\pals\t$i.png,thumb$i"}
    & $csc /nologo /codepage:65001 /target:winexe /optimize+ /platform:x64 /out:发布\伴伴光标.exe /win32icon:build\star.ico /lib:"$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:UIAutomationClient.dll,UIAutomationTypes.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll /resource:build\pals\card.png,deck /resource:src\Panel.xaml,panel src\QuickPanel.cs /resource:art\小猫娘.png,star /resource:build\push.png,push /resource:build\cat0.png,cat0 /resource:build\cat1.png,cat1 @palResources src\Companions.cs src\PointerArt.cs src\DragContact.cs /resource:build\atlas.png,atlas /resource:art\原照头像.png,portrait src\Atlas.cs src\Character.cs src\Program.cs src\Overlay.cs src\Volume.cs src\Motion.cs
    if($LASTEXITCODE){throw 'Desktop compile failed'}
    & $csc /nologo /codepage:65001 /target:exe /out:build\grid.exe src\Grid.cs
    if($LASTEXITCODE){throw 'Template compiler failed'}
    & .\build\grid.exe
    if($LASTEXITCODE){throw 'Template render failed'}
    [void](New-Item -ItemType Directory -Force -Path '发布\上传示例')
    Copy-Item -LiteralPath build\grid.png -Destination '发布\上传示例\48格-绘制底稿.png' -Force
    Copy-Item -LiteralPath build\atlas.png -Destination '发布\上传示例\小猫娘Cosplay-48格示例.png' -Force
    Copy-Item -LiteralPath 'art\小猫娘Cosplay-全身.png' -Destination '发布\上传示例\小猫娘Cosplay-全身.png' -Force
    Copy-Item build\cat-atlas.png '发布\上传示例\团子-48格示例.png' -Force
    Copy-Item art\小猫娘.png '发布\上传示例\小猫娘-48格示例.png' -Force
    $html = [IO.File]::ReadAllText("$PSScriptRoot\src\play.html")
    $encoded=foreach($i in 0..8){[Convert]::ToBase64String([IO.File]::ReadAllBytes("$PSScriptRoot\build\pals\$i.png"))}
    $html=$html.Replace('__PAL_KEYS__',[IO.File]::ReadAllText("$PSScriptRoot\build\pals\keys.js")).Replace('__PALS__',($encoded -join "','"))
    $html = $html.Replace('__EDITOR__',[IO.File]::ReadAllText("$PSScriptRoot\src\editor.html"))
    $html = $html.Replace('__EDITOR_JS__',[IO.File]::ReadAllText("$PSScriptRoot\src\editor.js"))
    $html = $html.Replace('__PORTRAIT__',[Convert]::ToBase64String([IO.File]::ReadAllBytes("$PSScriptRoot\art\原照头像.png")))
    foreach($pair in @(@('TIP0','build\tip0.png'),@('TIP1','build\tip1.png'),@('TIP2','build\tip2.png'),@('STAR','art\小猫娘.png'),@('CAT0','build\cat0.png'),@('CAT1','build\cat1.png'),@('PUSH','build\push.png'),@('CATEXPORT','build\cat-atlas.png'))){
        $html=$html.Replace("__"+$pair[0]+"__",[Convert]::ToBase64String([IO.File]::ReadAllBytes("$PSScriptRoot\"+$pair[1])))
    }
    $html = $html.Replace('__GRID__',[Convert]::ToBase64String([IO.File]::ReadAllBytes("$PSScriptRoot\build\grid.png")))
    $html = $html.Replace('__ART__',[Convert]::ToBase64String([IO.File]::ReadAllBytes("$PSScriptRoot\build\atlas.png")))
    $html = $html.Replace('__FRAMES__',[IO.File]::ReadAllText("$PSScriptRoot\build\frames.json"))
    [IO.File]::WriteAllText("$PSScriptRoot\发布\伴伴光标.html",$html)
    Copy-Item -LiteralPath .\src\人物上传规范.txt -Destination .\发布 -Force
    if(Test-Path .\src\使用说明.txt){Copy-Item -LiteralPath .\src\使用说明.txt -Destination .\发布 -Force}
    Copy-Item -LiteralPath .\LICENSE,.\NOTICE.md -Destination .\发布 -Force
} finally {
    Pop-Location
}
