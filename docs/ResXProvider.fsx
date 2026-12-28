(**
# ResXProvider

`ResXProvider` exposes typed properties for resources embedded in a compiled assembly.

## Read resources from a compiled project

1. Add the `FSharp.Configuration` NuGet package to an SDK-style F# class library.
2. Add [`Resource1.resx`](Resource1.resx) next to the project file. It defines a string named `Greetings`. The SDK embeds `.resx` files by default.
3. Add a source file to the project and declare the provided type:

```fsharp
module MyLibrary.Resources

open FSharp.Configuration

type Resource1 = ResXProvider<"Resource1.resx">
```

Reference that library from your application and read the generated property:

```fsharp
printfn "%s" MyLibrary.Resources.Resource1.Greetings // Hello World!
```

Starting with 4.1.0, `ResXProvider` is generative. Use a named alias as shown above; accessing `ResXProvider<"Resource1.resx">.Greetings` directly does not compile. The property reads resources from the assembly that defines the alias, even when called from another assembly.

## Read compiled resources from an F# script

Scripts do not embed resources. If you declare the provided type in a script, reading its properties throws `NotSupportedException`.

Build the library in Release, then put the script next to the library project. This example assumes the library is named `MyLibrary` and targets `net10.0`. Use the same package version in the script and the library.

```fsharp
#r "nuget: FSharp.Configuration"
#r "bin/Release/net10.0/MyLibrary.dll"

printfn "%s" MyLibrary.Resources.Resource1.Greetings // Hello World!
```
*)
