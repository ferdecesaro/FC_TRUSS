@echo off
REM Sistema de Restauracao de Backup
REM Uso: restore.bat [nome_do_arquivo.zip]

setlocal enabledelayedexpansion

if "%~1"=="" (
    echo ====================================
    echo Backups Disponiveis:
    echo ====================================
    echo.
    dir /b .backup\*.zip
    echo.
    echo Uso: restore.bat [nome_do_arquivo.zip]
    echo Exemplo: restore.bat v1.0.0_2026-02-08_17-00.zip
    echo.
    pause
    exit /b
)

set BACKUP_FILE=.backup\%~1

if not exist "%BACKUP_FILE%" (
    echo ERRO: Arquivo %BACKUP_FILE% nao encontrado!
    pause
    exit /b 1
)

echo ====================================
echo Sistema de Restauracao
echo ====================================
echo.
echo Arquivo: %BACKUP_FILE%
echo.
echo ATENCAO: Isso vai substituir os arquivos atuais!
echo.
set /p CONFIRM=Deseja continuar? (S/N): 

if /i not "%CONFIRM%"=="S" (
    echo Operacao cancelada.
    pause
    exit /b
)

echo.
echo Extraindo backup...

REM Extrai para pasta temporaria
if exist temp_restore rmdir /s /q temp_restore
powershell -command "Expand-Archive -Path '%BACKUP_FILE%' -DestinationPath 'temp_restore' -Force"

REM Copia arquivos de volta
echo Restaurando arquivos...
xcopy temp_restore\*.cs .\ /Y
xcopy temp_restore\*.csproj .\ /Y
xcopy temp_restore\*.md .\ /Y
xcopy temp_restore\version.txt .\ /Y
if exist temp_restore\LOG xcopy temp_restore\LOG LOG\ /E /Y
if exist temp_restore\.agent xcopy temp_restore\.agent .agent\ /E /Y

REM Mostra info do backup
if exist temp_restore\backup_info.txt (
    echo.
    echo ====================================
    echo Informacoes do Backup:
    echo ====================================
    type temp_restore\backup_info.txt
)

REM Remove pasta temporaria
rmdir /s /q temp_restore

echo.
echo ====================================
echo Restauracao concluida!
echo ====================================
echo.
pause
