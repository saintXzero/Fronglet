"""Entry-point regressions. Write ONLY in a new temporary, standalone icon kit."""
import hashlib
from pathlib import Path
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest
import zlib

ROOT = Path(__file__).resolve().parents[3]
KIT = Path('tools/pixel-icon-kit/bake.py')
ART = Path('assets/gui/icons')
CS = ART/'FieldNoteGlyphs.cs'
ATLAS = ART/'field-notes-atlas.png'
SIG = b'\x89PNG\r\n\x1a\n'


def chunk(name, value=b''):
    return struct.pack('>I', len(value)) + name + value + struct.pack('>I', zlib.crc32(name+value))


def parse_writer_output(png):
    # Independent fixture reader restricted to trusting the baker's own output.
    assert png.startswith(SIG)
    pos, parts = len(SIG), []
    while pos < len(png):
        size, name = struct.unpack_from('>I4s', png, pos)
        parts.append((name, png[pos+8:pos+8+size]))
        pos += size+12
    return parts


def wrap(header, data_parts):
    return SIG+chunk(b'IHDR', header)+b''.join(chunk(b'IDAT', item) for item in data_parts)+chunk(b'IEND')


class BakePortability(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        temp = tempfile.TemporaryDirectory()
        cls.addClassCleanup(temp.cleanup)
        cls.root = Path(temp.name)
        for rel in (KIT, ART/'field-notes.pixels', ART/'aliases.tsv'):
            dst = cls.root/rel
            dst.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(ROOT/rel, dst)
        generated = subprocess.run([sys.executable, '-B', str(cls.root/KIT)], cwd=cls.root,
                                   text=True, capture_output=True, check=True)
        cls.ok = generated.stdout.strip()
        cls.png = (cls.root/ATLAS).read_bytes()
        cls.managed = (cls.root/CS).read_bytes()
        parts = parse_writer_output(cls.png)
        cls.header = parts[0][1]
        cls.width, cls.height = struct.unpack_from('>II', cls.header)
        cls.stream = b''.join(data for kind,data in parts if kind == b'IDAT')
        cls.raw = zlib.decompress(cls.stream)   # trusted own output only
        stride = 4*cls.width + 1
        assert all(cls.raw[y*stride] == 0 for y in range(cls.height))
        cls.rgba = b''.join(cls.raw[i+1:i+stride] for i in range(0,len(cls.raw),stride))
        assert cls.ok.endswith(hashlib.sha256(cls.rgba).hexdigest())

    def setUp(self):
        (self.root/ATLAS).write_bytes(self.png)
        (self.root/CS).write_bytes(self.managed)

    def verify(self, *, failure=None):
        run = subprocess.run([sys.executable, '-B', str(self.root/KIT), '--check'],
                             cwd=self.root, text=True, capture_output=True)
        if failure is None:
            self.assertEqual(run.returncode, 0, run.stderr)
            self.assertEqual(run.stdout.strip(), self.ok)
        else:
            self.assertNotEqual(run.returncode, 0)
            self.assertIn(failure, run.stderr)
            self.assertNotIn('Traceback', run.stderr)

    def test_compressor_independence_and_read_only_check(self):
        other = wrap(self.header, [zlib.compress(self.raw, 0)])
        self.assertNotEqual(other, self.png)
        for encoded in (self.png, other, wrap(self.header, [zlib.compress(self.raw, 1)])):
            (self.root/ATLAS).write_bytes(encoded)
            self.verify()
            self.assertEqual((self.root/ATLAS).read_bytes(), encoded)
            self.assertEqual((self.root/CS).read_bytes(), self.managed)

    def test_all_filters_and_multiple_consecutive_idats(self):
        # Forward-filter a second way. In particular Paeth tie-breaks left, then up.
        rgba, stride, filtered = self.rgba, 4*self.width, bytearray()
        for y in range(self.height):
            f = y % 5
            filtered.append(f)
            for x in range(stride):
                i = y*stride+x
                a = rgba[i-4] if x >= 4 else 0
                b = rgba[i-stride] if y else 0
                c = rgba[i-stride-4] if x >= 4 and y else 0
                p = a+b-c
                paeth = min((a,b,c), key=lambda v: abs(p-v))
                prediction = (0,a,b,(a+b)//2,paeth)[f]
                filtered.append((rgba[i]-prediction) % 256)
        compressed = zlib.compress(filtered, 1)
        encoded = wrap(self.header, [b'', compressed[:5], compressed[5:-2], compressed[-2:]])
        (self.root/ATLAS).write_bytes(encoded)
        self.verify()
        # A nonzero change in one filtered byte must not pass even with correct CRCs.
        filtered[4*(stride+1)+7] ^= 1
        (self.root/ATLAS).write_bytes(wrap(self.header, [zlib.compress(filtered)]))
        self.verify(failure='RGBA pixel drift')

    def test_one_pixel_change_with_valid_idat_and_crc(self):
        altered = bytearray(self.raw)
        altered[1] ^= 1    # includes RGB under transparency, not just visible alpha
        (self.root/ATLAS).write_bytes(wrap(self.header, [zlib.compress(altered)]))
        self.verify(failure='RGBA pixel drift')

    def test_managed_source_still_requires_exact_bytes(self):
        for changed in (self.managed + b' ', self.managed.replace(b'\n', b'\r\n', 1)):
            with self.subTest(suffix=len(changed)):
                (self.root/CS).write_bytes(changed)
                self.verify(failure='managed source differs byte-for-byte')

    def test_missing_export_fails(self):
        (self.root/ATLAS).unlink()
        self.verify(failure='field-notes-atlas.png')

    def test_expected_dimensions_and_format(self):
        for header in (struct.pack('>II', self.width-1, self.height)+self.header[8:],
                       self.header[:8]+bytes((8, 2, 0, 0, 0)),
                       self.header[:-1]+b'\1'):
            (self.root/ATLAS).write_bytes(wrap(header, [self.stream]))
            self.verify(failure='wrong PNG header')

    def test_crc_and_chunk_structure(self):
        # CRC-correct files must also have the proper order, length and final IEND.
        ihdr = chunk(b'IHDR', self.header)
        idat = chunk(b'IDAT', self.stream)
        iend = chunk(b'IEND')
        changed_crc = idat[:-1] + bytes([idat[-1]^1])
        for name, encoded, message in (
            ('signature', self.png[1:], 'signature'),
            ('IDAT checksum', SIG+ihdr+changed_crc+iend, 'CRC'),
            ('header repeated', SIG+ihdr+ihdr+idat+iend, 'unexpected chunk'),
            ('header not first', SIG+idat+ihdr+iend, 'wrong PNG header'),
            ('no data', SIG+ihdr+iend, 'invalid PNG end'),
            ('missing end', SIG+ihdr+idat, 'missing IEND'),
            ('truncated end', self.png[:-1], 'truncated PNG'),
            ('end not empty', SIG+ihdr+idat+chunk(b'IEND',b'x'), 'invalid PNG end'),
            ('after end', self.png+b'x', 'trailing bytes')):
            with self.subTest(name):
                (self.root/ATLAS).write_bytes(encoded)
                self.verify(failure=message)

    def test_idat_limits_and_exact_end_of_stream(self):
        for name, data, message in (
            ('unknown filter', zlib.compress(b'\5'+self.raw[1:]), 'unknown scanline filter'),
            ('short output', zlib.compress(self.raw[:-1]), 'wrong IDAT size'),
            ('extra output', zlib.compress(self.raw+b'x'), 'wrong IDAT size'),
            ('lost trailer', self.stream[:-1], 'truncated stream'),
            ('non-stream', b'not a compressed atlas', 'invalid IDAT stream'),
            ('extra stream', self.stream + zlib.compress(b'x'), 'trailing stream data')):
            with self.subTest(name):
                (self.root/ATLAS).write_bytes(wrap(self.header, [data]))
                self.verify(failure=message)

    def test_file_size_and_chunk_count_limits(self):
        for encoded, message in ((self.png + bytes(len(self.raw)+65536), 'encoded size limit'),
                                 (wrap(self.header, [b'']*512+[self.stream]), 'too many PNG chunks')):
            (self.root/ATLAS).write_bytes(encoded)
            self.verify(failure=message)


if __name__ == '__main__':
    unittest.main()
