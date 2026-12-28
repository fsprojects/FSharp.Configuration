(**
# IniTypeProvider

`IniFile` exposes INI sections and keys as read-only properties. The sample file determines the available properties and their types: integers, booleans, floating-point numbers, or strings.

Save this as [`Sample.ini`](Sample.ini) next to your script:

```ini
[Section1]
intSetting = 2
stringSetting = stringValue

[Section2]
; Comments go on their own line.
floatSetting = 1.23
boolSetting = true
emptySetting =
connection = DataSource=example;UserName=sample
```

A semicolon after a value is part of that value, not the start of an inline comment. An empty value is an empty string.

Start your F# script with this package reference. In a compiled project, add the NuGet package instead.

```fsharp
#r "nuget: FSharp.Configuration"
```
*)

(*** hide ***)
#I "../src/FSharp.Configuration.Runtime/bin/Release/netstandard2.0"
#r "FSharp.Configuration.Runtime.dll"

(**
Use the section and key names to read the values:
*)

open FSharp.Configuration

type Settings = IniFile<"Sample.ini">

printfn "%d" Settings.Section1.intSetting
printfn "%.2f" Settings.Section2.floatSetting
printfn "%s" Settings.Section2.connection

(**
The getters read the INI file at its resolved path. Use `Settings.ConfigFileName` to see the path the getters use. Keep edited values compatible with the types inferred from the sample.
*)
