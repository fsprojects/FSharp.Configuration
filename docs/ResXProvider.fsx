(**
ResXProvider
============================

This tutorial shows the use of the ResX type provider. 
It allows typed access to .resx files.

The provider reads resources embedded in a compiled assembly, so use it in a compiled project.
It is not supported directly in F# scripts, see [below](#Using-resources-from-F-scripts).

Create a resource file in Visual Studio like:

![alt text](img/Resource1.png "Resources")

Add `Resource1.resx` to your project folder and reference the `FSharp.Configuration` package.
SDK-style projects embed .resx files automatically. Then declare the type in a source file:

    [lang=fsharp]
    module MyLibrary.Resources

    open FSharp.Configuration

    // Let the type provider do its work
    type Resource1 = ResXProvider<file="Resource1.resx">

The provider is generative, so it has to be used through a type alias as above;
`ResXProvider<"Resource1.resx">.Greetings` does not compile. The properties read the resources
of the assembly that declares the alias, even when they are accessed from another assembly.

Now you have typed access to .resx files:

![alt text](img/ResXProvider.png "Intellisense for .resx files")

Reading from the resx file
--------------------------

    [lang=fsharp]
    printfn "%s" Resource1.Greetings
    // Hello World!

Using resources from F# scripts
-------------------------------

A script has no embedded resources. Declaring `ResXProvider` in a script shows the properties in the editor,
but reading them throws a `NotSupportedException`.

Declare the type in a compiled project as above, then reference the built DLL from the script:

    [lang=fsharp]
    #r "nuget: FSharp.Configuration"
    #r "bin/Release/net10.0/MyLibrary.dll"

    printfn "%s" MyLibrary.Resources.Resource1.Greetings
    // Hello World!
*)
