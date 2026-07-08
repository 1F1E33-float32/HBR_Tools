# AGENTS.md - HBR_Tools Development Guide

HBR_Tools is a .NET/C# toolset for Heaven Burns Red resource work: parsing Unity Addressables catalogs, downloading asset bundles, extracting Lua assets, and statically analyzing Lua dialogue data. This file is mandatory guidance for contributors and AI agents. Read it before making code changes.

---

## 1. Toolchain Usage

### 1.1 .NET Toolchain

| Item | Rule |
|---|---|
| SDK | Use the installed .NET SDK capable of building `HBR_Tools.slnx`. |
| Target framework | Current projects target `net6.0`; do not change target frameworks casually. |
| Solution | Use `HBR_Tools.slnx` as the root solution file. |
| Formatting | Follow `.editorconfig`; prefer `dotnet format HBR_Tools.slnx` before broad style changes. |
| Build | Use `dotnet build HBR_Tools.slnx`. |
| Tests | No test projects exist yet; add focused tests when introducing reusable parsing or decoding logic. |
| Nullable | Keep `<Nullable>enable</Nullable>` in every project. |
| Implicit usings | Keep `<ImplicitUsings>enable</ImplicitUsings>` unless a project has a concrete reason not to. |

### 1.2 Command Order

After code changes, run checks in this order:

1. `dotnet build HBR_Tools.slnx`
2. Run affected CLI help commands when changing entry points:
   - `dotnet run --project HBR_Tools.Cli/HBR_Tools.Cli.csproj -- --help`
   - `dotnet run --project HBR_Tools.Cli/HBR_Tools.Cli.csproj -- downloader --help`
   - `dotnet run --project HBR_Tools.Cli/HBR_Tools.Cli.csproj -- lua-extractor --help`
   - `dotnet run --project HBR_Tools.Cli/HBR_Tools.Cli.csproj -- lua-parser --help`
3. If tests are added later, run the relevant test project and then the full test suite.
4. If a parser, decryptor, downloader, or file traversal path changes, verify the specific workflow with a minimal local sample when one is available.

Warnings currently exist for `net6.0` EOL and `BinaryFormatter`. Do not hide or suppress warnings unless the decision is explicit and documented.

---

## 2. Project And Package Management

### 2.1 Solution Membership

Every project must be listed in `HBR_Tools.slnx` using its full project name:

```xml
<Project Path="HBR_Tools.Addressables/HBR_Tools.Addressables.csproj" />
```

Project directories, `.csproj` file names, assembly names, and root namespaces should stay aligned:

```text
HBR_Tools.Addressables/
  HBR_Tools.Addressables.csproj
  namespace HBR_Tools.Addressables;
```

### 2.2 Dependency Direction

Keep dependencies one-way:

```text
HBR_Tools.Cli -> HBR_Tools.Addressables, HBR_Tools.Downloader, HBR_Tools.LuaExtractor, HBR_Tools.LuaParser
HBR_Tools.Downloader -> HBR_Tools.Addressables
HBR_Tools.LuaExtractor -> external packages only
HBR_Tools.LuaParser -> standard library only
HBR_Tools.Addressables -> external packages only
```

Do not introduce project reference cycles. `HBR_Tools.Cli` is the only executable entry point and dispatches to module libraries. Module projects must not reference `HBR_Tools.Cli`; Addressables catalog and Unity compatibility logic belongs in `HBR_Tools.Addressables`.

### 2.3 Dependency Admission

- Prefer the standard library for small utilities.
- New NuGet packages must have a clear purpose, compatible license, active maintenance, and limited transitive dependency cost.
- Do not add framework-heavy dependencies for simple CLI parsing, path handling, JSON shaping, or byte conversions.
- Keep `Newtonsoft.Json` where Unity Addressables compatibility requires it.
- Keep `AssetsTools.NET` scoped to Lua asset extraction unless another workflow demonstrably needs it.

---

## 3. C# Coding Rules

### 3.1 Language And Naming

