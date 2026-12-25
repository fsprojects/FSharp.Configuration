module FSharp.Configuration.ResXProvider

open System
open System.IO
open System.Reflection
open System.Xml.Linq
open FSharp.Quotations
open ProviderImplementation.ProvidedTypes
open FSharp.Configuration.Helper

let private splitTypeName(typeName: string) =
    let mutable depth = 0
    let mutable separator = -1
    let mutable index = 0

    while separator < 0 && index < typeName.Length do
        match typeName.[index] with
        | '[' -> depth <- depth + 1
        | ']' -> depth <- depth - 1
        | ',' when depth = 0 -> separator <- index
        | _ -> ()

        index <- index + 1

    if separator < 0 then
        typeName.Trim(), None
    else
        typeName.Substring(0, separator).Trim(), Some(typeName.Substring(separator + 1).Trim())

let private expandAssemblyAlias (aliases: Map<string, string>) (typeName: string) =
    let fullName, assemblyIdentity = splitTypeName typeName

    match assemblyIdentity with
    | None -> fullName
    | Some identity ->
        let alias = identity.Split(',').[0].Trim()
        let identity = Map.tryFind alias aliases |> Option.defaultValue identity
        fullName + ", " + identity

let private fileRefTypeName(value: string) =
    let value = value.Trim()

    let pathEnd =
        if value.StartsWith("\"", StringComparison.Ordinal) then
            let quote = value.IndexOf('"', 1)

            if quote < 0 || quote + 1 >= value.Length || value.[quote + 1] <> ';' then
                invalidArg "value" "Invalid ResXFileRef value"

            quote + 1
        else
            value.IndexOf(';')

    if pathEnd < 0 then
        invalidArg "value" "Invalid ResXFileRef value"

    let typeStart = pathEnd + 1
    let typeEnd = value.IndexOf(';', typeStart)

    let typeName =
        if typeEnd < 0 then
            value.Substring(typeStart)
        else
            value.Substring(typeStart, typeEnd - typeStart)

    if String.IsNullOrWhiteSpace typeName then
        invalidArg "value" "ResXFileRef type is missing"

    typeName.Trim()

let private readFile (context: Context) (filePath: FilePath) =
    let document = XDocument.Load(filePath)

    let aliases =
        document.Root.Elements(XName.Get "assembly")
        |> Seq.choose(fun element ->
            let alias = element.Attribute(XName.Get "alias")
            let name = element.Attribute(XName.Get "name")

            if isNull alias || isNull name then
                None
            else
                Some(alias.Value, name.Value))
        |> Map.ofSeq

    document.Root.Elements(XName.Get "data")
    |> Seq.map(fun data ->
        let value =
            data.Element(XName.Get "value")
            |> Option.ofObj
            |> Option.map(fun element -> element.Value)
            |> Option.defaultValue ""

        let typeName =
            data.Attribute(XName.Get "type")
            |> Option.ofObj
            |> Option.map(fun attribute -> attribute.Value)

        let mimeType =
            data.Attribute(XName.Get "mimetype")
            |> Option.ofObj
            |> Option.map(fun attribute -> attribute.Value)

        let typeName =
            match typeName, mimeType with
            | (None, Some _) -> typeof<obj>.AssemblyQualifiedName
            | (None, None) -> typeof<string>.AssemblyQualifiedName
            | (Some name, _) when name.StartsWith("System.Resources.ResXFileRef", StringComparison.Ordinal) ->
                value |> fileRefTypeName |> expandAssemblyAlias aliases
            | (Some name, _) -> expandAssemblyAlias aliases name

        let comment =
            data.Element(XName.Get "comment")
            |> Option.ofObj
            |> Option.map(fun element -> element.Value)
            |> Option.defaultValue ""

        data.Attribute(XName.Get "name").Value, typeName, comment)
    |> Seq.toList

