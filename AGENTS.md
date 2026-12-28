# Repository instructions

## Provider code and tests

- `src/FSharp.Configuration.DesignTime/` defines the provided types. `src/FSharp.Configuration.Runtime/` implements runtime behavior; its helpers and provider runtime files are also compiled into DesignTime. Check both uses when changing shared code.
- Keep both projects on `netstandard2.0;net10.0`. If target frameworks or packaged provider dependencies change, update `src/FSharp.Configuration.Runtime/paket.template` to match the build outputs and dependencies.
- Add regression tests to the corresponding Expecto suite in `tests/FSharp.Configuration.Tests/`. Update the provider tutorial in `docs/` when public behavior or usage changes.
- `ResXProvider` is generative: declare a type alias in a compiled project and read resources from the assembly that defines it, not from the caller. Keep the `tests/Fixtures/ResXNetStandard/` fixture for cross-assembly coverage and use a Release build when checking that behavior.

## Local checks

Use the SDK selected by `global.json` and the local tools in `.config/dotnet-tools.json`. From the repository root, run the same checks as CI:

```sh
dotnet tool restore
dotnet paket restore
dotnet fsi build.fsx
```

- The default target checks Fantomas formatting, builds `FSharp.Configuration.sln` in Release, and runs the Expecto suite on `net10.0`. CI runs it on Linux, Windows, and macOS.
- After restoring, run an individual target with `dotnet fsi build.fsx -t <target>`: `Format` applies Fantomas, `CheckFormat` checks it, `Build` builds the solution, and `RunTests` runs Expecto from the test project directory. To run the suite in Release, run `dotnet run -c Release --framework net10.0` from `tests/FSharp.Configuration.Tests/`.

## Packaging and releases

- The newest entry in `RELEASE_NOTES.md` drives assembly and NuGet versions. Edit the notes, not the generated `AssemblyInfo.fs` files, to change the version.
- Run packaging or publishing targets only when explicitly requested and with a clean working tree. `BuildPackage` creates a local `.nupkg` in `bin/`; `PublishNuget` pushes the package, `ReleaseDocs` pushes generated docs to `gh-pages`, and `Release` publishes both and pushes the version tag.
- Never commit or push changes unless the user explicitly asks.
