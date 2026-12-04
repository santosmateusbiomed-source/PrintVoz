@echo off
chcp 65001 >nul
taskkill /F /IM PrintVoz.exe >nul 2>&1
taskkill /F /IM BolinhaPrint.exe >nul 2>&1
timeout /t 2 /nobreak >nul
del "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\PrintVoz.lnk" >nul 2>&1
del "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\BolinhaPrint.lnk" >nul 2>&1
del "%USERPROFILE%\Desktop\PrintVoz.lnk" >nul 2>&1
if exist "%LOCALAPPDATA%\PrintVoz" rmdir /s /q "%LOCALAPPDATA%\PrintVoz"
echo PrintVoz removido. (Seus prints e configuracoes nao foram apagados.)
pause
