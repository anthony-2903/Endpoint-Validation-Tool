"""Generate generic neural voice clips once; the scanner never calls the service.

Developer-only requirements: edge-tts and imageio-ffmpeg. Pass --tools-directory
when these packages are installed in an isolated folder rather than globally.
"""
import argparse
import array
import asyncio
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import wave

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument('--tools-directory', type=Path)
parser.add_argument('--voice', default='es-PE-CamilaNeural')
parser.add_argument('--sample', action='store_true')
parser.add_argument('--normalize-only', action='store_true', help='Trim silence and update hashes without calling the speech service')
args = parser.parse_args()
if args.tools_directory:
    sys.path.insert(0, str(args.tools_directory.resolve()))
import edge_tts
import imageio_ffmpeg

# Include Windows' trusted corporate CAs while retaining certificate validation.
edge_tts.communicate._SSL_CTX.load_default_certs()

phrases = {
    'intro': 'La revisión del equipo ha terminado.',
    'failures': 'Se encontraron fallas en estos controles.',
    'warnings': 'Hay advertencias en los siguientes controles.',
    'unevaluated': 'No fue posible evaluar estos controles.',
    'ready': 'El equipo está apto para entrega.',
    'not_ready': 'El equipo no está apto para entrega.',
    'incomplete': 'No se pudo completar el escaneo. El equipo no está apto para entrega. Revise el resultado en pantalla.',
    'control_admins': 'Administradores locales.',
    'control_bitlocker': 'BitLocker.',
    'control_agents': 'Agentes de seguridad.',
    'control_software': 'Software base.',
    'control_windows': 'Windows y parches de seguridad.',
    'control_updates': 'Actualizaciones de Windows.',
    'control_wifi': 'Wifi corporativa.',
}
for total in range(1, 8):
    for complete in range(total + 1):
        ending = 'control está completo.' if total == 1 else 'controles están completos.'
        phrases[f'count_{complete}_{total}'] = f'{complete} de {total} {ending}'
if args.sample:
    phrases = {'intro': phrases['intro']}


def normalize_wave(path):
    with wave.open(str(path), 'rb') as audio:
        params = audio.getparams()
        samples = array.array('h', audio.readframes(audio.getnframes()))
    first = next(i for i, value in enumerate(samples) if abs(value) > 80)
    last = len(samples) - 1 - next(i for i, value in enumerate(reversed(samples)) if abs(value) > 80)
    start = max(0, first - int(params.framerate * 0.07))
    end = min(len(samples), last + 1 + int(params.framerate * 0.16))
    with wave.open(str(path), 'wb') as audio:
        audio.setparams(params)
        audio.writeframes(samples[start:end].tobytes())


async def main():
    destination = Path(tempfile.mkdtemp(prefix='EndpointNeuralSample_')) if args.sample else ROOT / 'Audio' / 'Camila'
    destination.mkdir(parents=True, exist_ok=True)
    semaphore = asyncio.Semaphore(2)
    finished = 0
    with tempfile.TemporaryDirectory(prefix='EndpointNeuralAudio_') as temporary:
        temporary = Path(temporary)

        async def generate(key, text):
            nonlocal finished
            target = destination / (key + '.wav')
            async with semaphore:
                for attempt in range(3):
                    try:
                        media = temporary / (key + '.mp3')
                        await edge_tts.Communicate(text, args.voice, rate='-4%').save(str(media))
                        subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(), '-hide_banner', '-loglevel', 'error',
                                        '-y', '-i', str(media), '-ar', '24000', '-ac', '1', '-c:a', 'pcm_s16le',
                                        str(target)], check=True, capture_output=True)
                        with wave.open(str(target), 'rb') as audio:
                            assert (audio.getnchannels(), audio.getsampwidth(), audio.getframerate()) == (1, 2, 24000)
                            assert audio.getnframes() > 1000
                        normalize_wave(target)
                        finished += 1
                        print(f'{finished}/{len(phrases)} generated: {key}', flush=True)
                        return
                    except Exception:
                        if attempt == 2:
                            raise
                        await asyncio.sleep(2 * (attempt + 1))

        if args.normalize_only:
            for key in phrases:
                normalize_wave(destination / (key + '.wav'))
        else:
            await asyncio.gather(*(generate(key, text) for key, text in phrases.items()))
    manifest = {'voice': args.voice, 'provider': 'Microsoft Edge neural speech via edge-tts',
                'rate': '-4%', 'format': {'sample_rate': 24000, 'channels': 1, 'sample_width': 2},
                'clips': {key: {'text': text, 'sha256': hashlib.sha256((destination / (key + '.wav')).read_bytes()).hexdigest()}
                          for key, text in phrases.items()}}
    (destination / 'manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print('Voice assets ready:', destination, flush=True)


if __name__ == '__main__':
    asyncio.run(main())