- Code comments, XML docs, identifiers, logs, and exception messages should be English.
- Keep namespace prefix `HBR_Tools`.
- Use file-scoped namespaces for new project-native code.
- Types, records, enums, and public members use `UpperCamelCase`.
- Local variables and private fields use standard C# casing; private fields use `_camelCase`.
- Interfaces use the `IName` convention.
- Model types intentionally keep the `M` prefix, for example `MCatalogRequestOptions` and `MLuaDialogue`.
- Interface folders are named `Interfaces`, not `Inferences`.
- Avoid generic folders named `Utils` or `Helpers` for new code. Prefer domain names such as `Catalog`, `Models`, `Interfaces`, `UnityEngine`, or parser-specific names.

### 3.2 Visibility And API Shape

- Default to `internal` unless a type is intentionally consumed by another project.
- Public APIs must have stable names and clear ownership.
- Use `sealed` for classes not designed for inheritance.
- Use records for immutable result-like data when appropriate; use classes when JSON serializers or mutation patterns require setters.
- Keep DTO/model types simple. Do not place network, file system, or parsing side effects in models.
- Prefer explicit domain types over loosely structured dictionaries or anonymous objects at project boundaries.

### 3.3 Error Handling

- Library code should throw meaningful exceptions for invalid caller state or corrupted required data.
- The `HBR_Tools.Cli` `Program` class is responsible for user-facing messages and exit codes.
- Do not let one failed resource item abort a whole batch when the result model can record per-item failures.
- Avoid `catch (Exception)` unless the code records context and continues intentionally.
- Do not swallow cancellation. `OperationCanceledException` should propagate unless the caller is explicitly translating it.
- Do not use `Environment.Exit` in library code.

### 3.4 Async And I/O

- Use async APIs for network and large file operations.
- Pass `CancellationToken` through public async operations.
- Use `.ConfigureAwait(false)` in library async code.
- Create directories before writing files.
- Use `Path.GetFullPath` when normalizing user-supplied roots.
- Avoid reading entire large files into memory unless the format requires whole-buffer parsing.
- Temporary download files must have deterministic cleanup behavior.

---

## 4. CLI Rules

### 4.1 Shared Parser

CLI argument parsing, module dispatch, usage text, default input/output paths, and console summaries belong in `HBR_Tools.Cli`. Module libraries must not define `Program.cs`, `*Command.cs`, or hard-coded CLI defaults.

Supported option style:

```text
--name value
--name=value
--help
-h
```

Position arguments may remain for backward compatibility, but new usage text should prefer named options.

### 4.2 Tool Usage Contracts

Current canonical forms:

```text
HBR_Tools.Cli <mod> [module-options]
HBR_Tools.Cli downloader --resource-dir <directory> [--filter <resource-path-regex>]
HBR_Tools.Cli lua-extractor --input <bundle-directory> --output <directory>
HBR_Tools.Cli lua-parser --input <lua-file-or-directory> --output <json-file>
```

Guidelines:

- `--input` means a source file or directory.
- `--output` means an output file or directory.
- `--filter` means a user-supplied selection pattern.
- `--help` returns success and prints usage.
- Invalid arguments print usage and return a non-zero code where `Main` returns `int`.
- Console summary lines should remain machine-readable: `key: value`.
- The first positional argument to `HBR_Tools.Cli` is always the module name. The remaining arguments are parsed as module-specific options.

### 4.3 Program Class Boundaries

The `HBR_Tools.Cli` `Program.cs` may:

- Parse CLI options.
- Build option models.
- Call the domain service.
- Print summaries and return exit codes.

The `HBR_Tools.Cli` `Program.cs` should not:

- Contain catalog parsing algorithms.
- Contain Lua tokenization or dialogue analysis logic.
- Contain bundle extraction/decryption internals.
- Duplicate path filtering logic owned by a service.

Module library projects should expose reusable services, models, and interfaces only. They should not print usage, parse command-line arguments, or own default file system paths.

---

## 5. Project Layout

