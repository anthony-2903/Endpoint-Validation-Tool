"""Convert the existing APPTA PNG to a multi-size Windows ICO (Pillow needed only here)."""
from pathlib import Path
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
SOURCE = PROJECT.parents[1] / 'shared' / 'branding' / 'icon-Appta.png'
TARGET = PROJECT / 'resources' / 'APPTA.ico'
SIZES = [(size, size) for size in (16, 20, 24, 32, 40, 48, 64, 128, 256)]

with Image.open(SOURCE) as original:
    logo = original.convert('RGBA')
    side = max(logo.size)
    square = Image.new('RGBA', (side, side), (0, 0, 0, 0))
    square.alpha_composite(logo, ((side - logo.width) // 2, (side - logo.height) // 2))
    icon = square.resize((256, 256), Image.Resampling.LANCZOS)
    TARGET.parent.mkdir(parents=True, exist_ok=True)
    icon.save(TARGET, format='ICO', sizes=SIZES, bitmap_format='bmp')
print('Generated:', TARGET)
