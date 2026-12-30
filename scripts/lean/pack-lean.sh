#!/usr/bin/env bash
# Prepara l'add-on di Lean da pubblicare su mdexplorer.net: serve a MdExplorer per provare i giri possibili di un workflow.
#
# Dal rilascio ufficiale (https://github.com/leanprover/lean4/releases, Apache-2.0) tiene solo ciò che serve a eseguire un
# file che usa la libreria `Init`: il compilatore, le sue librerie dinamiche e `Init`. Produce, per ogni piattaforma,
# `<out>/lean-<rid>/manifest` e `<out>/lean-<rid>/lean-<rid>.zip`, con il contratto degli altri add-on.
# La versione deve essere quella di `LeanToolchain.Version`: MdExplorer rifiuta un add-on di un'altra.
#
# Uso:  scripts/lean/pack-lean.sh <out> <versione> <rid>=<zip del rilascio> [...]
#       scripts/lean/pack-lean.sh out/lean 4.37.1 linux-x64=lean-4.37.1-linux.zip win-x64=lean-4.37.1-windows.zip
set -euo pipefail
OUT="$(realpath -m "${1:?serve la cartella di uscita}")"; VERSION="${2:?serve la versione}"; shift 2
[ $# -gt 0 ] || { echo "serve almeno un <rid>=<zip>" >&2; exit 1; }
for tool in zip unzip sha256sum; do command -v "$tool" >/dev/null || { echo "serve '$tool'" >&2; exit 1; }; done
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT

for pair in "$@"; do
  rid="${pair%%=*}"; release="$(realpath "${pair#*=}")"; id="lean-$rid"; stage="$WORK/$rid"; dir="$OUT/$id"
  mkdir -p "$stage" "$dir"
  case "$rid" in
    win-*) program="bin/lean.exe"; keep=("*/bin/lean.exe" "*/bin/libInit_shared.dll" "*/bin/libleanshared*.dll") ;;
    *)     program="bin/lean";     keep=("*/bin/lean" "*/lib/lean/libInit_shared.*" "*/lib/lean/libleanshared*.*") ;;
  esac
  # Le altre librerie del rilascio (LLVM, Clang, Lake) servono a compilare, non a eseguire un file.
  unzip -q -o "$release" "${keep[@]}" "*/lib/lean/Init.*" "*/lib/lean/Init/*" "*/LICENSE*" -x "*.ilean" "*/lib/lean-beam/*" -d "$stage"
  root="$(find "$stage" -mindepth 1 -maxdepth 1 -type d)"
  [ -f "$root/$program" ] && [ -f "$root/lib/lean/Init.olean" ] || { echo "$release non è un rilascio di Lean per $rid" >&2; exit 1; }
  rm -f "$dir/$id.zip"
  ( cd "$root" && zip -q -r "$dir/$id.zip" . )
  size=$(stat -c %s "$dir/$id.zip"); sum=$(sha256sum "$dir/$id.zip" | cut -d' ' -f1)
  cat > "$dir/manifest" <<JSON
{
  "name": "Lean ($rid)",
  "version": "$VERSION",
  "downloadUrl": "$id/$id.zip",
  "size": $size,
  "checksum": "$sum",
  "releaseNotes": "Lean $VERSION ridotto alla libreria Init (Apache-2.0): prova i giri possibili di un workflow."
}
JSON
  echo "$id: $(( size / 1048576 )) MB, $(du -sm "$root" | cut -f1) MB sul disco"
done
echo "pronto in $OUT — pubblica le cartelle sotto {GrammarApiUrl}/ (prima lo zip, poi il manifest)"
