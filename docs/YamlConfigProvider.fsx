(**
# YamlConfigProvider

`YamlConfig` uses sample YAML to generate .NET types. A new instance starts with the sample values. Loading YAML later updates that instance without changing the generated schema.

## Read and update settings

Save this as [`Config.yaml`](Config.yaml) next to your script:

```yaml
Server:
  Host: localhost
  Port: 8080
```

Start your F# script with this package reference. In a compiled project, add the NuGet package instead.

```fsharp
#r "nuget: FSharp.Configuration"
```
*)

(*** hide ***)
#I "../src/FSharp.Configuration.Runtime/bin/Release/netstandard2.0"
#r "FSharp.Configuration.Runtime.dll"

(**
Create an instance and apply changes from another YAML document:
*)

open FSharp.Configuration

type YamlSettings = YamlConfig<"Config.yaml">
let settings = YamlSettings()
printfn "%s:%d" settings.Server.Host settings.Server.Port // localhost:8080

settings.Server.Port <- 8081
settings.LoadText("Server:\n  Host: example.net")
printfn "%s:%d" settings.Server.Host settings.Server.Port // example.net:8081

(**
Keys omitted during a load keep their current values. New keys do not become properties. Use `Load(path)` to read updates from a file instead of a string.

To write the current values to a separate file, call `settings.Save("UpdatedConfig.yaml")`. This replaces the contents if the destination already exists. The parameterless `Save()` writes to the last file path successfully used to load settings; it does not implicitly write back to the sample.

## Static parameters

| Parameter | Meaning |
| --- | --- |
| `FilePath` | Path to the sample YAML file. |
| `YamlText` | Inline sample YAML. Supply either `FilePath` or `YamlText`. |
| `ReadOnly` (default: `false`) | Removes the generated property setters. The instance can still be updated by loading YAML. |
| `InferTypesFromStrings` (default: `true`) | Infers types such as numbers, booleans, `TimeSpan`, `Guid`, and `Uri` from matching strings. Set this to `false` to preserve strings such as `'001'`. |

For a list of maps, the first item defines the available fields. Each item contributes its own default values for those fields. If a sample list is empty and no item type can be inferred, it can later hold scalar values as objects.

## The Changed event

Loading a change can raise `Changed` on the affected map and its ancestors. Assigning a property directly does not raise the event.
*)

settings.Server.Changed.Add(fun _ -> printfn "Server changed")
settings.LoadText("Server:\n  Port: 9090")

(**
## Use the generated types from C#

In an F# class library that references the package, add `Config.yaml` next to the project file and compile this declaration:

```fsharp
namespace MyLibrary

open FSharp.Configuration

type Settings = YamlConfig<"Config.yaml">
```

Add a project reference to the F# library from your C# project. The constructor uses the compiled defaults; the sample YAML file is not needed at runtime unless you want to load it explicitly.

```csharp
var settings = new MyLibrary.Settings();
System.Console.WriteLine(settings.Server.Port); // 8080
```
*)
