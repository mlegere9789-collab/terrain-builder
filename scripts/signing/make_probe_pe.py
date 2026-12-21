#!/usr/bin/env python3
"""Writes a tiny, valid, harmless PE32+ file (a DLL with one empty code section) to the path given on the command line.

It is the throwaway file that `scripts/sign_binaries.sh --check` signs to find out, BEFORE the long build, whether the signing command works.
It contains no code that does anything (the section holds one `ret` instruction) and is never shipped.

usage: python3 -I make_probe_pe.py <path>
"""
import struct, sys

FILE_ALIGN, SECT_ALIGN = 0x200, 0x1000


def build() -> bytes:
    e_lfanew = 0x80
    dos = bytearray(e_lfanew)
    dos[0:2] = b"MZ"
    struct.pack_into("<I", dos, 0x3C, e_lfanew)
    stub = b"This program cannot be run in DOS mode.\r\r\n$"
    dos[0x40:0x40 + len(stub)] = stub
    pe_sig = b"PE\0\0"
    # COFF header: x64, 1 section, DLL | executable image | large address aware
    coff = struct.pack("<HHIIIHH", 0x8664, 1, 0, 0, 0, 0xF0, 0x2022)
    size_of_headers = FILE_ALIGN
    code = b"\xC3" + b"\x00" * 15           # ret
    raw_size = FILE_ALIGN
    opt = struct.pack(
        "<HBBIIIIIQIIHHHHHHIIIIHHQQQQII",
        0x20B, 14, 0,                      # PE32+, linker version
        raw_size, 0, 0,                    # size of code / initialised / uninitialised data
        SECT_ALIGN, SECT_ALIGN,            # entry point RVA, base of code
        0x180000000,                       # image base
        SECT_ALIGN, FILE_ALIGN,
        6, 0, 0, 0, 6, 0,                  # OS / image / subsystem versions
        0,                                 # win32 version
        SECT_ALIGN * 2,                    # size of image
        size_of_headers,
        0,                                 # checksum (signing tools recompute it)
        3, 0x8160,                         # subsystem console, DLL characteristics (dynamic base, NX, terminal server aware)
        0x100000, 0x1000, 0x100000, 0x1000,
        0, 16,                             # loader flags, number of data directories
    )
    dirs = b"\x00" * (16 * 8)
    section = struct.pack("<8sIIIIIIHHI", b".text", len(code), SECT_ALIGN, raw_size, FILE_ALIGN, 0, 0, 0, 0, 0x60000020)
    headers = bytes(dos) + pe_sig + coff + opt + dirs + section
    assert len(headers) <= size_of_headers
    headers += b"\x00" * (size_of_headers - len(headers))
    body = code + b"\x00" * (raw_size - len(code))
    return headers + body


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    with open(sys.argv[1], "wb") as f:
        f.write(build())