### 5.1 Current Layout

```text
HBR_Tools/
├─ HBR_Tools.slnx
├─ .editorconfig
├─ HBR_Tools.Addressables/
├─ HBR_Tools.Cli/
├─ HBR_Tools.Downloader/
├─ HBR_Tools.LuaExtractor/
└─ HBR_Tools.LuaParser/
```

### 5.2 `HBR_Tools.Addressables`

Responsibilities:

- Parse Unity Addressables catalogs.
- Decode HBR encrypted catalog payloads.
- Map Unity Addressables resource locations into `HBR_Tools.Addressables.Models`.
- Host Unity compatibility shims under `UnityEngine/`.

Rules:

- Keep Unity compatibility namespaces such as `UnityEngine.*` where deserialization requires them.
- Do not move Unity shim types into `HBR_Tools.*` namespaces unless catalog compatibility is proven.
- Keep catalog payload decoding behind `Interfaces/ICatalogPayloadDecoder.cs`.
- Keep externally consumed catalog models in `Models/`.

### 5.3 `HBR_Tools.Cli`

Responsibilities:

- Module dispatch, command-line parsing, default paths, usage text, console summaries, and small CLI-only helpers.
- No dependency on domain projects.

Rules:

- Keep it small and deterministic.
- Do not add network, JSON, Unity, or extraction logic here.
- Do not depend on executable projects.

### 5.4 `HBR_Tools.Downloader`

Responsibilities:

- Build catalog URLs and request headers.
- Download and cache catalogs.
- Build resource download plans.
- Download bundles with retry, concurrency, progress, and cleanup.

Rules:

- Keep network code in downloader services, not in models.
- Validate resource directories and filters before download.
- Preserve per-resource failures in result models.
- Avoid deleting local bundles unless `DeleteUnusedBundles` is set and there were no download failures.

### 5.5 `HBR_Tools.LuaExtractor`

Responsibilities:

- Traverse asset bundle directories.
- Extract Lua and localization assets from Unity bundles.
- Decrypt and decode extracted content.

Rules:

- Keep AssetsTools.NET usage contained here.
- Keep decryption in `LuaAssetDecryptor` or clearly named cryptographic helpers.
- Keep extraction summaries in model result types.
- Record failures per bundle or asset; do not abort a full extraction on the first recoverable item failure.

### 5.6 `HBR_Tools.LuaParser`

Responsibilities:

- Tokenize Lua text.
- Analyze static dialogue call patterns.
- Emit structured dialogue JSON.

Rules:

- Parser/tokenizer logic must be deterministic and independent of the CLI.
- Preserve source file and line context when adding analysis output.
- Avoid regex-only parsing for nested Lua syntax when token context is available.
- Keep JSON output stable unless a schema change is intentional.

---

## 6. Binary Data And Untrusted Input

### 6.1 Three Required Checks

For data derived from catalogs, bundles, Lua files, or downloaded resources:

1. Check bounds before reading.
2. Check size limits before allocating.
3. Ensure loops have clear termination conditions.

Treat offsets, sizes, counts, hashes, paths, provider IDs, and serialized type names as untrusted input.

### 6.2 Paths

- Never combine a trusted output root with an unchecked archive path.
- Reject or sanitize absolute paths, drive-qualified paths, and `..` traversal when writing extracted files.
- Normalize roots with `Path.GetFullPath`.
- Keep deletion routines scoped to the intended resource directory.

### 6.3 Network And Download Safety

- Use `HttpClient` with cancellation.
- Stream large downloads to files instead of buffering whole responses when possible.
- Write to temporary files first, then move into place after validation.
- Validate local bundle sizes before marking a resource up to date.
- Progress reporting must not corrupt summary output.

### 6.4 Cryptography And Serialization

- Game-specific crypto constants may exist in code when they are short and stable.
- Large binary key blobs should not be embedded without an explicit design decision.
- `BinaryFormatter` exists for Unity compatibility; do not expand its use to new code.
- Do not deserialize untrusted arbitrary payloads into broad runtime types unless the format requires it and the boundary is documented.

