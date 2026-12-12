#!/bin/sh
# usage: build-interop.sh <SQLite.Interop/src/generic dir> <interop-aliases.h> <output file>
set -eu
GEN="$1"; ALIASES="$2"; OUT="$3"
# One translation unit: the sources, then the aliases of the renamed entry points (an alias needs its target in the same unit).
printf '#include "interop.c"\n#include "%s"\n' "$ALIASES" > "$GEN/interop_renamed.c"
gcc -O2 -fPIC -shared -Wno-attribute-alias -o "$OUT" "$GEN/interop_renamed.c" -I"$GEN" -I"$GEN/../core" \
    -DSQLITE_THREADSAFE=1 -DSQLITE_USE_URI=1 -DSQLITE_ENABLE_COLUMN_METADATA=1 -DSQLITE_ENABLE_STAT4=1 \
    -DSQLITE_ENABLE_FTS3=1 -DSQLITE_ENABLE_LOAD_EXTENSION=1 -DSQLITE_ENABLE_RTREE=1 -DSQLITE_SOUNDEX=1 \
    -DSQLITE_ENABLE_MEMORY_MANAGEMENT=1 -DSQLITE_ENABLE_API_ARMOR=1 -DSQLITE_ENABLE_DBSTAT_VTAB=1 \
    -DSQLITE_ENABLE_STMTVTAB=1 -DSQLITE_ENABLE_UPDATE_DELETE_LIMIT=1 -DINTEROP_TEST_EXTENSION=1 \
    -DINTEROP_EXTENSION_FUNCTIONS=1 -DINTEROP_VIRTUAL_TABLE=1 -DINTEROP_COMPRESS_EXTENSION=1 \
    -DINTEROP_ZIPFILE_EXTENSION=1 -DINTEROP_FTS5_EXTENSION=1 -DINTEROP_PERCENTILE_EXTENSION=1 \
    -DINTEROP_TOTYPE_EXTENSION=1 -DINTEROP_REGEXP_EXTENSION=1 -DINTEROP_JSON1_EXTENSION=1 \
    -DINTEROP_SHA1_EXTENSION=1 -DINTEROP_SHA3_EXTENSION=1 -DINTEROP_SESSION_EXTENSION=1 \
    -lm -lpthread -ldl -lz
# Every renamed entry point of the table must be exported: otherwise the Service dies at the first database it opens.
nm -D --defined-only "$OUT" | awk '{print $3}' | sort > /tmp/exported
grep -o '^void SI[0-9a-f]*' "$ALIASES" | cut -d' ' -f2 | sort > /tmp/wanted
missing=$(comm -13 /tmp/exported /tmp/wanted)
[ -z "$missing" ] || { echo "entry points not exported: $missing" >&2; exit 1; }
echo "SQLite.Interop: $(wc -l < /tmp/wanted) renamed entry points exported"
