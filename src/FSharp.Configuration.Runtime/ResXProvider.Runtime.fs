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

/// Detects assemblies emitted for F# scripts, which never contain embedded resources: those of F# Interactive itself,
/// and the in-memory ones the type provider SDK emits for provided types, whose module is always named "MainModule".
/// The module of a compiled assembly is named after its file, even when the assembly is loaded from bytes.
let private isScriptAssembly(assembly: Assembly) =
    assembly.GetName().Name.StartsWith("FSI-ASSEMBLY", StringComparison.Ordinal)
    || (not assembly.IsDynamic
        && String.IsNullOrEmpty assembly.Location
        && assembly.ManifestModule.ScopeName = "MainModule")

let readValue resourceName (assembly: Assembly) key =
    let resourceName = if isNull resourceName then String.Empty else resourceName

    let assemblyCache =
        resolvedNameCache.GetValue(assembly, fun _ -> ConcurrentDictionary())

    let resourceName =
        match assemblyCache.TryGetValue resourceName with
        | true, resolvedName -> resolvedName
        | false, _ ->
            // Checked first because dynamic assemblies can throw when their manifest resources are listed.
            if isScriptAssembly assembly then
                raise
                <| NotSupportedException(
                    sprintf
                        "Cannot read resource '%s': ResXProvider is not supported in F# scripts, because they have no embedded resources. Declare the provided type in a compiled project and reference its DLL from the script."
                        resourceName
                )

            match resolveResourceName resourceName assembly with
            | Some resolvedName -> assemblyCache.GetOrAdd(resourceName, resolvedName)
            | None -> resourceName

    let resourceMan =
        resourceManCache.GetOrAdd((resourceName, assembly), (fun _ -> ResourceManager(resourceName, assembly)))

    downcast (resourceMan.GetObject key)
