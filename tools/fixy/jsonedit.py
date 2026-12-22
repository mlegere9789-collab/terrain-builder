#!/usr/bin/env python3
"""Line-preserving edits of the string tables (one "key": "value" per line, as the tables are written): set a key (replace its line or insert it after another key), delete a key.
Usage as a module: from jsonedit import Table; t = Table(path); t.set(key, value, after=None); t.delete(key); t.save()."""
import json, re


class Table:
    def __init__(self, path):
        self.path = path
        self.lines = open(path, encoding="utf-8").read().split("\n")

    def _find(self, key):
        pat = ' ' + json.dumps(key, ensure_ascii=False) + ': '
        for i, l in enumerate(self.lines):
            if l.startswith(pat):
                return i
        return -1

    def get(self, key):
        i = self._find(key)
        if i < 0:
            return None
        v = self.lines[i].split(': ', 1)[1].rstrip(',')
        return json.loads(v)

    def set(self, key, value, after=None):
        line = ' ' + json.dumps(key, ensure_ascii=False) + ': ' + json.dumps(value, ensure_ascii=False)
        i = self._find(key)
        if i >= 0:
            comma = ',' if self.lines[i].endswith(',') else ''
            self.lines[i] = line + comma
            return
        j = self._find(after) if after else -1
        if j < 0:
            # before the closing brace: the last key line gets a comma
            j = max(k for k, l in enumerate(self.lines) if l.startswith(' "'))
        if not self.lines[j].endswith(','):
            self.lines[j] += ','
            self.lines.insert(j + 1, line)
        else:
            self.lines.insert(j + 1, line + ',')
        # the last key line must not carry a comma
        last = max(k for k, l in enumerate(self.lines) if l.startswith(' "'))
        if self.lines[last].endswith(','):
            self.lines[last] = self.lines[last][:-1]

    def delete(self, key):
        i = self._find(key)
        if i >= 0:
            del self.lines[i]
            last = max(k for k, l in enumerate(self.lines) if l.startswith(' "'))
            if self.lines[last].endswith(','):
                self.lines[last] = self.lines[last][:-1]

    def save(self):
        text = "\n".join(self.lines)
        json.loads(text)
        open(self.path, "w", encoding="utf-8", newline="").write(text)
