"""Check decoder features in native binaries, including cross-compiled/static Apple libraries."""
import pathlib
import re
import sys

for name in sys.argv[1:]:
    data = pathlib.Path(name).read_bytes()
    # Windows builds may store this string as UTF-16; Apple archives can also contain wide strings.
    features = [feature for view in (data, data.replace(b"\0", b""))
                for feature in re.findall(rb"(?: [+-][A-Z0-9]+){2,}", view)]
    compatible = [f for f in features
                  if any(codec in f.split() for codec in (b"+MPG123", b"+MINIMP3", b"+MF"))
                  and any(codec in f.split() for codec in (b"+VORBIS", b"+STBVORBIS"))]
    if not compatible:
        raise SystemExit(f"{name}: missing MP3/Vorbis support ({features!r})")
    print(f"{name}: {compatible[0].decode().strip()}")
