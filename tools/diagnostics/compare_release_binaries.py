"""Inspect Git release blobs in memory; never restore or execute a binary."""
import hashlib
import json
from pathlib import Path
import struct
import subprocess

ROOT = Path(__file__).resolve().parents[2]


def inspect(ref, name):
    data = subprocess.check_output(['git', 'show', ref + ':' + name], cwd=ROOT)
    if data[:2] != b'MZ':
        raise ValueError('Missing DOS header')
    pe = struct.unpack_from('<I', data, 60)[0]
    if data[pe:pe + 4] != b'PE\0\0':
        raise ValueError('Missing PE header')
    machine, count, timestamp = struct.unpack_from('<HHI', data, pe + 4)
    optional_size = struct.unpack_from('<H', data, pe + 20)[0]
    optional = pe + 24
    magic = struct.unpack_from('<H', data, optional)[0]
    if magic not in (0x10b, 0x20b):
        raise ValueError('Unsupported optional header')
    directories = optional + (96 if magic == 0x10b else 112)
    certificate_offset, certificate_size = struct.unpack_from('<II', data, directories + 32)
    sections = []
    for index in range(count):
        pos = optional + optional_size + index * 40
        size, offset = struct.unpack_from('<II', data, pos + 16)
        sections.append({'name': data[pos:pos + 8].rstrip(b'\0').decode('ascii'),
                         'bytes': size, 'sha256': hashlib.sha256(data[offset:offset + size]).hexdigest()})
    return {'ref': ref, 'path': name, 'bytes': len(data),
            'sha256': hashlib.sha256(data).hexdigest(), 'machine': hex(machine),
            'pe_timestamp': timestamp, 'certificate_table_bytes': certificate_size,
            'certificate_table_offset': certificate_offset, 'sections': sections}


if __name__ == '__main__':
    print(json.dumps([inspect('362811c379c237f04e89f75240a0b4fa4f198a80', 'EndpointReadinessScanner.exe'),
                      inspect('1b4d39e', 'APPTA.exe')], indent=2))
