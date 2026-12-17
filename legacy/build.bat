@echo off
chcp 65001 >nul
rem Сборка VolumeWheel.exe (один файл, без консоли). Нужны пакеты из requirements.txt.
cd /d "%~dp0"
python volume_wheel.py --make-icon icon.ico || goto :err
python -m PyInstaller --noconfirm --clean --onefile --windowed --name VolumeWheel --icon icon.ico ^
  --hidden-import pynput.mouse._win32 --hidden-import pynput.keyboard._win32 ^
  --hidden-import pystray._win32 volume_wheel.py || goto :err
echo.
echo Готово: dist\VolumeWheel.exe
exit /b 0
:err
echo Ошибка сборки
exit /b 1
