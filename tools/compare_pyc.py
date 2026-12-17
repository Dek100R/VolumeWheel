"""Сверка байткода исходника с оригиналом из exe (без номеров строк). python tools/compare_pyc.py orig.pyc source.py"""
import sys, marshal, dis, types

SKIP = {'RESUME', 'CACHE', 'NOP', 'NOT_TAKEN', 'EXTENDED_ARG'}


def norm(i):
    v = i.argval
    if isinstance(v, types.CodeType):
        v = '<code ' + v.co_name + '>'
    elif isinstance(v, tuple):
        v = tuple('<code>' if isinstance(x, types.CodeType) else x for x in v)
    if i.opname.startswith(('JUMP', 'POP_JUMP', 'FOR_ITER', 'SEND')):
        v = 'J'
    return (i.opname, repr(v))


def walk(code, out):
    out[code.co_qualname] = ([norm(i) for i in dis.get_instructions(code) if i.opname not in SKIP],
                             code.co_varnames, code.co_freevars, code.co_cellvars)
    for c in code.co_consts:
        if isinstance(c, types.CodeType):
            walk(c, out)


a, b = {}, {}
walk(marshal.loads(open(sys.argv[1], 'rb').read()[16:]), a)
src = open(sys.argv[2], encoding='utf-8').read()
walk(compile(src, 'volume_wheel.py', 'exec'), b)
bad = 0
for name in sorted(set(a) | set(b)):
    if name not in a or name not in b:
        print('MISSING', name, 'orig' if name in a else 'src'); bad += 1; continue
    ia, ib = a[name], b[name]
    if ia[1:] != ib[1:]:
        print('VARS', name, ia[1:], ib[1:]); bad += 1
    if ia[0] != ib[0]:
        bad += 1
        for k, (x, y) in enumerate(zip(ia[0], ib[0])):
            if x != y:
                print('DIFF', name, k, x, '!=', y); break
        else:
            print('LEN', name, len(ia[0]), len(ib[0]))
print('code objects:', len(a), 'mismatched:', bad)
