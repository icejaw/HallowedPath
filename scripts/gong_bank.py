#!/usr/bin/env python3
"""Build the Bazaar gong bank from the ring, light tap and heavy strike."""
from pathlib import Path
from struct import pack
import sys
import wave


NAME = "icejaw_HallowedPath_Gong"
# Only the activation ring gets the original 5 dB boost.
EVENTS = ((NAME, 5.0), (NAME + "_Light", 0.0), (NAME + "_Heavy", 0.0))


def short_id(name):
    # Wwise uses case-insensitive FNV-1 for named objects.
    value = 2166136261
    for byte in name.lower().encode("ascii"):
        value = (value * 16777619 & 0xffffffff) ^ byte
    return value


def chunk(tag, data):
    return tag + pack("<I", len(data)) + data


def read_wem(path):
    with wave.open(path, "rb") as wav:
        if wav.getparams()[:3] != (2, 2, 48000) or not wav.getnframes():
            raise SystemExit(f"{path}: expected stereo 16-bit PCM at 48 kHz")
        pcm = wav.readframes(wav.getnframes())
    # Wwise PCM uses the compact extensible format and stereo channel mask.
    fmt = pack("<HHIIHHHHI", 0xfffe, 2, 48000, 192000, 4, 16, 6, 16, 0x3102)
    return chunk(b"RIFF", b"WAVE" + chunk(b"fmt ", fmt) + chunk(b"data", pcm))


def bank(paths):
    bank_id = short_id(NAME)
    # Wwise 2023.1 (bank 150), RoR2 project 6894. Align media to 16 bytes.
    header = pack("<IIIIII20x", 150, bank_id, short_id("SFX"), 16, 6894, 0)
    start = len(header) + 3 * 8 + 12 * len(EVENTS)
    header += bytes(-start % 16)
    index = bytearray()
    data = bytearray()
    hierarchy = bytearray(pack("<I", 3 * len(EVENTS)))
    for (name, gain), path in zip(EVENTS, paths, strict=True):
        media, sound, action = (short_id(f"{name}_{part}") & 0x3fffffff
                                for part in ("media", "sound", "play"))
        wem = read_wem(path)
        data.extend(bytes(-len(data) % 16))
        index.extend(pack("<III", media, len(data), len(wem)))
        data.extend(wem)

        # Each event plays its own in-memory source directly on the SFX bus.
        source = pack("<IIBIIB", sound, 0x10001, 0, media, len(wem), 0)
        node = pack("<4xIIx", short_id("SFX_BUS"), 0)
        node += pack("<BBf", 1, 0, gain)
        node += pack("<8xB8x", 1)
        play = pack("<IHI3xBI4x", action, 0x0403, sound, 4, bank_id)
        event = pack("<IBI", short_id("Play_" + name), 1, action)
        hierarchy.extend(chunk(b"\x02", source + node) + chunk(b"\x03", play) + chunk(b"\x04", event))
    return (chunk(b"BKHD", header) + chunk(b"DIDX", index)
            + chunk(b"DATA", data) + chunk(b"HIRC", hierarchy))


if __name__ == "__main__":
    if len(sys.argv) != 4:
        raise SystemExit("Usage: gong_bank.py Basilica.wav Light-Clink.wav Damped-Gong.wav")
    target = Path(__file__).resolve().parents[1] / "src/HallowedPath/BazaarGong.bnk"
    target.write_bytes(bank(sys.argv[1:]))