---

## 7. Testing And Verification

### 7.1 Local Checks

Every completed code change should at least run:

1. `dotnet build HBR_Tools.slnx`
2. Affected `--help` commands if CLI behavior changed.
3. A focused real workflow check if parser, extractor, downloader, or path behavior changed and local sample data is available.

### 7.2 Test Layout For Future Tests

When adding tests, use this layout:

```text
tests/
├─ HBR_Tools.Addressables.Tests/
├─ HBR_Tools.Downloader.Tests/
├─ HBR_Tools.LuaExtractor.Tests/
└─ HBR_Tools.LuaParser.Tests/
```

Test priorities:

- `CatalogUrlBuilder` URL construction.
- Catalog payload decoder behavior for valid, encrypted, invalid, and truncated inputs.
- Resource download item planning and filtering.
- Path cleanup and deletion safety.
- Lua tokenizer edge cases.
- Dialogue analyzer known input/output snapshots.
- Lua extraction result accounting.

### 7.3 Fixture Policy

- Do not commit copyrighted game assets.
- Prefer tiny synthetic fixtures.
- If a real sample is required but cannot be committed, mark the test skipped or ignored and document the local path or acquisition requirement.
- Golden outputs should be minimal and stable: JSON snapshots, hashes, counts, or selected records.

---

## 8. How To Add A New Workflow

### 8.1 General Steps

1. Identify the owning project.
2. Add or update model types under `Models/`.
3. Add interfaces under `Interfaces/` only when there is a real substitution point.
4. Implement domain logic in a service class, not in `Program.cs`.
5. Add CLI options, defaults, usage text, and output summaries through `HBR_Tools.Cli`.
6. Update usage text.
7. Preserve old positional arguments when practical.
8. Add validation for user paths, size/count inputs, and cancellation.
9. Run `dotnet build HBR_Tools.slnx`.
10. Run the affected `--help` command and a workflow check if possible.

### 8.2 Adding A Downloader Feature

1. Extend `MCatalogRequestOptions` or `MResourceUpdateOptions`.
2. Validate the option before network or file writes.
3. Keep URL/header construction centralized.
4. Preserve retry and cancellation behavior.
5. Record per-resource failures in `MResourceUpdateResult`.

### 8.3 Adding A Lua Extraction Feature

1. Keep Unity bundle reading in the extractor layer.
2. Keep decryption separate from asset traversal.
3. Preserve failure accounting.
4. Avoid writing partial files with final names.
5. Add output naming rules that are safe for Windows paths.

### 8.4 Adding A Lua Parser Feature

1. Add tokenizer support first if the syntax needs it.
2. Extend analyzer context without breaking existing dialogue output.
3. Preserve file and line information.
4. Prefer deterministic ordering.
5. Update JSON output intentionally and document schema-impacting changes.

---

## 9. Commit Checklist

Before committing or handing off:

- [ ] `dotnet build HBR_Tools.slnx` succeeds.
- [ ] Affected CLI `--help` output is valid.
- [ ] Project file names, directories, namespaces, and solution paths stay aligned.
- [ ] No `Inferences` directory or namespace is reintroduced.
- [ ] New models keep the `M` prefix.
- [ ] Shared CLI parsing stays in `HBR_Tools.Cli`.
- [ ] Module libraries contain no `Program.cs`, `*Command.cs`, or hard-coded CLI default paths.
- [ ] No project reference cycle is introduced.
- [ ] New dependencies are justified and scoped.
- [ ] Path writes are rooted, normalized, and traversal-safe.
- [ ] Untrusted counts, offsets, and sizes are bounded before reads or allocations.
- [ ] Recoverable batch failures are recorded instead of aborting the whole run.
- [ ] Comments, logs, and exception messages in code are English.

Commit messages should use a concise imperative form and focus on one logical change, for example:

```text
Rename interface folders
Add shared CLI argument parser
Validate resource download paths
```
