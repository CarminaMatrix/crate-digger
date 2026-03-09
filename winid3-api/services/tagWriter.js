const NodeID3 = require("node-id3");

async function writeTags(entry) {
    const { file, tags, cover } = entry;

    const nodeTags = {
        title: tags.title,
        artist: tags.artist,
        album: tags.album,
        year: tags.year,
        TRCK: tags.trackNumber,
        genre: tags.genre
    };

    if (cover?.dataBase64 && cover?.mime) {
        nodeTags.APIC = {
            mime: cover.mime,
            type: { id: 3, name: "front cover" },
            description: cover.description || "",
            imageBuffer: Buffer.from(cover.dataBase64, "base64")
        };
    }

    const ok = await NodeID3.Promise.update(nodeTags, file);

    if (!ok) throw new Error("No se pudieron escribir los tags");

    return { file, updated: true, message: "Tags actualizados correctamente" };
}

module.exports = { writeTags };
