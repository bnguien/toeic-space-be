#!/usr/bin/env python3
"""Set keys in /opt/toeicspace-main/.env without echoing values: pipe KEY=VALUE lines on stdin.

Prints each key with the last 4 characters of its value. Recreate the affected services afterwards
(`compose.sh up -d <service>`); a restart alone does not reload .env.
"""
import os, re, sys

PATH = "/opt/toeicspace-main/.env"
lines = open(PATH, encoding="utf-8").read().split("\n")
for raw in sys.stdin:
    raw = raw.strip()
    if not raw or raw.startswith("#") or "=" not in raw:
        continue
    key, value = raw.split("=", 1)
    key, value = key.strip(), value.strip()
    if not re.fullmatch(r"[A-Z0-9_]+", key):
        sys.exit(f"bad key: {key!r}")
    if any(c in value for c in " #'\"$\\"):
        value = "'" + value.replace("'", "") + "'"
    entry = f"{key}={value}"
    for i, line in enumerate(lines):
        if line.startswith(key + "="):
            lines[i] = entry
            break
    else:
        lines.append(entry)
    print(f"{key} = ...{value[-4:]}")
tmp = PATH + ".tmp"
fd = os.open(tmp, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
with os.fdopen(fd, "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
os.replace(tmp, PATH)
