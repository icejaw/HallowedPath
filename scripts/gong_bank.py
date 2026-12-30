#!/usr/bin/env python3
"""Rebuild the checked-in Bazaar gong bank from the original stereo WAV."""
from pathlib import Path
from struct import pack
import sys
import wave


# Apply gain only to the deep ring, before the game's SFX and master controls.
GONG_GAIN_DB = 5.0


def short_id(name):
    # Wwise uses case-insensitive FNV-1 for named objects.
    value = 2166136261
    for byte in name.lower().encode("ascii"):
        value = (value * 16777619 & 0xffffffff) ^ byte
    return value


def chunk(tag, data):
    return tag + pack("<I", len(data)) + data


def bank(pcm):
    name = "icejaw_HallowedPath_Gong"
    bank_id = short_id(name)
    media, sound, action = (short_id(f"{name}_{part}") & 0x3fffffff
                            for part in ("media", "sound", "play"))

    # Wwise 2023.1 (bank 150), RoR2 project 6894. Align media to 16 bytes.
    header = pack("<IIIIII20x", 150, bank_id, short_id("SFX"), 16, 6894, 0)
    # Wwise PCM uses the compact extensible format and stereo channel mask.
    fmt = pack("<HHIIHHHHI", 0xfffe, 2, 48000, 192000, 4, 16, 6, 16, 0x3102)
    wem = chunk(b"RIFF", b"WAVE" + chunk(b"fmt ", fmt) + chunk(b"data", pcm))
    index = pack("<III", media, 0, len(wem))

    # Single in-memory PCM source routed directly to the game SFX bus.
    source = pack("<IIBIIB", sound, 0x10001, 0, media, len(wem), 0)
    # Wwise 150 voice properties: count, Volume property ID, then gain in dB.
    node = pack("<4xIIx", short_id("SFX_BUS"), 0)
    node += pack("<BBf", 1, 0, GONG_GAIN_DB)
    node += pack("<8xB8x", 1)
    play = pack("<IHI3xBI4x", action, 0x0403, sound, 4, bank_id)
    event = pack("<IBI", short_id("Play_" + name), 1, action)
    hierarchy = (pack("<I", 3) + chunk(b"\x02", source + node)
                 + chunk(b"\x03", play) + chunk(b"\x04", event))
    return (chunk(b"BKHD", header) + chunk(b"DIDX", index)
            + chunk(b"DATA", wem) + chunk(b"HIRC", hierarchy))


if __name__ == "__main__":
    with wave.open(sys.argv[1], "rb") as wav:
        if wav.getparams()[:3] != (2, 2, 48000) or not wav.getnframes():
            raise SystemExit("Expected stereo 16-bit PCM at 48 kHz")
        data = wav.readframes(wav.getnframes())
    target = Path(__file__).resolve().parents[1] / "src/HallowedPath/BazaarGong.bnk"
    target.write_bytes(bank(data))
