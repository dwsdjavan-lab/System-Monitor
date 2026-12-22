@echo off
setlocal
cd /d "%~dp0"
title Compilar System Monitor

set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo Compilador do .NET Framework 4 nao encontrado.
    goto fim
)
if not exist "Monitor.cs" (
    echo Nao achei o arquivo Monitor.cs nesta pasta.
    goto fim
)
if not exist "app.manifest" (
    echo Nao achei o arquivo app.manifest nesta pasta.
    goto fim
)
if not exist "logo-neon.ico" (
    echo Nao achei o arquivo logo-neon.ico nesta pasta.
    goto fim
)
tasklist /fi "imagename eq SystemMonitor.exe" | find /i "SystemMonitor.exe" >nul && goto aberto
tasklist /fi "imagename eq MeuMonitorNativo.exe" | find /i "MeuMonitorNativo.exe" >nul && goto aberto

echo Compilando...
"%CSC%" /nologo /target:winexe /optimize+ /out:SystemMonitor.exe /win32icon:logo-neon.ico /win32manifest:app.manifest /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll Monitor.cs
if errorlevel 1 (
    echo.
    echo DEU ERRO. Tire um print desta janela.
    goto fim
)
echo.
echo Pronto: SystemMonitor.exe foi gerado.
start "" "SystemMonitor.exe"
goto fim

:aberto
echo O monitor esta aberto. Feche pelo botao direito, em Sair, e rode de novo.

:fim
echo.
pause
