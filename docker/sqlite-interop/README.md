# SQLite.Interop for linux/arm64

`System.Data.SQLite.Core` 1.0.119, the provider of every database of the Service, ships its native library
(`SQLite.Interop.dll`) for linux-x64 only. The arm64 image compiles it from the official sources of the same version.

One thing makes it more than a compilation: the managed `System.Data.SQLite.dll` of the NuGet package calls the native
library through **renamed entry points** (`SI` + 16 hex digits), while the public sources export the plain names
(`sqlite3_step`, …). A library compiled as it is makes the Service die at the first database:
`EntryPointNotFoundException: Unable to find an entry point named 'SI0773159780bced42'`.

| File | What it is |
|---|---|
| `interop-aliases.h` | the table: for each renamed entry point, the native function it stands for. Generated, not written by hand |
| `dump-imports.cs` | reads from a managed assembly what it imports: module, type, method, entry point |
| `gen-aliases.py` | builds the table from that list, from `UnsafeNativeMethods.cs` and from the C sources of the same version |
| `build-interop.sh` | compiles the library with the table and fails if an entry point of the table is not exported |

Checks: the Dockerfile compares the table with the `System.Data.SQLite.dll` it is about to ship and stops if they differ
(a new version of the package: regenerate). On 12/12/2026 the 191 names of the table were all found, identical, among the
exports of the official linux-x64 library, and the library compiled this way for x64 was put in place of the official one
in the x64 image: databases created, project indexed, document rendered.

Not exported, on purpose: three Windows-only functions (`sqlite3_win32_*`) and `sqlite3_key` / `sqlite3_rekey`
(encryption of a database with a password: not in the public sources for Linux). MdExplorer opens no database with a password.

To regenerate, with the sources of the version unpacked in `src/`:

```bash
dotnet run dump-imports.cs -- ~/.nuget/packages/stub.system.data.sqlite.core.netstandard/<version>/lib/netstandard2.1/System.Data.SQLite.dll > map.tsv
python3 gen-aliases.py map.tsv src > interop-aliases.h
```
