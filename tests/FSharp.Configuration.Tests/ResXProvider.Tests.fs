module FSharp.Configuration.Tests.ResXTests

open System
open FSharp.Configuration
open Expecto

type Resource1 = ResXProvider<"Resource1.resx">

[<Tests>]
let tests =
    let imageTest = "Can return an image from the resource file"
    let assembly = System.Reflection.Assembly.GetExecutingAssembly()

    testList
        "ResX Provider tests"
        [
            testCase "Can return a string from the resource file" (fun _ -> Expect.equal Resource1.Greetings "Hello World!" "value")
            testCase "Prefers exact manifest resource names" (fun _ ->
                Expect.equal (ResX.readValue "Lookup" assembly "Value") "exact" "exact name wins")
            testCase "Rejects ambiguous manifest resource suffixes" (fun _ ->
                Expect.throwsT<InvalidOperationException> (fun () -> ResX.readValue "Ambiguous" assembly "Value" |> ignore) "ambiguous suffix")

            if OperatingSystem.IsWindows() then
                testCase imageTest (fun _ ->
                    Expect.isNotNull Resource1.Flowers "Flowers"
                    Expect.equal typeof<System.Drawing.Bitmap> (Resource1.Flowers.GetType()) "value")
            else
                ptestCase imageTest ignore

            testCase "Can return an int from the resource file" (fun _ -> Expect.equal Resource1.Answer 42 "value")
            testCase "Can return a text file from the resource file" (fun _ -> Expect.equal Resource1.TextFile "Text" "value")
        ]
