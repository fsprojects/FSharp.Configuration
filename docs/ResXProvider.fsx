(*** hide ***)
#I "../src/FSharp.Configuration.Runtime/bin/Release/netstandard2.0"

(**
ResXProvider
============================

This tutorial shows the use of the ResX type provider. 
It allows typed access to .resx files.

Create a resource file in Visual Studio like:

![alt text](img/Resource1.png "Resources")

Reference the type provider assembly and configure it to use your Resource1.resx file:

*)

// reference the type provider dll
#r "FSharp.Configuration.Runtime.dll"

open FSharp.Configuration

// Let the type provider do it's work
type Resource1 = ResXProvider<file="Resource1.resx">

(**
The provider is generative, so it has to be used through a type alias as above;
`ResXProvider<"Resource1.resx">.Greetings` does not compile. The properties read the resources
of the assembly that declares the alias, even when they are accessed from another assembly.

Now you have typed access to .resx files:

![alt text](img/ResXProvider.png "Intellisense for .resx files")

Reading from the resx file
--------------------------

*)

Resource1.Greetings
// [fsi:val it : string = "Hello World!"]
