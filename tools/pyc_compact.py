"""Компактный дизассемблер: инструкции сгруппированы по строкам исходника. python tools/pyc_compact.py file.pyc > out.txt"""
import sys, marshal, dis, types

SKIP = {'RESUME', 'CACHE', 'NOP', 'NOT_TAKEN', 'EXTENDED_ARG', 'COPY_FREE_VARS', 'MAKE_CELL'}


def arg(i):
    if i.opname in ('LOAD_CONST', 'LOAD_SMALL_INT') and isinstance(i.argval, types.CodeType):
        return f'<code {i.argval.co_name}>'
    if i.opname.startswith(('JUMP', 'POP_JUMP', 'FOR_ITER', 'SEND')) or i.opname == 'END_ASYNC_FOR':
        return f'->{i.argval}'
    if i.arg is None:
        return ''
    r = i.argrepr or repr(i.argval)
    return r if len(r) < 200 else r[:200] + '…'


def dump(code, out, ind=''):
    out.write(f'{ind}=== {code.co_qualname} args={code.co_varnames[:code.co_argcount + code.co_kwonlyargcount]} '
              f'flags={code.co_flags:#x} line={code.co_firstlineno}\n')
    cur, buf = None, []
    labels = {i.argval for i in dis.get_instructions(code) if i.opname.startswith(('JUMP', 'POP_JUMP', 'FOR_ITER'))}
    for i in dis.get_instructions(code):
        if i.opname in SKIP:
            continue
        ln = i.positions.lineno if i.positions else None
        if ln != cur and buf:
            out.write(f'{ind}{cur}: ' + ' | '.join(buf) + '\n')
            buf = []
        cur = ln
        lab = f'@{i.offset} ' if i.offset in labels else ''
        a = arg(i)
        buf.append(f'{lab}{i.opname}{" " + a if a else ""}')
    if buf:
        out.write(f'{ind}{cur}: ' + ' | '.join(buf) + '\n')
    if code.co_exceptiontable:
        out.write(f'{ind}  exc: ' + ', '.join(f'{e.start}-{e.end}->{e.target}' for e in dis._parse_exception_table(code)) + '\n')
    for c in code.co_consts:
        if isinstance(c, types.CodeType):
            dump(c, out, ind + '  ')


code = marshal.loads(open(sys.argv[1], 'rb').read()[16:])
with open(sys.argv[2], 'w', encoding='utf-8') as fo:
    dump(code, fo)
