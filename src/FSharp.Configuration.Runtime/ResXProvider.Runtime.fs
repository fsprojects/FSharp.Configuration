module FSharp.Configuration.ResX

open System
open System.Reflection
open System.Resources
open System.Collections.Concurrent

let resourceManCache = ConcurrentDictionary<string * Assembly, ResourceManager>()

let readValue resourceName (assembly: Assembly) key =
    let manifestNames = assembly.GetManifestResourceNames()
    let exactName = resourceName + ".resources"

    let matchedName =
        match Array.tryFind ((=) exactName) manifestNames with
        | Some name -> name
        | None ->
            let suffix = "." + exactName

            match
                manifestNames
                |> Array.filter(fun name -> name.EndsWith(suffix, StringComparison.Ordinal))
            with
            | [||] -> exactName
            | [| name |] -> name
            | _ -> invalidOp(sprintf "Multiple manifest resources match '%s' in assembly '%s'." resourceName assembly.FullName)

    let resourceName =
        matchedName.Substring(0, matchedName.Length - ".resources".Length)

    let resourceMan =
        resourceManCache.GetOrAdd((resourceName, assembly), (fun _ -> ResourceManager(resourceName, assembly)))

    downcast (resourceMan.GetObject key)
