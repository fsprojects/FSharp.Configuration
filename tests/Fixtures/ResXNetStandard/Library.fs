module ResXNetStandard.Library

open FSharp.Configuration

type Strings = ResXProvider<"Strings.resx">

let greeting() : string =
    Strings.Greeting
