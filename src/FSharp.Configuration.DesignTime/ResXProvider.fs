module FSharp.Configuration.ResXProvider

open System
open System.IO
open System.Reflection
open System.Xml.Linq
open ProviderImplementation.ProvidedTypes
open FSharp.Configuration.Helper

let private readFile (context: Context) (filePath: FilePath) =
    XDocument.Load(filePath).Root.Elements(XName.Get "data")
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
            | (Some name, _) when name.StartsWith("System.Resources.ResXFileRef", StringComparison.Ordinal) -> value.Split(';').[1]
            | (Some name, _) -> name

        let comment =
            data.Element(XName.Get "comment")
            |> Option.ofObj
            |> Option.map(fun element -> element.Value)
            |> Option.defaultValue ""

        data.Attribute(XName.Get "name").Value, typeName, comment)
    |> Seq.toList

/// Compiler process first (core types), then the consuming project's references, else obj.
let private resolveValueType (context: Context) (typeName: string) =
    match
        (try
            Type.GetType typeName
         with _ ->
             null)
    with
    | null ->
        // shortcut: generic type names are not matched and become obj; parse type args if a .resx needs them.
        let fullName = typeName.Split(',').[0].Trim()

        context.TargetAssemblies
        |> Array.tryPick(fun asm -> asm.GetType fullName |> Option.ofObj)
        |> Option.defaultValue typeof<obj>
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
                getterCode = fun _ -> <@@ ResX.readValue resourceName (Assembly.GetExecutingAssembly()) key @@>
            )

        if not(String.IsNullOrEmpty comment) then
            resource.AddXmlDoc comment

        resource :> MemberInfo)

/// Creates provided type from static resource file parameter
let private createResXProvider (context: Context) typeName resourceName filePath =
    let ty =
        ProvidedTypeDefinition(thisAssembly, rootNamespace, typeName, baseType = Some typeof<obj>)

    ty.SetAttributes(ty.Attributes ||| TypeAttributes.Abstract ||| TypeAttributes.Sealed)
    toProperties context filePath resourceName |> Seq.iter ty.AddMember
    ty

let inline private replace (oldChar: char) (newChar: char) (s: string) =
    s.Replace(oldChar, newChar)

let internal typedResources(context: Context) =
    try
        let resXType = erasedType<obj> thisAssembly rootNamespace "ResXProvider" None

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
