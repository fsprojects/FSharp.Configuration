# FSharp.Configuration

[![NuGet Version](https://badgen.net/nuget/v/FSharp.Configuration)](https://www.nuget.org/packages/FSharp.Configuration)
[![NuGet Downloads](https://badgen.net/nuget/dt/FSharp.Configuration)](https://www.nuget.org/packages/FSharp.Configuration)
[![Build and Test](https://github.com/fsprojects/FSharp.Configuration/actions/workflows/dotnetcore.yml/badge.svg?branch=master)](https://github.com/fsprojects/FSharp.Configuration/actions/workflows/dotnetcore.yml)

FSharp.Configuration provides typed access to configuration files and embedded resources from F#. The NuGet package targets .NET Standard 2.0 and .NET 10.

## Quick start

From your F# project directory, install the package:

```sh
dotnet add package FSharp.Configuration
```

Create `settings.yaml` next to your `.fsproj`:

```yaml
Server:
  Host: localhost
  Port: 8080
```

In `Program.fs`, use `YamlConfig` to generate typed properties and initialize them with the sample values:

```fsharp
open FSharp.Configuration

type Settings = YamlConfig<"settings.yaml">
let settings = Settings()
printfn "%s:%d" settings.Server.Host settings.Server.Port
```

## Providers

- [AppSettings](https://fsprojects.github.io/FSharp.Configuration/AppSettingsProvider.html): application settings and connection strings from `.config` files.
- [ResXProvider](https://fsprojects.github.io/FSharp.Configuration/ResXProvider.html): resources embedded in a compiled project. In 4.1.0, declare a type alias such as `type Strings = ResXProvider<"Strings.resx">` and access resources through it. F# scripts can reference the compiled project’s DLL but cannot use the provider directly.
- [YamlConfig](https://fsprojects.github.io/FSharp.Configuration/YamlConfigProvider.html): typed YAML settings that you can load, update, and save.
- [IniFile](https://fsprojects.github.io/FSharp.Configuration/IniTypeProvider.html): typed access to INI sections and keys.

See the [full documentation](https://fsprojects.github.io/FSharp.Configuration/) and [release notes](RELEASE_NOTES.md).

## Build and test

Install the .NET SDK specified in [`global.json`](global.json), then run these commands from the repository root:

```sh
dotnet tool restore
dotnet paket restore
dotnet fsi build.fsx
```

This checks formatting with Fantomas, builds the solution in Release, and runs the Expecto suite on .NET 10. See [AGENTS.md](AGENTS.md) for individual build targets and packaging instructions.

## Maintainers

- [@forki](https://github.com/forki) Steffen Forkmann
- [@baronfel](https://github.com/baronfel) Chet Husk

The default maintainer account for fsprojects is [@fsprojectsgit](https://github.com/fsprojectsgit).

## License

[Apache License 2.0](LICENSE.txt).
