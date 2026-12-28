(**
# AppSettingsProvider

`AppSettings` provides typed access to the `<appSettings>` and `<connectionStrings>` sections of a .NET XML configuration file.

## Read settings in an F# script

Save this as [`app.config`](app.config) next to your script:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <appSettings>
    <add key="Test2" value="Some Test Value 5" />
    <add key="TestInt" value="102" />
  </appSettings>
  <connectionStrings>
    <add name="Test" connectionString="Server=.;Database=SomeDatabase;Integrated Security=true" />
  </connectionStrings>
</configuration>
```

Start your script with this package reference. In a compiled project, add the NuGet package instead.

```fsharp
#r "nuget: FSharp.Configuration"
```
*)

(*** hide ***)
#I "../src/FSharp.Configuration.Runtime/bin/Release/netstandard2.0"
#r "FSharp.Configuration.Runtime.dll"
#r "System.Configuration.dll"

(**
Then select the file you want to read and access its typed settings:
*)

open System.IO
open FSharp.Configuration

type Settings = AppSettings<"app.config">

let configPath = Path.Combine(__SOURCE_DIRECTORY__, "app.config")
Settings.SelectExecutableFile configPath

printfn "%s" Settings.Test2
printfn "%d" Settings.TestInt
printfn "%s" Settings.ConnectionStrings.Test

(**
## Design-time sample vs. runtime file

The file passed to `AppSettings<...>` is the design-time sample. It determines which properties are available and their types. `Settings.ConfigFileName` reports its resolved path, not necessarily the file you are reading at runtime.

At runtime the provider defaults to the current process's configuration, not the sample file. This is why the script explicitly selects `app.config`. `SelectExecutableFile` accepts an existing executable or `.config` path. If the selected path does not exist, the provider falls back to the current process's configuration.

Assigning to a provided setting or connection string saves the change to the selected runtime configuration immediately. Use a copy of the file when experimenting with writes.
*)
