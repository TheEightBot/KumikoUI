"""Reads the pixels of a PNG screenshot with nothing but the standard library."""

import struct
import zlib


def colors(path, x, y, width, height):
    """The set of colors in a rectangle of an 8-bit RGB or RGBA image."""
    rows, channels = read(path)
    return {tuple(rows[j][i * channels:i * channels + 3]) for j in range(int(y), int(y + height)) for i in range(int(x), int(x + width))}


def read(path):
    with open(path, "rb") as file:
        data = file.read()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError(f"{path} is not a PNG image")
    position, packed, header = 8, b"", None
    while position < len(data):
        size, kind = struct.unpack(">I4s", data[position:position + 8])
        if kind == b"IHDR":
            header = struct.unpack(">IIBBBBB", data[position + 8:position + 21])
        elif kind == b"IDAT":
            packed += data[position + 8:position + 8 + size]
        position += size + 12
    width, height, depth, color, _, _, interlaced = header
    if depth != 8 or color not in (2, 6) or interlaced:
        raise ValueError(f"{path}: a PNG of an unexpected kind, {header}")
    channels = 4 if color == 6 else 3
    raw, stride = zlib.decompress(packed), width * channels
    rows, before = [], bytearray(stride)
    for j in range(height):
        kind = raw[j * (stride + 1)]
        row = bytearray(raw[j * (stride + 1) + 1:(j + 1) * (stride + 1)])
        unfilter(kind, row, before, channels)
        rows.append(row)
        before = row
    return rows, channels


def unfilter(kind, row, before, step):
    if kind == 1:
        for i in range(step, len(row)):
            row[i] = (row[i] + row[i - step]) & 255
    elif kind == 2:
        for i in range(len(row)):
            row[i] = (row[i] + before[i]) & 255
    elif kind == 3:
        for i in range(len(row)):
            row[i] = (row[i] + ((row[i - step] if i >= step else 0) + before[i]) // 2) & 255
    elif kind == 4:
        for i in range(len(row)):
            a, b, c = row[i - step] if i >= step else 0, before[i], before[i - step] if i >= step else 0
            p = a + b - c
            pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
            row[i] = (row[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
