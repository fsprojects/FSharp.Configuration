# Repository instructions

- Keep Runtime and DesignTime target frameworks aligned: `netstandard2.0;net10.0`. Update the Paket template when changing target frameworks or packaged provider dependencies.
- Build and tests use the pinned .NET SDK and local tools. Run `dotnet tool restore` and `dotnet paket restore` before `dotnet fsi build.fsx -t CheckFormat`, `-t Build`, or `-t RunTests`.
- Use `dotnet fsi build.fsx -t Format` to apply Fantomas formatting. `RunTests` runs the Expecto suite on `net10.0`.
- `BuildPackage` creates the NuGet package. `PublishNuget` publishes it; `Release` also publishes generated docs and pushes the version tag. These targets have external side effects, require a clean working tree, and must only be run when explicitly requested.
- Never commit or push changes unless the user explicitly asks.
