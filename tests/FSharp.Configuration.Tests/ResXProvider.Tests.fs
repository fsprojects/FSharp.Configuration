module FSharp.Configuration.Tests.ResXTests

open System
open System.Reflection
open System.Reflection.Emit
open System.Resources
open FSharp.Configuration
open Expecto

type Resource1 = ResXProvider<"Resource1.resx">
type TypeIdentity = ResXProvider<"TypeIdentity.resx">

[<Tests>]
let tests =
    let imageTest = "Can return an image from the resource file"
    let assembly = System.Reflection.Assembly.GetExecutingAssembly()
    let usesSecondAssemblyType: unit -> string = fun () -> TypeIdentity.Value.SecondOnly

    testList
        "ResX Provider tests"
        [
            testCase "Can return a string from the resource file" (fun _ -> Expect.equal Resource1.Greetings "Hello World!" "value")
            testCase "Works in a netstandard2.0 class library" (fun _ ->
                Expect.equal (ResXNetStandard.Library.greeting()) "Hello from netstandard2.0" "value")
            testCase "Reads resources of the declaring assembly when accessed from another one" (fun _ ->
                Expect.equal ResXNetStandard.Library.Strings.Greeting "Hello from netstandard2.0" "value")
            testCase "Prefers exact manifest resource names" (fun _ ->
                Expect.equal (ResX.readValue "Lookup" assembly "Value") "exact" "exact name wins")
            testCase "Rejects ambiguous manifest resource suffixes" (fun _ ->
                Expect.throwsT<InvalidOperationException> (fun () -> ResX.readValue "Ambiguous" assembly "Value" |> ignore) "ambiguous suffix")
            testCase "Explains that F# scripts are not supported (#140)" (fun _ ->
                let scriptAssembly =
                    AssemblyBuilder.DefineDynamicAssembly(AssemblyName "FSI-ASSEMBLY", AssemblyBuilderAccess.Run)

                Expect.throwsC (fun () -> ResX.readValue "Script" scriptAssembly "Value" |> ignore) (fun ex ->
                    Expect.equal (ex.GetType()) typeof<NotSupportedException> "exception type"
                    Expect.stringContains ex.Message "not supported in F# scripts" "message")

                // A compiled assembly used from a script still reports the missing resource itself.
                Expect.throwsT<MissingManifestResourceException>
                    (fun () -> ResX.readValue "DoesNotExist" assembly "Value" |> ignore)
                    "compiled assembly")
            testCase "Recognizes the in-memory assembly of a type provided in an F# script (#140)" (fun _ ->
                // Same shape as the type provider SDK output: loaded from bytes, random name, module "MainModule".
                let builder =
                    PersistedAssemblyBuilder(AssemblyName "tmpProvided", typeof<obj>.Assembly)

                builder.DefineDynamicModule "MainModule" |> ignore
                use stream = new IO.MemoryStream()
                builder.Save stream
                let providedAssembly = Assembly.Load(stream.ToArray())

                Expect.isFalse providedAssembly.IsDynamic "not dynamic"
                Expect.equal providedAssembly.Location "" "loaded from bytes"
                Expect.equal providedAssembly.ManifestModule.ScopeName "MainModule" "module name"

                Expect.throwsC (fun () -> ResX.readValue "Script" providedAssembly "Value" |> ignore) (fun ex ->
                    Expect.equal (ex.GetType()) typeof<NotSupportedException> "exception type"
                    Expect.stringContains ex.Message "not supported in F# scripts" "message"))
            testCase "Does not mistake a compiled assembly loaded from bytes for an F# script" (fun _ ->
                // F# Interactive is present, but the assembly being read was not emitted by it.
                let scriptAssembly =
                    AssemblyBuilder.DefineDynamicAssembly(AssemblyName "FSI-ASSEMBLY", AssemblyBuilderAccess.Run)

                let compiledAssembly =
                    IO.Path.Combine(AppContext.BaseDirectory, "TypeCollision.First.dll")
                    |> IO.File.ReadAllBytes
                    |> Assembly.Load

                Expect.equal compiledAssembly.Location "" "loaded from bytes"
                Expect.isEmpty (compiledAssembly.GetManifestResourceNames()) "no embedded resources"

                Expect.throwsT<MissingManifestResourceException>
                    (fun () -> ResX.readValue "DoesNotExist" compiledAssembly "Value" |> ignore)
                    "missing resource"

                GC.KeepAlive scriptAssembly)

            if OperatingSystem.IsWindows() then
                testCase imageTest (fun _ ->
                    Expect.isNotNull Resource1.Flowers "Flowers"
                    Expect.equal typeof<System.Drawing.Bitmap> (Resource1.Flowers.GetType()) "value")
            else
                ptestCase imageTest ignore

            testCase "Can return an int from the resource file" (fun _ -> Expect.equal Resource1.Answer 42 "value")
            testCase "Can return a text file from the resource file" (fun _ -> Expect.equal Resource1.TextFile "Text" "value")
            testCase "Parses quoted ResXFileRef paths containing semicolons" (fun _ ->
                Expect.equal Resource1.SemicolonTextFile "Semicolon path" "value")
            testCase "Resolves type aliases against their declared assembly" (fun _ ->
                Expect.isNotNull (box usesSecondAssemblyType) "the aliased type exposes SecondOnly")
        ]
