from pathlib import Path
import struct
import io
import math
import wave
import sys
from PIL import Image, ImageDraw

root = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parent.parent / 'artifacts' / 'media-fixtures'
root.mkdir(parents=True, exist_ok=True)
w, h, fps, count = 320, 180, 12, 96

def chunk(kind, data):
    return kind + struct.pack('<I', len(data)) + data + (b'\0' if len(data) % 2 else b'')

def list_chunk(kind, data):
    return chunk(b'LIST', kind + data)

def frame(i):
    im = Image.new('RGB', (w, h), (24, 30, 52))
    draw = ImageDraw.Draw(im)
    draw.rectangle((12 + i % 100, 45, 90 + i % 100, 120), fill=(254, 98, 142))
    draw.text((15, 15), f'JKplayer recovery / frame {i:03}', fill='white')
    draw.text((15, 150), 'Video decoding and seeking fixture', fill='white')
    return im

frame(0).save(root / 'recovery-image.png')
frames = []
for i in range(count):
    buf = io.BytesIO()
    frame(i).save(buf, format='JPEG', quality=85)
    frames.append(buf.getvalue())
max_frame = max(map(len, frames))
avih = struct.pack('<14I', 1_000_000 // fps, max_frame * fps, 0, 0x10, count, 0, 1, max_frame, w, h, 0, 0, 0, 0)
strh = struct.pack('<4s4sIHH8I4h', b'vids', b'MJPG', 0, 0, 0, 0, 1, fps, 0, count, max_frame, 0xffffffff, 0, 0, 0, w, h)
strf = struct.pack('<IiiHH4sIiiII', 40, w, h, 1, 24, b'MJPG', w * h * 3, 0, 0, 0, 0)
header = list_chunk(b'hdrl', chunk(b'avih', avih) + list_chunk(b'strl', chunk(b'strh', strh) + chunk(b'strf', strf)))
movie, index = bytearray(), bytearray()
for jpg in frames:
    index += struct.pack('<4sIII', b'00dc', 0x10, 4 + len(movie), len(jpg))
    movie += chunk(b'00dc', jpg)
payload = b'AVI ' + header + list_chunk(b'movi', bytes(movie)) + chunk(b'idx1', bytes(index))
(root / 'recovery-video.avi').write_bytes(b'RIFF' + struct.pack('<I', len(payload)) + payload)
with wave.open(str(root / 'recovery-audio.wav'), 'wb') as wav:
    wav.setnchannels(1)
    wav.setsampwidth(2)
    wav.setframerate(44100)
    wav.writeframes(b''.join(struct.pack('<h', int(3000 * math.sin(2 * math.pi * 440 * i / 44100))) for i in range(44100 * 4)))
print(root)
