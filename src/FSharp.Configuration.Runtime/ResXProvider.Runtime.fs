module FSharp.Configuration.ResX

open System
open System.Reflection
open System.Resources
open System.Collections.Concurrent

let resourceManCache = ConcurrentDictionary<string * Assembly, ResourceManager>()

let readValue resourceName (assembly: Assembly) key =
    let suffix = "." + resourceName + ".resources"

    let resourceName =
        assembly.GetManifestResourceNames()
        |> Array.tryFind(fun name ->
            name = resourceName + ".resources"
            || name.EndsWith(suffix, StringComparison.Ordinal))
        |> Option.map(fun name -> name.Substring(0, name.Length - ".resources".Length))
        |> Option.defaultValue resourceName

    let resourceMan =
        resourceManCache.GetOrAdd((resourceName, assembly), (fun _ -> ResourceManager(resourceName, assembly)))

    downcast (resourceMan.GetObject key)
