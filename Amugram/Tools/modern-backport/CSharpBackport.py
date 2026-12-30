"""Small syntax-only adapters used by pinned-source imports targeting C# 7.3."""
import re

def scoped_using_declarations(code):
    # Preserve lexical scope/lifetime, including several declarations in one block.
    pattern = r'//[^\r\n]*|/\*.*?\*/|@"(?:[^"]|"")*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\''
    mask = re.sub(pattern, lambda match: ''.join('\n' if char == '\n' else ' ' for char in match[0]), code, flags=re.S)
    stack, owner, closes = [], {}, {}
    starts = {match.start(): match for match in re.finditer(r'\busing\s+var\s+', mask)}
    for index, char in enumerate(mask):
        if index in starts:
            if not stack: raise ValueError('Using declaration outside a lexical block')
            owner[index] = stack[-1]
        if char == '{': stack.append(index)
        elif char == '}': closes[stack.pop()] = index
    changes, endings = [], {}
    for index in starts:
        semicolon = mask.index(';', index)
        statement = code[index + len('using '):semicolon].strip()
        changes.append((index, semicolon + 1, 'using (' + statement + ')\n{'))
        end = closes[owner[index]]; endings[end] = endings.get(end, 0) + 1
    changes.extend((index, index, '}\n' * count) for index, count in endings.items())
    for start, end, value in sorted(changes, key=lambda item: item[0], reverse=True): code = code[:start] + value + code[end:]
    return code
