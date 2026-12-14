"""Generate a version-specific field profile from the supplied server header.

Requires pycparser and g++. The compiler checks every generated field offset.
Input files are read-only. Runtime uses the generated cfg, not this tool.
"""
import argparse
import hashlib
import json
import re
import subprocess
import tempfile
from pathlib import Path
from pycparser import c_ast, c_parser


def schema(header):
    text = re.sub(r'/\*.*?\*/|//[^\n]*', '', header, flags=re.S)
    constants = text[text.index('enum'):text.index('enum SERVICE_TYPE')]
    text = text[text.index('struct EQUIPMENT_ADDON'):]
    text = re.sub(r'^\s*#.*', '', text, flags=re.M)
    for pattern in [r'inline\s+int\s+MonsterLife\b', r'struct\s+talk_proc\b']:
        match = re.search(pattern, text)
        if match:
            pos = text.index('{', match.start()) + 1
            depth = 1
            while depth:
                depth += (text[pos] == '{') - (text[pos] == '}')
                pos += 1
            if text[pos:pos + 1] == ';':
                pos += 1
            text = text[:match.start()] + text[pos:]
    bases = dict(re.findall(r'struct\s+(\w+)\s*:\s*(?:public\s+)?(\w+)\s*\{', text))
    text = re.sub(r'struct\s+(\w+)\s*:\s*(?:public\s+)?(\w+)\s*\{',
                  r'struct \1 { struct \2 inherited_base;', text)
    text = re.sub(r'\}\s*__attribute__\(\(__packed__\)\)\s*(\w+)', r'} packed_\1', text)
    structs = dict.fromkeys(re.findall(r'\bstruct\s+(\w+)\s*\{', text))
    enums = dict.fromkeys(re.findall(r'\benum\s+(\w+)\s*\{', text))
    prefix = 'typedef unsigned short namechar; typedef unsigned long long UINT64; typedef long long INT64; typedef int bool;\n'
    prefix += ''.join('typedef struct %s %s;\n' % (n, n) for n in structs)
    prefix += ''.join('typedef int %s;\n' % n for n in enums)
    ast = c_parser.CParser().parse(prefix + constants + text)
    types, values = {}, {'NUM_WEAPON_TYPE': 18}

    def evaluate(node):
        if isinstance(node, c_ast.Constant):
            return int(re.sub(r'[uUlL]+$', '', node.value), 0)
        if isinstance(node, c_ast.ID):
            return values[node.name]
        if isinstance(node, c_ast.UnaryOp):
            return -evaluate(node.expr) if node.op == '-' else evaluate(node.expr)
        if isinstance(node, c_ast.BinaryOp):
            a, b = evaluate(node.left), evaluate(node.right)
            return {'+': lambda: a+b, '-': lambda: a-b, '*': lambda: a*b,
                    '/': lambda: a//b, '<<': lambda: a << b, '|': lambda: a | b}[node.op]()
        raise ValueError(type(node).__name__)

    for decl in ast.ext:
        if isinstance(decl, c_ast.Decl) and isinstance(decl.type, c_ast.Struct):
            types[decl.type.name] = decl.type
        if isinstance(decl, c_ast.Decl) and isinstance(decl.type, c_ast.Enum):
            value = -1
            for item in decl.type.values.enumerators:
                value = evaluate(item.value) if item.value else value + 1
                values[item.name] = value

    primitive = {'int': (4, 'int32'), 'unsigned int': (4, 'int32'),
                 'float': (4, 'float'), 'double': (8, 'double'),
                 'short': (2, 'int16'), 'unsigned short': (2, 'int16'),
                 'short int': (2, 'int16'), 'unsigned short int': (2, 'int16'),
                 'char': (1, 'byte:1'), 'unsigned char': (1, 'byte:1'),
                 'namechar': (2, 'int16'), 'bool': (1, 'byte:1'),
                 'UINT64': (8, 'int64'), 'INT64': (8, 'int64'),
                 'long long': (8, 'int64'), 'long long int': (8, 'int64'),
                 'unsigned long long': (8, 'int64')}

    def layout(node, scope, path='', packed=False):
        if isinstance(node, c_ast.TypeDecl):
            return layout(node.type, scope, path, packed)
        if isinstance(node, c_ast.IdentifierType):
            name = ' '.join(node.names)
            if name in primitive:
                size, field_type = primitive[name]
                return size, min(size, 4), [(0, path, field_type)]
            if name in enums:
                return 4, 4, [(0, path, 'int32')]
            return layout(scope[name], scope, path, packed)
        if isinstance(node, c_ast.ArrayDecl):
            count = evaluate(node.dim)
            size, align, fields = layout(node.type, scope, path, packed)
            leaf = node.type.type if isinstance(node.type, c_ast.TypeDecl) else None
            if isinstance(leaf, c_ast.IdentifierType):
                kind = ' '.join(leaf.names)
                if kind == 'namechar':
                    return size*count, align, [(0, path, 'wstring:%d' % (size*count))]
                if kind in ('char', 'unsigned char'):
                    binary = path.split('.')[-1] == 'raw' or path.split('.')[-1].startswith('new')
                    return count, 1, [(0, path, ('byte:' if binary else 'string:') + str(count))]
            return size*count, align, [(i*size+off, p.replace(path, path+'[%d]' % i, 1), t)
                                       for i in range(count) for off, p, t in fields]
        if isinstance(node, c_ast.Enum):
            return 4, 4, [(0, path, 'int32')]
        if isinstance(node, c_ast.Union):
            choices = [layout(decl.type, scope, ((path + '.') if path else '') + decl.name if decl.name else path)
                       for decl in node.decls]
            size, align, fields = max(choices, key=lambda item: item[0])
            return size, max(item[1] for item in choices), fields
        if isinstance(node, c_ast.Struct):
            if node.decls is None:
                return layout(scope[node.name], scope, path, packed)
            local = dict(scope)
            for decl in node.decls:
                if isinstance(decl.type, c_ast.Struct) and decl.type.name:
                    local[decl.type.name] = decl.type
            offset, max_align, fields = 0, 1, []
            for decl in node.decls:
                if decl.name is None and not (isinstance(decl.type, (c_ast.Struct, c_ast.Union)) and decl.type.name is None):
                    continue
                is_packed = (decl.name or '').startswith('packed_')
                name = (decl.name or '').removeprefix('packed_')
                field_path = (path + '.' if path else '') + name if name else path
                if name == 'inherited_base':
                    field_path = path
                size, align, child = layout(decl.type, local, field_path, is_packed)
                if packed or is_packed:
                    align = 1
                offset = (offset + align - 1)//align*align
                fields += [(offset + off, p, t) for off, p, t in child]
                offset += size
                max_align = max(max_align, align)
            return (offset + max_align-1)//max_align*max_align, max_align, fields
        raise ValueError('Unsupported declaration: ' + str(node))
    return types, lambda name: layout(types[name], types), bases


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--header', type=Path, required=True)
    parser.add_argument('--inventory', type=Path, default=Path('investigacao/elements-lists.json'))
    parser.add_argument('--output', type=Path, default=Path('sELedit/configs/PW_1.8.9_v604.cfg'))
    args = parser.parse_args()
    header = args.header.read_text(errors='replace')
    types, get_layout, bases = schema(header)
    lists = json.loads(args.inventory.read_text())
    lines = [str(len(lists)+1), str(len(lists)), '']
    report, checks = [], []
    manager = (args.header.parent / 'elementdataman.h').read_text(errors='replace')
    array_types = dict((array, name) for name, array in re.findall(r'array\s*<\s*(\w+)\s*>\s*(\w+)\s*;', manager))
    for row in lists:
        name = array_types[row['candidate_name']]
        expected, _, fields = get_layout(name)
        checks.append('static_assert(sizeof(%s)==%d,"size %s");' % (name, expected, name))
        # Check all generated offsets against the C++ compiler, including nested arrays.
        for offset, path, _ in fields:
            checks.append('static_assert(__builtin_offsetof(%s,%s)==%d,"offset %s.%s");' % (name, path, offset, name, path))
        actual = row['record_size'] or expected
        matched = expected == actual
        if not matched:
            prefix = [(0, 'id', 'int32')]
            # Preserve the stable identification prefix; do not transplant shifted fields.
            for f, field in enumerate(fields):
                if field[1] == 'name' and field[2] == 'wstring:64' and field[0] + 64 <= actual:
                    prefix = fields[:f + 1]
                    break
            end = prefix[-1][0] + (64 if prefix[-1][1] == 'name' else 4)
            fields = prefix + [(end, 'unmapped_data', 'byte:%d' % (actual-end))]
        previous = 0
        expanded = []
        for offset, path, kind in fields:
            if offset > previous:
                expanded.append(('padding_%d' % previous, 'byte:%d' % (offset-previous)))
            clean = re.sub(r'\[(\d+)\]', r'_\1', path).replace('.', '_')
            clean = {'id': 'ID', 'name': 'Name'}.get(clean, clean)
            expanded.append((clean, kind))
            previous = offset + (int(kind.split(':')[1]) if ':' in kind else {'int16':2,'int32':4,'int64':8,'float':4,'double':8}[kind])
        if previous < actual:
            expanded.append(('padding_%d' % previous, 'byte:%d' % (actual-previous)))
        assert previous <= actual, (name, previous, actual)
        lines.extend(['%03d - %s' % (row['index']+1, name), '0',
                      ';'.join(n for n,t in expanded), ';'.join(t for n,t in expanded), ''])
        report.append(dict(index=row['index'], name=name, source_size=expected, data_size=actual,
                           source_layout_matches=matched, fields=len(expanded), count=row['count']))
    lines += ['%03d - NPC_DIALOGS' % (len(lists)+1), '0', 'Dialogs', 'byte:AUTO']
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text('\n'.join(lines)+'\n', encoding='utf-8')
    with tempfile.TemporaryDirectory(prefix='seledit-layout-') as scratch:
        check_file = Path(scratch) / 'check.cpp'
        check_file.write_text('#include "%s"\n%s\nint main(){}\n' % (args.header.resolve().as_posix(), '\n'.join(checks)))
        result = subprocess.run(['g++', '-std=c++11', '-fsyntax-only', str(check_file)], capture_output=True, text=True)
        if result.returncode:
            raise ValueError('C++ layout verification failed:\n' + result.stderr[:12000])
    Path('investigacao/elements-profile.json').write_text(json.dumps(dict(
        header_sha256=hashlib.sha256(args.header.read_bytes()).hexdigest(),
        manager_sha256=hashlib.sha256((args.header.parent / 'elementdataman.h').read_bytes()).hexdigest(),
        compiler_verified_assertions=len(checks),
        profile_sha256=hashlib.sha256(args.output.read_bytes()).hexdigest(), lists=report), indent=2))
    print('Lists:', len(lists), 'matched layouts:', sum(r['source_layout_matches'] for r in report))
    print('Unmapped:', [(r['index'],r['name'],r['source_size'],r['data_size']) for r in report if not r['source_layout_matches']])


if __name__ == '__main__':
    main()
