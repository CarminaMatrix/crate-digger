require("dotenv").config();

const express = require("express");
const cors = require("cors");
const pLimit = require("p-limit");

const { readTags } = require("./services/tagReader");
const { writeTags } = require("./services/tagWriter");

const {
    searchSpotify,
    searchMusicBrainz,
    getCoverArt,
    searchDiscogs
} = require("./services/musicProviders");

const app = express();
app.use(cors());
app.use(express.json());

// Pool de concurrencia
const limit = pLimit(10);

async function processWithConcurrency(items, handler) {
    return Promise.all(
        items.map(item =>
            limit(async () => {
                try {
                    const result = await handler(item);
                    return { success: true, ...result };
                } catch (err) {
                    return { success: false, error: err.message, item };
                }
            })
        )
    );
}

// ---------------- VALIDACIONES ----------------

function isNonEmptyString(value) {
    return typeof value === "string" && value.trim().length > 0;
}

function isMp3Path(value) {
    return isNonEmptyString(value) && value.toLowerCase().endsWith(".mp3");
}

function validateFilesArray(files) {
    if (!Array.isArray(files) || files.length === 0) {
        return "Debes enviar un arreglo 'files' con rutas de archivos";
    }
    if (!files.every(isMp3Path)) {
        return "Todos los elementos de 'files' deben ser rutas .mp3 válidas";
    }
    return null;
}

function validateEntriesArray(entries) {
    if (!Array.isArray(entries) || entries.length === 0) {
        return "Debes enviar un arreglo 'entries' con objetos { file, tags, cover? }";
    }

    for (const e of entries) {
        if (typeof e !== "object" || e === null) {
            return "Cada elemento de 'entries' debe ser un objeto";
        }

        if (!isMp3Path(e.file)) {
            return "Cada 'entry.file' debe ser una ruta .mp3 válida";
        }

        if (typeof e.tags !== "object" || e.tags === null) {
            return "Cada 'entry' debe incluir un objeto 'tags'";
        }

        const { title, artist, album } = e.tags;

        if (title != null && !isNonEmptyString(title)) {
            return "Si se especifica, 'tags.title' debe ser un string no vacío";
        }
        if (artist != null && !isNonEmptyString(artist)) {
            return "Si se especifica, 'tags.artist' debe ser un string no vacío";
        }
        if (album != null && !isNonEmptyString(album)) {
            return "Si se especifica, 'tags.album' debe ser un string no vacío";
        }

        if (e.cover) {
            const { mime, dataBase64 } = e.cover;
            if (!isNonEmptyString(mime) || !isNonEmptyString(dataBase64)) {
                return "Si se envía 'cover', debe incluir 'mime' y 'dataBase64'";
            }
        }
    }

    return null;
}

// ---------------- RUTAS ORIGINALES ----------------

app.get("/api/tags", (req, res) => {
    res.json({
        message: "winid3-api funcionando.",
        usage: {
            read: "POST /api/tags con { files: [ 'D:/mp3-tests/archivo1.mp3', ... ] }",
            write: "POST /api/save-tags con { entries: [ { file, tags, cover? }, ... ] }",
            enrich: "POST /api/enrich con { query, file }"
        }
    });
});

app.post("/api/tags", async (req, res) => {
    const { files } = req.body;

    const validationError = validateFilesArray(files);
    if (validationError) {
        return res.status(400).json({ error: validationError });
    }

    try {
        const results = await processWithConcurrency(files, readTags);
        res.json({ count: results.length, results });
    } catch (err) {
        res.status(500).json({ error: "Error procesando archivos" });
    }
});

app.post("/api/save-tags", async (req, res) => {
    const { entries } = req.body;

    const validationError = validateEntriesArray(entries);
    if (validationError) {
        return res.status(400).json({ error: validationError });
    }

    try {
        const results = await processWithConcurrency(entries, writeTags);
        res.json({ count: results.length, results });
    } catch (err) {
        res.status(500).json({ error: "Error guardando tags" });
    }
});

// ---------------- NUEVO ENDPOINT: ENRICH ----------------

app.post("/api/enrich", async (req, res) => {
    const { query, file } = req.body;

    if (!isNonEmptyString(query)) {
        return res.status(400).json({ error: "Debes enviar un 'query' válido" });
    }

    if (!isMp3Path(file)) {
        return res.status(400).json({ error: "Debes enviar un 'file' .mp3 válido" });
    }

    try {
        const local = await readTags(file);

        const spotify = await searchSpotify(query);
        const mb = await searchMusicBrainz(query);
        const discogs = await searchDiscogs(query);

        let cover = null;

        if (mb?.[0]?.release_mbid) {
            cover = await getCoverArt(mb[0].release_mbid);
        }

        res.json({
            local,
            spotify,
            musicbrainz: mb,
            discogs,
            cover
        });
    } catch (err) {
        res.status(500).json({ error: "Error enriqueciendo metadatos" });
    }
});

// ---------------- INICIO DEL SERVIDOR ----------------

app.listen(3000, () => {
    console.log("winid3-api corriendo en http://localhost:3000");
});
