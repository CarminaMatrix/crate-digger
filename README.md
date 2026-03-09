# 🎵 Crate Digger — ID3 Batch Tag Editor

Aplicación de escritorio para Windows que enriquece automáticamente los metadatos (ID3 tags) de archivos MP3/FLAC consultando Spotify, MusicBrainz y Discogs.

---

## Requisitos

- Windows 10/11 (64-bit)
- [Node.js 18 o superior](https://nodejs.org) — necesario para el servidor de APIs

---

## Instalación y configuración

### 1. Clonar o descargar el repositorio

```bash
git clone https://github.com/CarminaMatrix/crate-digger.git
cd crate-digger
```

O descarga el ZIP desde GitHub y descomprímelo.

### 2. Obtener tus credenciales de API

Necesitarás crear cuentas gratuitas en:

**Spotify**
1. Ve a [developer.spotify.com/dashboard](https://developer.spotify.com/dashboard)
2. Crea una nueva app (cualquier nombre)
3. Copia el `Client ID` y el `Client Secret`

**Discogs**
1. Ve a [discogs.com/settings/developers](https://www.discogs.com/settings/developers)
2. Genera un nuevo token personal
3. Copia el token

### 3. Ejecutar el script de configuración

Haz doble clic en `setup.bat` (o ejecútalo desde la terminal):

```bat
setup.bat
```

Este script:
- Verifica que Node.js esté instalado
- Instala las dependencias del servidor (`npm install`)
- Crea el archivo `winid3-api/.env` desde la plantilla (Si ejecutas el archivo setup.bat solo debes darle los datos que te solicita y crea el archivo por ti)

### 4. Editar el archivo `.env`
(Si ejecutas el archivo setup.bat solo debes darle los datos que te solicita y crea el archivo por ti) o hazlo manualmente
Abre `winid3-api/.env` con cualquier editor de texto y rellena tus credenciales:

```env
SPOTIFY_CLIENT_ID=pega_aqui_tu_client_id
SPOTIFY_CLIENT_SECRET=pega_aqui_tu_client_secret
DISCOGS_TOKEN=pega_aqui_tu_token
```

### 5. Ejecutar la aplicación

Abre `Id3BatchEditor.exe`. El servidor Node.js se inicia y se cierra automáticamente con la app.

---

## Uso

1. **Cargar carpeta** — selecciona una carpeta con archivos MP3 o FLAC
2. **Obtener tags** — consulta las APIs y rellena los metadatos que falten
3. Revisa los resultados en la tabla (puedes editar cualquier campo)
4. **Guardar cambios** — escribe los tags y la portada en los archivos

---

## Notas

- Si un archivo ya tiene título y artista, **no se sobreescriben** — solo se completan los campos vacíos.
- La portada se descarga automáticamente desde Spotify en alta resolución (640×640).
- MusicBrainz se consulta sin credenciales (API pública).
- El campo Género usa `"Pop"` como valor por defecto si ninguna fuente lo proporciona.

---

## Estructura del proyecto

```
Id3BatchEditor/
├── App.xaml / App.xaml.cs       # Inicio/cierre del servidor Node.js
├── Models/                      # AudioFile
├── ViewModels/                  # MainViewModel (lógica principal)
├── Views/                       # MainWindow.xaml (UI)
├── Infrastructure/              # Converters, ViewModelBase, RelayCommand
├── winid3-api/                  # Servidor Node.js
│   ├── server.js
│   ├── services/
│   │   ├── musicProviders.js    # Spotify, MusicBrainz, Discogs, CoverArt
│   │   ├── tagReader.js
│   │   └── tagWriter.js
│   ├── .env.example             # Plantilla de credenciales
│   └── package.json
└── setup.bat                    # Script de configuración inicial
```
