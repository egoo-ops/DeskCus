@echo off
setlocal

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo The .NET Framework C# compiler was not found.
    exit /b 1
)

"%CSC%" /nologo /target:winexe /optimize+ /out:"%~dp0DeskCus.exe" /resource:"%~dp0Assets\CatSilhouette.png",DeskCus.CatSilhouette.png /resource:"%~dp0Assets\CatBodyAtlas.png",DeskCus.CatBodyAtlas.png /resource:"%~dp0Assets\CatCollarAtlas.png",DeskCus.CatCollarAtlas.png /resource:"%~dp0Assets\CatBellAtlas.png",DeskCus.CatBellAtlas.png /resource:"%~dp0Assets\CatGroomBody.png",DeskCus.CatGroomBody.png /resource:"%~dp0Assets\CatGroomShade.png",DeskCus.CatGroomShade.png /resource:"%~dp0Assets\CatGroomCollar.png",DeskCus.CatGroomCollar.png /resource:"%~dp0Assets\CatGroomBell.png",DeskCus.CatGroomBell.png /resource:"%~dp0Assets\CatGroomPink.png",DeskCus.CatGroomPink.png /resource:"%~dp0Assets\CatGroomEye.png",DeskCus.CatGroomEye.png /resource:"%~dp0Assets\CharacterAtlas.png",DeskCus.CharacterAtlas.png /resource:"%~dp0Assets\ArmedCharacterAtlas.png",DeskCus.ArmedCharacterAtlas.png /resource:"%~dp0Assets\Shotgun.png",DeskCus.Shotgun.png /resource:"%~dp0Assets\MuzzleFlash.png",DeskCus.MuzzleFlash.png /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "%~dp0DeskCus.cs"
if errorlevel 1 exit /b %errorlevel%

echo Built "%~dp0DeskCus.exe"
