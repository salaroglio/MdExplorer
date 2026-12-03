#!/usr/bin/env bash
# Prepara l'add-on del compilatore C/C++ (Clang) da pubblicare su mdexplorer.net (grafo del codice, sprint 2026-12-03).
#
# Per ogni piattaforma produce la cartella `<out>/clang-<rid>/` con:
#   - `manifest`            il manifest JSON (stesso contratto delle grammatiche: name, version, downloadUrl, size, checksum)
#   - `clang-<rid>.zip`     libclang, libClangSharp, le intestazioni interne di Clang in `include/` e le licenze
# e si serve così: GET {GrammarApiUrl}/clang-<rid>/manifest → downloadUrl (relativo alla base).
#
# Le librerie vengono dai NuGet `libclang.runtime.<rid>` (Apache-2.0 con eccezione LLVM) e `libClangSharp.runtime.<rid>`
# (MIT), presi dalla cache di NuGet o scaricati da nuget.org. Le intestazioni interne NON sono nei NuGet: vanno prese
# dal rilascio ufficiale di LLVM DELLA STESSA VERSIONE (cartella `lib/clang/<N>/include`), altrimenti i tipi escono
# sbagliati. La versione deve essere quella di `ClangToolchain.Version`: MdExplorer rifiuta un add-on di un'altra.
#
# Uso:  scripts/codegraph/pack-clang.sh <cartella-include> [out-dir] [versione] [rid ...]
#       scripts/codegraph/pack-clang.sh ~/llvm/lib/clang/23/include out/clang 23.1.5 linux-x64 win-x64
set -euo pipefail
INCLUDE="${1:?serve la cartella lib/clang/<N>/include del rilascio di LLVM della stessa versione}"
OUT="$(realpath -m "${2:-out/clang}")"
VERSION="${3:-23.1.5}"
shift $(( $# >= 3 ? 3 : $# )) || true
RIDS=("$@"); [ ${#RIDS[@]} -eq 0 ] && RIDS=(linux-x64 win-x64)
CACHE="${NUGET_PACKAGES:-$HOME/.nuget/packages}"
for tool in zip unzip curl sha256sum; do command -v "$tool" >/dev/null || { echo "serve '$tool'" >&2; exit 1; }; done
INCLUDE="$(realpath "$INCLUDE")"
for header in stddef.h stdarg.h immintrin.h arm_neon.h; do
  [ -f "$INCLUDE/$header" ] || { echo "$INCLUDE non è una cartella completa di intestazioni di Clang: manca $header (quelle generate ci sono solo nel rilascio compilato)" >&2; exit 1; }
done

WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
# Il contenuto di un NuGet: dalla cache se c'è, altrimenti da nuget.org.
package() { # <id> → cartella con il contenuto
  local id="${1,,}" dir="$CACHE/${1,,}/$VERSION"
  if [ ! -d "$dir/runtimes" ]; then
    dir="$WORK/$id"; mkdir -p "$dir"
    curl -fsSL -m 600 -o "$WORK/$id.nupkg" "https://api.nuget.org/v3-flatcontainer/$id/$VERSION/$id.$VERSION.nupkg" \
      || { echo "NuGet $1 $VERSION non scaricabile da nuget.org" >&2; exit 1; }
    unzip -q -o "$WORK/$id.nupkg" -d "$dir"
  fi
  echo "$dir"
}

mkdir -p "$OUT"
for rid in "${RIDS[@]}"; do
  case "$rid" in win-*) clang="libclang.dll"; sharp="libClangSharp.dll";; osx-*) clang="libclang.dylib"; sharp="libClangSharp.dylib";; *) clang="libclang.so"; sharp="libClangSharp.so";; esac
  pc="$(package "libclang.runtime.$rid")"; ps="$(package "libClangSharp.runtime.$rid")"
  id="clang-$rid"; stage="$WORK/stage-$rid"; dir="$OUT/$id"; mkdir -p "$stage/include" "$dir"
  for pair in "$pc/runtimes/$rid/native/$clang" "$ps/runtimes/$rid/native/$sharp"; do
    [ -f "$pair" ] || { echo "manca $pair" >&2; exit 1; }
    cp "$pair" "$stage/"
  done
  cp -r "$INCLUDE/." "$stage/include/"
  cp "$pc/LICENSE.TXT" "$stage/LICENSE-LLVM.txt"
  cp "$ps/LICENSE.md" "$stage/LICENSE-ClangSharp.md"
  rm -f "$dir/$id.zip"
  ( cd "$stage" && zip -q -r -9 "$dir/$id.zip" . )
  size=$(stat -c %s "$dir/$id.zip"); sum=$(sha256sum "$dir/$id.zip" | cut -d' ' -f1)
  cat > "$dir/manifest" <<JSON
{
  "name": "Clang C/C++ ($rid)",
  "version": "$VERSION",
  "downloadUrl": "$id/$id.zip",
  "size": $size,
  "checksum": "$sum",
  "releaseNotes": "Compilatore C/C++ per il grafo del codice: libclang $VERSION (Apache-2.0 con eccezione LLVM), libClangSharp $VERSION (MIT), intestazioni interne di Clang $VERSION."
}
JSON
  echo "$id: $(( size / 1048576 )) MB, $(find "$stage/include" -type f | wc -l) intestazioni"
done
echo "pronto in $OUT — pubblica le cartelle sotto {GrammarApiUrl}/ (prima lo zip, poi il manifest)"
