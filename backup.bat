@echo off
REM Sistema de Backup com Versionamento
REM Uso: backup.bat [mensagem]

setlocal enabledelayedexpansion

REM Le a versao atual do arquivo version_X.X.X.txt
for %%f in (version_*.txt) do (
    set VERSION_FILE=%%f
    set /p VERSION=<%%f
    goto :version_found
)
:version_found

REM Data e hora usando PowerShell para formato confiavel
for /f %%a in ('powershell -command "Get-Date -Format yyyy-MM-dd"') do set DATE=%%a
for /f "tokens=1-2 delims=: " %%a in ('time /t') do (set TIME=%%a-%%b)
set DATETIME=%DATE%_%TIME::=-%

REM Nome do arquivo de backup
set BACKUP_NAME=v%VERSION%_%DATETIME%

REM Mensagem opcional
set MESSAGE=%~1
if "%MESSAGE%"=="" set MESSAGE=Backup automatico

echo ====================================
echo Sistema de Backup - TeklaTrussCreator
echo ====================================
echo.
echo Versao: %VERSION%
echo Data/Hora: %DATETIME%
echo Mensagem: %MESSAGE%
echo.

REM Pasta temporaria fora do Dropbox para evitar locks
set TEMP_BACKUP_DIR=%TEMP%\FCTruss_Backup_%DATETIME%
if exist "%TEMP_BACKUP_DIR%" rmdir /s /q "%TEMP_BACKUP_DIR%"
mkdir "%TEMP_BACKUP_DIR%"

REM Copia arquivos importantes (APENAS .cs, exclui outros)
echo Copiando arquivos .cs...
xcopy *.cs "%TEMP_BACKUP_DIR%\" /Y >nul 2>&1

REM Garante que a pasta de backup existe
if not exist .backup mkdir .backup

REM Cria arquivo de info
(
echo Backup: %BACKUP_NAME%
echo Versao: %VERSION%
echo Data: %DATE% %TIME%
echo Mensagem: %MESSAGE%
) > "%TEMP_BACKUP_DIR%\backup_info.txt"

REM Aguarda brevemente (apenas para garantir escrita em disco)
powershell -command "Start-Sleep -Seconds 2"

REM Compacta usando PowerShell
echo Compactando...
powershell -command "Compress-Archive -Path '%TEMP_BACKUP_DIR%\*' -DestinationPath '.backup\%BACKUP_NAME%.zip' -Force"

REM Remove pasta temporaria
rmdir /s /q "%TEMP_BACKUP_DIR%"

echo.
echo ====================================
echo Backup criado com sucesso!
echo ====================================
echo Arquivo: .backup\%BACKUP_NAME%.zip
echo.
pause
