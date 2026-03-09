@echo off
chcp 65001 >nul
echo ============================================
echo   CRATE DIGGER - Configuración inicial
echo ============================================
echo.

:: Verificar Node.js
where node >nul 2>&1
if %errorlevel% neq 0 (
    echo [ERROR] Node.js no está instalado.
    echo Descárgalo desde: https://nodejs.org
    pause
    exit /b 1
)

for /f "tokens=*" %%v in ('node --version') do set NODE_VER=%%v
echo [OK] Node.js encontrado: %NODE_VER%
echo.

:: Instalar dependencias npm
echo [1/2] Instalando dependencias del servidor...
cd /d "%~dp0winid3-api"
call npm install
if %errorlevel% neq 0 (
    echo [ERROR] Falló npm install.
    pause
    exit /b 1
)
echo [OK] Dependencias instaladas.
echo.

:: Crear .env si no existe
if exist ".env" (
    echo [OK] Archivo .env ya existe, no se sobreescribe.
) else (
    copy ".env.example" ".env" >nul
    echo [2/2] Archivo .env creado desde la plantilla.
    echo.
    echo  *** IMPORTANTE ***
    echo  Abre el archivo winid3-api\.env y rellena tus credenciales:
    echo.
    echo    SPOTIFY_CLIENT_ID      -> https://developer.spotify.com/dashboard
    echo    SPOTIFY_CLIENT_SECRET  -> https://developer.spotify.com/dashboard
    echo    DISCOGS_TOKEN          -> https://www.discogs.com/settings/developers
    echo.
    echo  Luego vuelve a ejecutar la app.
)

echo.
echo ============================================
echo   Configuración completada.
echo ============================================
pause
