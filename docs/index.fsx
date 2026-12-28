(**
# FSharp.Configuration

FSharp.Configuration gives F# code typed access to configuration files and embedded resources. The NuGet package targets .NET Standard 2.0 and .NET 10.

## Install

From your F# project directory:

```sh
dotnet add package FSharp.Configuration
```

In an F# script, use `#r "nuget: FSharp.Configuration"`. To use ResX resources from a script, declare the provided type in a compiled project first.

## Choose a provider

- [AppSettings](AppSettingsProvider.html): application settings and connection strings from XML `.config` files.
- [IniFile](IniTypeProvider.html): read values from INI sections and keys.
- [ResXProvider](ResXProvider.html): read resources embedded in a compiled project.
- [YamlConfig](YamlConfigProvider.html): load, update, and save typed YAML settings.

## Project links

- [NuGet package](https://www.nuget.org/packages/FSharp.Configuration)
- [Source and build instructions](https://github.com/fsprojects/FSharp.Configuration)
- [Report an issue](https://github.com/fsprojects/FSharp.Configuration/issues)
- [Release notes](https://github.com/fsprojects/FSharp.Configuration/blob/master/RELEASE_NOTES.md)
- [Apache License 2.0](https://github.com/fsprojects/FSharp.Configuration/blob/master/LICENSE.txt)
*)
