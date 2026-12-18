module FSharp.Configuration.ResX

open System
open System.Reflection
open System.Resources
open System.Collections.Concurrent
open System.Runtime.CompilerServices

let resourceManCache = ConcurrentDictionary<string * Assembly, ResourceManager>()

let private resolvedNameCache =
    ConditionalWeakTable<Assembly, ConcurrentDictionary<string, string>>()

let private resolveResourceName (resourceName: string) (assembly: Assembly) =
    let manifestNames = assembly.GetManifestResourceNames()
    let exactName = resourceName + ".resources"

    let matchedName =
        match Array.tryFind ((=) exactName) manifestNames with
        | Some name -> Some name
        | None ->
            let suffix = "." + exactName

            match
                manifestNames
                |> Array.filter(fun name -> name.EndsWith(suffix, StringComparison.Ordinal))
            with
            | [||] -> None
            | [| name |] -> Some name
            | _ -> invalidOp(sprintf "Multiple manifest resources match '%s' in assembly '%s'." resourceName assembly.FullName)

    matchedName
    |> Option.map(fun name -> name.Substring(0, name.Length - ".resources".Length))

let readValue resourceName (assembly: Assembly) key =
    let resourceName = if isNull resourceName then String.Empty else resourceName

    let assemblyCache =
        resolvedNameCache.GetValue(assembly, fun _ -> ConcurrentDictionary())

    let resourceName =
        match assemblyCache.TryGetValue resourceName with
        | true, resolvedName -> resolvedName
        | false, _ ->
            match resolveResourceName resourceName assembly with
            | Some resolvedName -> assemblyCache.GetOrAdd(resourceName, resolvedName)
            | None -> resourceName

    let resourceMan =
        resourceManCache.GetOrAdd((resourceName, assembly), (fun _ -> ResourceManager(resourceName, assembly)))

    downcast (resourceMan.GetObject key)
