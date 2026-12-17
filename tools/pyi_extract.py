"""Распаковка PyInstaller exe (без сети). Запуск: python tools/pyi_extract.py VolumeWheel.exe out_dir
Пишет: out_dir/toc.txt, скрипты входа и свои модули (.pyc + .dis.txt). Требует ту же версию Python, что в exe."""
import sys, os, struct, zlib, marshal, dis, importlib.util

MAGIC = b'MEI\014\013\012\013\016'
STDLIB = set(sys.stdlib_module_names)
SKIP_PREFIX = ('pycaw', 'comtypes', 'pystray', 'PIL', 'win32', 'pywintypes', 'pythoncom', 'six', 'psutil',
               'PyQt', 'PySide', 'shiboken', 'setuptools', 'pkg_resources', 'packaging', 'pyi_', '_pyi',
               'pywin32', 'win32com', 'win32comext', 'Xlib', 'gi', 'AppKit', 'Foundation', 'objc', 'decorator',
               'typing_extensions', 'jaraco', 'more_itertools', 'importlib_metadata', 'zipp', 'platformdirs')


def main(exe, out):
    os.makedirs(out, exist_ok=True)
    data = open(exe, 'rb').read()
    cpos = data.rfind(MAGIC)
    magic, pkglen, tocoff, toclen, pyver, pylib = struct.unpack('!8sIIii64s', data[cpos:cpos + 88])
    tail = len(data) - cpos - 88
    ov = len(data) - (pkglen + tail)
    toc = data[ov + tocoff: ov + tocoff + toclen]
    entries, p = [], 0
    while p < len(toc):
        esz, pos, csz, usz, flag, typ = struct.unpack('!IIIIBc', toc[p:p + 18])
        name = toc[p + 18:p + esz].rstrip(b'\0').decode('utf-8', 'replace')
        entries.append((name, pos, csz, usz, flag, typ.decode()))
        p += esz
    pyc_magic = importlib.util.MAGIC_NUMBER
    lines = [f'pyver={pyver} lib={pylib.rstrip(bytes(1)).decode()} entries={len(entries)}']
    mine = []
    for name, pos, csz, usz, flag, typ in entries:
        lines.append(f'{typ} {usz:>10} {name}')
        raw = data[ov + pos: ov + pos + csz]
        if flag:
            raw = zlib.decompress(raw)
        if typ == 's' and not name.startswith('pyi'):
            mine.append((name, marshal.loads(raw)))
        if typ == 'z':
            mine += pyz(raw, lines)
    for name, code in mine:
        base = os.path.join(out, name.replace('.', '_'))
        with open(base + '.pyc', 'wb') as f:
            f.write(pyc_magic + b'\0' * 12 + marshal.dumps(code))
        with open(base + '.dis.txt', 'w', encoding='utf-8') as f:
            dis.dis(code, file=f, depth=None, show_caches=False)
    open(os.path.join(out, 'toc.txt'), 'w', encoding='utf-8').write('\n'.join(lines))
    print('own modules:', [n for n, _ in mine])


def pyz(raw, lines):
    assert raw[:4] == b'PYZ\0'
    tocpos = struct.unpack('!i', raw[8:12])[0]
    toc = marshal.loads(raw[tocpos:])
    items = toc.items() if isinstance(toc, dict) else toc
    res = []
    for name, info in items:
        top = name.split('.')[0]
        lines.append(f'  pyz {name}')
        if top in STDLIB or top.startswith(SKIP_PREFIX) or top.startswith('_'):
            continue
        typ, pos, length = info[0], info[1], info[2]
        try:
            res.append((name, marshal.loads(zlib.decompress(raw[pos:pos + length]))))
        except Exception as e:
            lines.append(f'    ! {e}')
    return res


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
