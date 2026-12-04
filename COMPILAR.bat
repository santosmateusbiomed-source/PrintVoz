@echo off
rem Recria o PrintVoz.exe a partir do codigo-fonte, usando o compilador que ja vem no Windows.
cd /d "%~dp0src"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo Nao encontrei o compilador do .NET Framework neste computador.
  pause
  exit /b 1
)
"%CSC%" /nologo /target:winexe /codepage:65001 /win32icon:..\PrintVoz.ico /out:..\PrintVoz.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Security.dll PrintVoz.cs
if errorlevel 1 (
  echo ERRO ao compilar.
  pause
  exit /b 1
)
echo Pronto: o PrintVoz.exe foi recriado na pasta acima.
pause