let private assemblyMatches (identity: string) (assembly: Assembly) =
    try
        let requested = AssemblyName(identity)
        let actual = assembly.GetName()

        let requestedToken =
            requested.GetPublicKeyToken()
            |> Option.ofObj
            |> Option.defaultValue Array.empty

        let actualToken =
            actual.GetPublicKeyToken()
            |> Option.ofObj
            |> Option.defaultValue Array.empty

        let requestedCulture =
            if isNull requested.CultureName then
                ""
            else
                requested.CultureName

        let actualCulture = if isNull actual.CultureName then "" else actual.CultureName

        String.Equals(requested.Name, actual.Name, StringComparison.OrdinalIgnoreCase)
        && (isNull requested.Version || requested.Version = actual.Version)
        && String.Equals(requestedCulture, actualCulture, StringComparison.OrdinalIgnoreCase)
        && requestedToken = actualToken
    with _ ->
        false

/// Compiler process first (core types), then the consuming project's references, else obj.
let private resolveValueType (context: Context) (typeName: string) =
    match
        (try
            Type.GetType typeName
         with _ ->
             null)
    with
    | null ->
        let fullName, assemblyIdentity = splitTypeName typeName

        context.TargetAssemblies
        |> Array.choose(fun assembly ->
            let matches =
                assemblyIdentity
                |> Option.forall(fun identity -> assemblyMatches identity assembly)

            if matches then
                assembly.GetType fullName |> Option.ofObj
            else
                None)
        |> function
            | [| ty |] -> ty
            | _ -> typeof<obj>
    | ty -> ty

/// Converts ResX entries to provided properties
let private toProperties (context: Context) (filePath: FilePath) resourceName : MemberInfo list =
    readFile context filePath
    |> List.map(fun (key, typeName, comment) ->
        let ty = resolveValueType context typeName

        let resource =
            ProvidedProperty(
                key,
                ty,
                isStatic = true,
                getterCode = fun _ -> Expr.Coerce(<@@ ResX.readValue resourceName (Assembly.GetExecutingAssembly()) key @@>, ty)
            )

        if not(String.IsNullOrEmpty comment) then
            resource.AddXmlDoc comment

        resource :> MemberInfo)

/// Creates provided type from static resource file parameter
let private createResXProvider (context: Context) typeName resourceName filePath =
    // Generative: the getters are compiled into the declaring assembly, so `GetExecutingAssembly` keeps returning
    // the assembly with the resources when a caller from another assembly is inlined.
    let assembly = ProvidedAssembly()

    let ty =
        ProvidedTypeDefinition(assembly, rootNamespace, typeName, baseType = Some typeof<obj>, isErased = false)

    ty.SetAttributes(ty.Attributes ||| TypeAttributes.Abstract ||| TypeAttributes.Sealed)
    toProperties context filePath resourceName |> Seq.iter ty.AddMember
    assembly.AddTypes [ ty ]
    ty

let inline private replace (oldChar: char) (newChar: char) (s: string) =
    s.Replace(oldChar, newChar)

let internal typedResources(context: Context) =
    try
        let resXType =
            ProvidedTypeDefinition(thisAssembly, rootNamespace, "ResXProvider", Some typeof<obj>, isErased = false)

        resXType.DefineStaticParameters(
            parameters = [ ProvidedStaticParameter("file", typeof<string>) ],
            instantiationFunction =
                fun typeName parameterValues ->
                    match parameterValues with
                    | [| :? string as resourcePath |] ->
                        let filePath = findConfigFile context.ResolutionFolder resourcePath

                        if not(File.Exists filePath) then
                            invalidArg "file" "Resource file not found"

                        let resourceName =
                            Path.ChangeExtension(resourcePath, null)
                            |> replace '\\' '.'
                            |> replace '/' '.'

                        let providedType = createResXProvider context typeName resourceName filePath
                        context.WatchFile filePath
                        providedType
                    | _ -> failwith "unexpected parameter values"
        )

        resXType
    with ex ->
        debug "Error in ResxProvider: %s\n\t%s" ex.Message ex.StackTrace
        reraise()
