module FSharp.Configuration.YamlConfigTypeProvider

#nowarn "57"
#nowarn "25"

open System.Reflection
open System
open System.IO
open System.Collections.Generic

open Microsoft.FSharp.Quotations

open YamlDotNet.Serialization

open ProviderImplementation.ProvidedTypes
open ProviderImplementation.ProvidedTypes.UncheckedQuotations
open FSharp.Configuration.Helper
open FSharp.Configuration.Yaml

module private TypesFactory =
    open Parser

    type Scalar with

        member x.ToExpr() =
            match x with
            | Int x -> Expr.Value x
            | Int64 x -> Expr.Value x
            | String x -> Expr.Value x
            | Bool x -> Expr.Value x
            | Float x -> Expr.Value x
            | TimeSpan x ->
                let parse = typeof<TimeSpan>.GetMethod("Parse", [| typeof<string> |])
                Expr.Call(parse, [ Expr.Value(x.ToString()) ])
            | Uri x ->
                let ctr = typeof<Uri>.GetConstructor [| typeof<string> |]
                Expr.NewObject(ctr, [ Expr.Value x.OriginalString ])
            | Guid x ->
                let parse = typeof<Guid>.GetMethod("Parse", [| typeof<string> |])
                Expr.Call(parse, [ Expr.Value(x.ToString()) ])

    type T =
        {
            MainType: Type option
            Types: MemberInfo list
            Init: Expr -> Expr
            /// Applies another YAML sample of this key: sets members on `me`, or (list elements) evaluates to the element value.
            Assign: Expr -> Node -> Expr
        }

    let private sequential(exprs: Expr list) =
        match exprs with
        | [] -> Expr.Value(())
        | _ -> exprs |> List.reduce(fun acc expr -> Expr.Sequential(acc, expr))

    /// Keys missing from the inferred schema are skipped, like LoadText does.
    let private assignMap (schema: (string * T) list) (me: Expr) (values: (string * Node) list) =
        values
        |> List.choose(fun (name, node) ->
            schema
            |> List.tryFind(fun (key, _) -> key = name)
            |> Option.map(fun (_, t) -> t.Assign me node))
        |> sequential

    let private generateChangedEvent =
        let eventType = typeof<EventHandler>
        let delegateType = typeof<Delegate>

        let combineMethod =
            delegateType.GetMethod("Combine", [| delegateType; delegateType |])

        let removeMethod =
            delegateType.GetMethod("Remove", [| delegateType; delegateType |])

        fun () ->
            let eventField = ProvidedField("_changed", eventType)

            let changeEvent m me v =
                let current = Expr.Coerce(Expr.FieldGetUnchecked(me, eventField), delegateType)
                let other = Expr.Coerce(v, delegateType)
                Expr.Coerce(Expr.Call(m, [ current; other ]), eventType)

            let adder = changeEvent combineMethod
            let remover = changeEvent removeMethod

            let event =
                ProvidedEvent(
                    "Changed",
                    eventType,
                    adderCode = (fun [ me; v ] -> Expr.FieldSetUnchecked(me, eventField, adder me v)),
                    removerCode = (fun [ me; v ] -> Expr.FieldSetUnchecked(me, eventField, remover me v))
                )

            eventField, event

    let rec transform readOnly name (node: Node) =
        match name, node with
        | Some name, Scalar x -> transformScalar readOnly name x
        | _, Map m -> transformMap readOnly name m
        | Some name, List l -> transformList readOnly name true l
        | None, _ -> failwithf "Only Maps are allowed at the root level."

    and transformScalar readOnly name (node: Scalar) =
        let rawType = node.UnderlyingType
        let field = ProvidedField("_" + name, rawType)
        field.SetFieldAttributes(FieldAttributes.Assembly)

        let prop =
            if readOnly then
                ProvidedProperty(name, rawType, isStatic = false, getterCode = (fun [ me ] -> Expr.FieldGetUnchecked(me, field)))
            else
                ProvidedProperty(
                    name,
                    rawType,
                    isStatic = false,
                    getterCode = (fun [ me ] -> Expr.FieldGetUnchecked(me, field)),
                    setterCode = (fun [ me; v ] -> Expr.FieldSetUnchecked(me, field, v))
                )

        let valueExpr(value: Scalar) =
            if value.UnderlyingType = rawType then
                value.ToExpr()
            elif rawType = typeof<string> then
                Expr.Value(string value.BoxedValue)
            else
                match value with
                | Int x when rawType = typeof<int64> -> Expr.Value(int64 x)
                | _ -> failwithf "Cannot assign value of type %s to field of %s: %s." value.UnderlyingType.Name name rawType.Name

        {
            MainType = Some rawType
            Types = [ field :> MemberInfo; prop :> MemberInfo ]
            Init = fun me -> Expr.FieldSetUnchecked(me, field, node.ToExpr())
            Assign =
                fun me node ->
                    match node with
                    | Scalar value -> Expr.FieldSetUnchecked(me, field, valueExpr value)
                    | other -> failwithf "Cannot assign %A to %s." other name
        }

    and transformList readOnly name generateField (children: Node list) =
        let elements =
            children
            |> List.map(function
                | Scalar x ->
                    Some
                        {
                            MainType = Some x.UnderlyingType
                            Types = []
                            Init = fun _ -> x.ToExpr()
                            Assign =
                                fun _ node ->
                                    match node with
                                    | Scalar value when value.UnderlyingType = x.UnderlyingType -> value.ToExpr()
                                    | other -> failwithf "Cannot assign %A to %s." other name
                        }
                | Map _ -> None
                | List l -> Some(transformList readOnly (name + "_Items") false l))

        let elements, elementType, assignElement =
            match
                elements
                |> List.map(Option.bind(fun x -> x.MainType))
                |> Seq.groupBy id
                |> Seq.map fst
                |> Seq.toList
            with
            | [ Some ty ] ->
                let elements = elements |> List.choose id
                elements, ty, (List.head elements).Assign
            | [] ->
                // An empty sample has no element type to infer, so fall back to obj (see https://github.com/fsprojects/FSharp.Configuration/issues/121).
                let assignElement _ node =
                    match node with
                    | Scalar value -> Expr.Coerce(value.ToExpr(), typeof<obj>)
                    | other -> failwithf "Cannot assign %A to %s." other name

                [], typeof<obj>, assignElement
            | [ None ] ->
                // Sequence of maps: https://github.com/fsprojects/FSharp.Configuration/issues/51
                // TODOL Construct the type from all the elements (instead of only the first entry)
                let headChildren =
                    match children |> Seq.head with
                    | Map m -> m
                    | _ -> failwith "expected a sequence of maps."

                let childTypes, childInits, schema = foldChildren readOnly headChildren
                let eventField, event = generateChangedEvent()

                let mapTy =
                    ProvidedTypeDefinition(
                        name + "_Item_Type",
                        Some typeof<obj>,
                        hideObjectMethods = true,
                        isErased = false,
                        SuppressRelocation = false
                    )

                let ctr = ProvidedConstructor([], invokeCode = (fun [ me ] -> childInits me))
                mapTy.AddMembers childTypes
                mapTy.AddMember ctr
                mapTy.AddMember eventField
                mapTy.AddMember event

                let assignItem _ node =
                    match node with
                    | Map m ->
                        let item = Var("item", mapTy)
                        Expr.Let(item, Expr.NewObject(ctr, []), Expr.Sequential(assignMap schema (Expr.Var item) m, Expr.Var item))
                    | other -> failwithf "Cannot assign %A to %s." other name

                let elements =
                    children
                    |> List.mapi(fun index child ->
                        {
                            MainType = Some(mapTy :> _)
                            Types = if index = 0 then [ mapTy :> MemberInfo ] else []
                            Init =
                                if index = 0 then
                                    (fun _ -> Expr.NewObject(ctr, []))
                                else
                                    (fun me -> assignItem me child)
                            Assign = assignItem
                        })

                elements, mapTy :> _, assignItem
            | types ->
                failwithf
                    "List cannot contain elements of heterogeneous types (attempt to mix types: %A)."
                    (types |> List.map(Option.map(fun x -> x.Name)))

        let propType =
            ProvidedTypeBuilder.MakeGenericType(typedefof<IList<_>>, [ elementType ])

        let ctrType =
            ProvidedTypeBuilder.MakeGenericType(typedefof<seq<_>>, [ elementType ])

        let listCtr =
            let meth = typeof<Helper>.GetMethod("CreateResizeArray")
            ProvidedTypeBuilder.MakeGenericMethod(meth, [ elementType ])

        let childTypes = elements |> List.collect(fun x -> x.Types)

        let makeList ty (items: Expr list) =
            Expr.Coerce(Expr.CallUnchecked(listCtr, [ Expr.Coerce(Expr.NewArray(elementType, items), ctrType) ]), ty)

        let initValue ty me =
            makeList ty (elements |> List.map(fun x -> x.Init me))

        let assignValue ty me node =
            match node with
            | List items -> makeList ty (items |> List.map(assignElement me))
            | other -> failwithf "Cannot assign %A to %s." other name

        if generateField then
            let fieldType =
                ProvidedTypeBuilder.MakeGenericType(typedefof<ResizeArray<_>>, [ elementType ])

            let field = ProvidedField("_" + name, fieldType)
            field.SetFieldAttributes(FieldAttributes.Assembly)

            let prop =
                if readOnly then
                    ProvidedProperty(
                        name,
                        propType,
                        isStatic = false,
                        getterCode = (fun [ me ] -> Expr.Coerce(Expr.FieldGetUnchecked(me, field), propType))
                    )
                else
                    ProvidedProperty(
                        name,
                        propType,
                        isStatic = false,
                        getterCode = (fun [ me ] -> Expr.Coerce(Expr.FieldGetUnchecked(me, field), propType)),
                        setterCode =
                            (fun [ me; v ] ->
                                Expr.FieldSetUnchecked(me, field, Expr.Coerce(Expr.CallUnchecked(listCtr, [ Expr.Coerce(v, ctrType) ]), fieldType)))
                    )

            {
                MainType = Some fieldType
                Types = childTypes @ [ field :> MemberInfo; prop :> MemberInfo ]
                Init = fun me -> Expr.FieldSetUnchecked(me, field, initValue fieldType me)
                Assign = fun me node -> Expr.FieldSetUnchecked(me, field, assignValue fieldType me node)
            }
        else
            {
                MainType = Some propType
                Types = childTypes
                Init = initValue propType
                Assign = assignValue propType
            }

    and foldChildren readOnly (children: (string * Node) list) =
        let schema =
            children
            |> List.map(fun (name, node) -> name, transform readOnly (Some name) node)

        let childTypes = schema |> List.collect(fun (_, t) -> t.Types)
        let childInits = schema |> List.map(fun (_, t) -> t.Init)

        let affinedChildInits me =
            childInits
            |> List.fold (fun acc expr -> expr me :: acc) []
            |> List.reduce(fun res expr -> Expr.Sequential(res, expr))

        childTypes, affinedChildInits, schema

    and transformMap readOnly name (children: (string * Node) list) =
        let childTypes, childInits, schema = foldChildren readOnly children
        let eventField, event = generateChangedEvent()

        match name with
        | Some name ->
            let mapTy =
                ProvidedTypeDefinition(name + "_Type", Some typeof<obj>, hideObjectMethods = true, isErased = false, SuppressRelocation = false)

            let ctr = ProvidedConstructor([], invokeCode = (fun [ me ] -> childInits me))
            mapTy.AddMembers childTypes
            mapTy.AddMember ctr
            mapTy.AddMember eventField
            mapTy.AddMember event

            let field = ProvidedField("_" + name, mapTy)
            field.SetFieldAttributes(FieldAttributes.Assembly)

            let prop =
                ProvidedProperty(name, mapTy, isStatic = false, getterCode = (fun [ me ] -> Expr.FieldGetUnchecked(me, field)))

            {
                MainType = Some(mapTy :> _)
                Types = [ mapTy :> MemberInfo; field :> MemberInfo; prop :> MemberInfo ]
                Init = fun me -> Expr.FieldSetUnchecked(me, field, Expr.NewObject(ctr, []))
                Assign =
                    fun me node ->
                        match node with
                        | Map m -> assignMap schema (Expr.FieldGetUnchecked(me, field)) m
                        | other -> failwithf "Cannot assign %A to %s." other name
            }
        | None ->
            {
                MainType = None
                Types = [ eventField :> MemberInfo; event :> MemberInfo ] @ childTypes
                Init = childInits
                Assign =
                    fun me node ->
                        match node with
                        | Map m -> assignMap schema me m
                        | other -> failwithf "Cannot assign %A to %s." other "root"
            }


