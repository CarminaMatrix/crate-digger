const axios = require("axios");

// ---------------------------------------------------------
// SPOTIFY
// ---------------------------------------------------------

async function getSpotifyToken() {
    const clientId = process.env.SPOTIFY_CLIENT_ID;
    const clientSecret = process.env.SPOTIFY_CLIENT_SECRET;

    if (!clientId || !clientSecret) {
        console.warn("⚠️ Falta SPOTIFY_CLIENT_ID o SPOTIFY_CLIENT_SECRET en .env");
        return null;
    }

    const token = Buffer.from(`${clientId}:${clientSecret}`).toString("base64");

    try {
        const res = await axios.post(
            "https://accounts.spotify.com/api/token",
            "grant_type=client_credentials",
            {
                headers: {
                    Authorization: `Basic ${token}`,
                    "Content-Type": "application/x-www-form-urlencoded"
                }
            }
        );

        return res.data.access_token;
    } catch (err) {
        console.error("Error obteniendo token de Spotify:", err.message);
        return null;
    }
}

async function searchSpotify(query) {
    try {
        const token = await getSpotifyToken();
        if (!token) return null;

        const res = await axios.get(
            "https://api.spotify.com/v1/search",
            {
                params: {
                    q: query,
                    type: "track",
                    limit: 5
                },
                headers: {
                    Authorization: `Bearer ${token}`
                }
            }
        );

        if (!res.data.tracks.items.length) return null;

        return res.data.tracks.items.map(t => ({
            source: "spotify",
            title: t.name,
            artist: t.artists.map(a => a.name).join(", "),
            album: t.album.name,
            year: t.album.release_date?.substring(0, 4),
            trackNumber: t.track_number ?? null,
            discNumber: t.disc_number ?? null,
            isrc: t.external_ids?.isrc,
            cover: t.album.images?.[0]?.url || null
        }));
    } catch (err) {
        console.error("Error buscando en Spotify:", err.message);
        return null;
    }
}

// ---------------------------------------------------------
// MUSICBRAINZ
// ---------------------------------------------------------

async function searchMusicBrainz(query) {
    try {
        const res = await axios.get(
            "https://musicbrainz.org/ws/2/recording/",
            {
                params: {
                    query,
                    fmt: "json",
                    limit: 5
                },
                headers: {
                    "User-Agent": "winid3-api/1.0 (contact@example.com)"
                }
            }
        );

        if (!res.data.recordings.length) return null;

        return res.data.recordings.map(r => ({
            source: "musicbrainz",
            title: r.title,
            artist: r["artist-credit"]?.map(a => a.name).join(", "),
            album: r.releases?.[0]?.title,
            year: r.releases?.[0]?.date?.substring(0, 4),
            mbid: r.id,
            release_mbid: r.releases?.[0]?.id
        }));
    } catch (err) {
        console.error("Error buscando en MusicBrainz:", err.message);
        return null;
    }
}

// ---------------------------------------------------------
// COVER ART ARCHIVE
// ---------------------------------------------------------

async function getCoverArt(mbid) {
    if (!mbid) return null;

    try {
        const res = await axios.get(
            `https://coverartarchive.org/release/${mbid}`,
            { timeout: 5000 }
        );

        const img =
            res.data.images?.[0]?.image ||
            res.data.images?.[0]?.thumbnails?.large;

        return img || null;
    } catch (err) {
        return null;
    }
}

// ---------------------------------------------------------
// DISCOGS
// ---------------------------------------------------------

async function searchDiscogs(query) {
    try {
        const token = process.env.DISCOGS_TOKEN;

        if (!token) {
            console.warn("⚠️ Falta DISCOGS_TOKEN en .env");
            return null;
        }

        const res = await axios.get(
            "https://api.discogs.com/database/search",
            {
                params: {
                    q: query,
                    token,
                    type: "release",
                    per_page: 5
                }
            }
        );

        if (!res.data.results.length) return null;

        return res.data.results.map(r => ({
            source: "discogs",
            title: r.title,
            year: r.year,
            genre: r.genre?.join(", "),
            style: r.style?.join(", "),
            cover: r.cover_image,
            id: r.id
        }));
    } catch (err) {
        console.error("Error buscando en Discogs:", err.message);
        return null;
    }
}

// ---------------------------------------------------------
// EXPORT
// ---------------------------------------------------------

module.exports = {
    searchSpotify,
    searchMusicBrainz,
    getCoverArt,
    searchDiscogs
};
