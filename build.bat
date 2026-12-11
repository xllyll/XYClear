@echo off
chcp 65001 >nul
rem 用系统自带的 .NET Framework 4 编译器构建，不需要安装 SDK 或 Visual Studio。
setlocal
cd /d "%~dp0"

set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%FW%\csc.exe" (
  echo [错误] 找不到 .NET Framework 4 编译器：%FW%\csc.exe
  exit /b 1
)

set REFS=/r:System.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll
set REFS=%REFS% /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\PresentationFramework.dll"
set COMMON=/nologo /optimize+ /codepage:65001 /resource:src\UI\MainWindow.xaml,MainWindow.xaml /resource:assets\XYClear.ico,XYClear.ico

echo [1/2] 编译 XYClear.exe ...
"%FW%\csc.exe" %COMMON% %REFS% /target:winexe /win32icon:assets\XYClear.ico /out:XYClear.exe /win32manifest:app.manifest /recurse:src\*.cs
if errorlevel 1 exit /b 1

echo [2/2] 编译 SelfTest.exe ...
"%FW%\csc.exe" %COMMON% %REFS% /target:exe /out:SelfTest.exe /main:DiskCleaner.Tests.SelfTestProgram /recurse:src\*.cs /recurse:tests\*.cs
if errorlevel 1 exit /b 1

echo 构建完成：XYClear.exe（主程序） SelfTest.exe（自检）
