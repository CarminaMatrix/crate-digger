const NodeID3 = require("node-id3");
const sharp = require("sharp");

async function readTags(filePath) {
    const tags = await NodeID3.Promise.read(filePath, { noRaw: true });

    let cover = null;

    if (tags.image && tags.image.imageBuffer) {
        const resized = await sharp(tags.image.imageBuffer)
            .resize(500, 500, { fit: "inside" })
            .toBuffer();

        cover = {
            mime: tags.image.mime || "image/jpeg",
            description: tags.image.description || "",
            type: tags.image.type?.name || "front cover",
            dataBase64: resized.toString("base64")
        };
    }

    return {
        file: filePath,
        tags: {
            title: tags.title || "",
            artist: tags.artist || "",
            album: tags.album || "",
            year: tags.year || "",
            trackNumber: tags.trackNumber || tags.TRCK || "",
            genre: tags.genre || ""
        },
        cover
    };
}

module.exports = { readTags };
