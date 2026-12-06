@echo off
chcp 65001 >nul
setlocal

set "ROOT=%~dp0"
set "SLN=%ROOT%NeteaseLyric.sln"
set "OUT=%ROOT%NeteaseLyric\bin\Release\net8.0-windows10.0.19041.0"
set "APP=%LOCALAPPDATA%\NeteaseLyric\app"
set "LNK=%USERPROFILE%\Desktop"

echo [1/3] 构建 Release ...
dotnet build "%SLN%" -c Release -v q -nologo
if errorlevel 1 goto fail

echo [2/3] 部署到 %APP% ...
if exist "%APP%" rd /s /q "%APP%"
mkdir "%APP%" 2>nul
xcopy "%OUT%\*" "%APP%\" /E /I /Y >nul
copy "%ROOT%NeteaseLyric\Assets\neteaselyric.ico" "%APP%\app.ico" >nul
del "%APP%\*.pdb" >nul 2>nul

echo [3/3] 刷新桌面快捷方式 ...
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ws = New-Object -ComObject WScript.Shell; $d = [Environment]::GetFolderPath('Desktop'); $app = Join-Path $env:LOCALAPPDATA 'NeteaseLyric\app'; $l = $ws.CreateShortcut((Join-Path $d '网易云桌面歌词.lnk')); $l.TargetPath = (Join-Path $app 'NeteaseLyric.exe'); $l.WorkingDirectory = $app; $l.IconLocation = ((Join-Path $app 'app.ico') + ',0'); $l.Description = '网易云桌面歌词'; $l.Save()"

echo.
echo 完成：桌面快捷方式已指向最新构建。
echo 运行位置：%APP%
exit /b 0

:fail
echo.
echo 构建失败，未部署（桌面上的旧版本保持不变）。
exit /b 1