let internal typedYamlConfig(context: Context) =
    try
        let baseTy = typeof<Root>

        let asm = Assembly.GetExecutingAssembly()

        let yamlConfig =
            ProvidedTypeDefinition(asm, rootNamespace, "YamlConfig", Some baseTy, isErased = false)

        let staticParams =
            [
                ProvidedStaticParameter("FilePath", typeof<string>, "")
                ProvidedStaticParameter("ReadOnly", typeof<bool>, false)
                ProvidedStaticParameter("YamlText", typeof<string>, "")
                ProvidedStaticParameter("InferTypesFromStrings", typeof<bool>, true)
            ]

        yamlConfig.AddXmlDoc
            """<summary>Statically typed YAML config.</summary>
               <param name='FilePath'>Path to YAML file.</param>
               <param name='ReadOnly'>Whether the resulting properties will be read-only or not.</param>
               <param name='YamlText'>Yaml as text. Mutually exclusive with FilePath parameter.</param>"""

        yamlConfig.DefineStaticParameters(
            parameters = staticParams,
            instantiationFunction =
                fun typeName paramValues ->
                    let createTy yaml readOnly inferTypesFromStrings =
                        let myAssem = ProvidedAssembly()

                        let ty =
                            ProvidedTypeDefinition(myAssem, rootNamespace, typeName, Some baseTy, isErased = false, hideObjectMethods = true)

                        let types =
                            TypesFactory.transform readOnly None (Parser.parse inferTypesFromStrings yaml)

                        let ctr = ProvidedConstructor([], invokeCode = fun (me :: _) -> types.Init me)

                        let baseCtor =
                            baseTy.GetConstructor(BindingFlags.Public ||| BindingFlags.Instance, null, [| typeof<bool> |], null)

                        ctr.BaseConstructorCall <- fun [ me ] -> baseCtor, [ me; Expr.Value inferTypesFromStrings ]
                        ty.AddMembers(ctr :> MemberInfo :: types.Types)
                        myAssem.AddTypes [ ty ]
                        ty

                    match paramValues with
                    | [| :? string as filePath; :? bool as readOnly; :? string as yamlText; :? bool as inferTypesFromStrings |] ->
                        match filePath, yamlText with
                        | "", "" -> failwith "You must specify either FilePath or YamlText parameter."
                        | "", yamlText -> createTy yamlText readOnly inferTypesFromStrings
                        | filePath, _ ->
                            let filePath = findConfigFile context.ResolutionFolder filePath
                            context.WatchFile filePath
                            createTy (File.ReadAllText filePath) readOnly inferTypesFromStrings
                    | _ -> failwith "Wrong parameters"

        )

        yamlConfig
    with ex ->
        debug "Error in YamlProvider: %s\n\t%s" ex.Message ex.StackTrace
        reraise()
