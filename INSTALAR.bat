@echo off
chcp 65001 >nul
setlocal
set "DEST=%LOCALAPPDATA%\PrintVoz"
echo.
echo  Instalando / atualizando o PrintVoz...
rem 1) fecha a versao antiga (Bolinha de Print) ou uma versao anterior do PrintVoz que esteja aberta
taskkill /F /IM BolinhaPrint.exe >nul 2>&1
taskkill /F /IM PrintVoz.exe >nul 2>&1
timeout /t 2 /nobreak >nul
rem 2) remove os atalhos e a instalacao da versao antiga (suas configuracoes e a numeracao dos prints sao mantidas)
del "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\BolinhaPrint.lnk" >nul 2>&1
del "%USERPROFILE%\Desktop\Bolinha de Print.lnk" >nul 2>&1
if exist "%LOCALAPPDATA%\BolinhaPrint" rmdir /s /q "%LOCALAPPDATA%\BolinhaPrint" >nul 2>&1
rem 3) instala a nova versao
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%~dp0PrintVoz.exe" "%DEST%\" >nul
if errorlevel 1 (
  echo.
  echo  ERRO ao copiar. Feche o PrintVoz e tente de novo.
  pause
  exit /b 1
)
copy /y "%~dp0PrintVoz.ico" "%DEST%\" >nul
rem 4) abre (ele mesmo se coloca para iniciar junto com o Windows)
start "" "%DEST%\PrintVoz.exe"
echo.
echo  Pronto! O PrintVoz foi instalado em: %DEST%
echo  A bolinha ja apareceu na tela. Pode fechar esta janela.
timeout /t 6 >nul
