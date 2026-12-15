module FSharp.Configuration.Tests.YamlTests

open FSharp.Configuration
open System
open System.IO
open Expecto

type Settings = YamlConfig<"Settings.yaml">

let private assertFilesAreEqual expected actual =
    let read file =
        (File.ReadAllText file).Replace("\r\n", "\n")

    Expect.equal (read expected) (read actual) "files"

type private Listener(event: IEvent<EventHandler, _>) =
    let events = ref 0
    do event.Add(fun _ -> incr events)
    member __.Events = !events

let private getPath fileName =
    Path.Combine(__SOURCE_DIRECTORY__, fileName)

[<Tests>]
let tests =
    testList
        "Yaml Config Provider tests"
        [
            testCase "Can return a string from the settings file" (fun _ ->
                let settings = Settings()
                Expect.equal settings.DB.ConnectionString "Data Source=server1;Initial Catalog=Database1;Integrated Security=SSPI;" "value")

            testCase "Can return an int from the settings file" (fun _ ->
                let settings = Settings()
                Expect.equal settings.DB.NumberOfDeadlockRepeats 5 "value")

            testCase "Can return an int64 from the settings file" (fun _ ->
                let settings = Settings()
                Expect.equal settings.DB.Id 21474836470L "value")

            testCase "Can return an double from the settings file" (fun _ ->
                let settings = Settings()
                Expect.equal settings.JustStuff.SomeDoubleValue 0.5 "value")

            testCase "Can return a TimeSpan from the settings file" (fun _ ->
                let settings = Settings()
                Expect.equal settings.DB.DefaultTimeout (TimeSpan.FromMinutes 5.0) "value")

            testCase "Can return a guid from the settings file" (fun _ ->
                let settings = Settings()
                Expect.equal settings.JustStuff.SomeGuid (Guid.Parse "{7B7EB384-FEBA-4409-B560-66FF63F1E8D0}") "value")

            testCase "Can return a different guid from the settings file" (fun _ ->
                let settings = Settings()
                Expect.equal settings.JustStuff.DifferentGuid (Guid.Parse "9d165087-9b74-4313-ab90-89be897d3d93") "value")

            testCase "Can return a list from the settings file" (fun _ ->
                let settings = Settings()
                Expect.equal settings.Mail.ErrorNotificationRecipients.Count 2 "value"
                Expect.equal settings.Mail.ErrorNotificationRecipients.[0] "user1@sample.com" "value"
                Expect.equal settings.Mail.ErrorNotificationRecipients.[1] "user2@sample.com" "value")

            testCase "Can write to a string in the settings file" (fun _ ->
                let settings = Settings()
                settings.DB.ConnectionString <- "Data Source=server2"
                Expect.equal settings.DB.ConnectionString "Data Source=server2" "value")

            testCase "Can write to an int in the settings file" (fun _ ->
                let settings = Settings()
                settings.DB.NumberOfDeadlockRepeats <- 6
                Expect.equal settings.DB.NumberOfDeadlockRepeats 6 "value")

            testCase "Can write to an double in the settings file" (fun _ ->
                let settings = Settings()
                settings.JustStuff.SomeDoubleValue <- 0.5
                Expect.equal settings.JustStuff.SomeDoubleValue 0.5 "value")

            testCase "Can write to a guid in the settings file" (fun _ ->
                let settings = Settings()
                let guid = Guid.NewGuid()
                settings.JustStuff.SomeGuid <- guid
                Expect.equal settings.JustStuff.SomeGuid guid "value")

            testCase "Can save a settings file to a specified location" (fun _ ->
                let settings = Settings()
                settings.DB.NumberOfDeadlockRepeats <- 11
                settings.DB.DefaultTimeout <- System.TimeSpan.FromMinutes 6.
                settings.JustStuff.SomeDoubleValue <- 0.5
                let tempFile = Path.GetTempFileName()
                settings.Save tempFile
                assertFilesAreEqual tempFile (getPath "Settings2.yaml"))

            testCase "Whole-number float values are saved with a decimal point and can be loaded back" (fun _ ->
                let settings = Settings()
                settings.JustStuff.SomeDoubleValue <- 1.0
                let text = settings.ToString()
                Expect.stringContains text "SomeDoubleValue: 1.0" "float keeps its decimal point"
                let reloaded = Settings()
                reloaded.LoadText text
                Expect.equal reloaded.JustStuff.SomeDoubleValue 1.0 "round-trips")

            testCase "Non-finite float values are saved and can be loaded back" (fun _ ->
                let values =
                    [
                        Double.NaN, ".nan"
                        Double.PositiveInfinity, ".inf"
                        Double.NegativeInfinity, "-.inf"
                    ]

                for value, literal in values do
                    let settings = Settings()
                    settings.JustStuff.SomeDoubleValue <- value
                    let text = settings.ToString()
                    Expect.stringContains text ("SomeDoubleValue: " + literal) "non-finite float uses YAML literal"

                    let reloaded = Settings()
                    reloaded.LoadText text

                    if Double.IsNaN value then
                        Expect.isTrue (Double.IsNaN reloaded.JustStuff.SomeDoubleValue) "NaN round-trips"
                    else
                        Expect.equal reloaded.JustStuff.SomeDoubleValue value "infinity round-trips")

            testCase "Can save settings to the file it was loaded from last time" (fun _ ->
                let settings = Settings()
                let tempFile = Path.GetTempFileName()

                try
                    File.Copy(getPath "Settings.yaml", tempFile, overwrite = true)
                    settings.Load tempFile
                    settings.DB.NumberOfDeadlockRepeats <- 11
                    settings.DB.DefaultTimeout <- System.TimeSpan.FromMinutes 6.
                    settings.Save()
                    assertFilesAreEqual tempFile (getPath "Settings2.yaml")
                finally
                    File.Delete tempFile)

            testCase "Throws exception during saving if it was not loaded from a file and location is not specified" (fun _ ->
                let settings = Settings()
                Expect.throwsT<InvalidOperationException> (fun () -> settings.Save()) "throws")

            testCase "Loading a non-existent file gives up after a bounded number of retries" (fun _ ->
                let settings = Settings()

                let missing =
                    Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing.yaml")

                let rec isFileNotFound(e: exn) =
                    match e with
                    | :? FileNotFoundException -> true
                    | :? AggregateException as a -> a.InnerExceptions |> Seq.exists isFileNotFound
                    | _ -> false

                let load =
                    System.Threading.Tasks.Task.Run(fun () -> Expect.throwsC (fun () -> settings.Load missing) id)

                Expect.isTrue (load.Wait(TimeSpan.FromSeconds 15.)) "Load should terminate within 15 seconds"
                let ex = load.Result
                Expect.isTrue (isFileNotFound ex) (sprintf "expected FileNotFoundException but got %O" ex))

            testCase "Can loads full settings" (fun _ ->
                let settings = Settings()

                settings.LoadText
                    """
        Mail:
          Smtp:
            Host: smtp.sample.com*
            Port: 4430
            User: user1*
            Password: pass1*
          Pop3:
            Host: pop3.sample.com*
            Port: 3310
            User: user2*
            Password: pass2*
            CheckPeriod: 00:02:00
          ErrorNotificationRecipients:
            - user1@sample.com*
            - user2@sample.com*
            - user3@sample.com
        DB:
          ConnectionString: Data Source=server1;Initial Catalog=Database1;Integrated Security=SSPI;*
          NumberOfDeadlockRepeats: 50
          DefaultTimeout: 00:06:00
        """

                Expect.equal settings.Mail.Smtp.Host "smtp.sample.com*" "value"
                Expect.equal settings.Mail.Smtp.Port 4430 "value"
                Expect.equal settings.Mail.Smtp.User "user1*" "value"
                Expect.equal settings.Mail.Smtp.Password "pass1*" "value"

                Expect.equal settings.Mail.Pop3.Host "pop3.sample.com*" "value"
                Expect.equal settings.Mail.Pop3.Port 3310 "value"
                Expect.equal settings.Mail.Pop3.User "user2*" "value"
                Expect.equal settings.Mail.Pop3.Password "pass2*" "value"
                Expect.equal settings.Mail.Pop3.CheckPeriod (TimeSpan.FromMinutes 2.0) "value"

                Expect.equal
                    (List.ofSeq settings.Mail.ErrorNotificationRecipients)
                    [ "user1@sample.com*"; "user2@sample.com*"; "user3@sample.com" ]
                    "value"

                Expect.equal settings.DB.ConnectionString "Data Source=server1;Initial Catalog=Database1;Integrated Security=SSPI;*" "value"
                Expect.equal settings.DB.NumberOfDeadlockRepeats 50 "value"
                Expect.equal settings.DB.DefaultTimeout (TimeSpan.FromMinutes 6.0) "value")

            testCase "Can load partial settings" (fun _ ->
                let settings = Settings()

                settings.LoadText
                    """
        Mail:
          Smtp:
            Port: 4430
          Pop3:
            CheckPeriod: 00:02:00
          ErrorNotificationRecipients:
            - user1@sample.com*
            - user2@sample.com*
            - user3@sample.com
        """

                Expect.equal settings.Mail.Smtp.Host "smtp.sample.com" "value"
                Expect.equal settings.Mail.Smtp.Port 4430 "value"
                Expect.equal settings.Mail.Smtp.User "user1" "value"
                Expect.equal settings.Mail.Smtp.Password "pass1" "value"

                Expect.equal settings.Mail.Pop3.Host "pop3.sample.com" "value"
                Expect.equal settings.Mail.Pop3.Port 331 "value"
                Expect.equal settings.Mail.Pop3.User "user2" "value"
                Expect.equal settings.Mail.Pop3.Password "pass2" "value"
                Expect.equal settings.Mail.Pop3.CheckPeriod (TimeSpan.FromMinutes 2.0) "value"

                Expect.sequenceEqual
                    settings.Mail.ErrorNotificationRecipients
                    [ "user1@sample.com*"; "user2@sample.com*"; "user3@sample.com" ]
                    "value"

                Expect.equal settings.DB.ConnectionString "Data Source=server1;Initial Catalog=Database1;Integrated Security=SSPI;" "value"
                Expect.equal settings.DB.NumberOfDeadlockRepeats 5 "value"
                Expect.equal settings.DB.DefaultTimeout (TimeSpan.FromMinutes 5.0) "value")

            testCase "Can load settings containing unknown nodes" (fun _ ->
                let settings = Settings()

                settings.LoadText
                    """
        Mail:
          Smtp:
            Port: 4430
            NestedUnknown: value1
        TopLevelUnknown:
          Value: 1

        """

                Expect.equal settings.Mail.Smtp.Port 4430 "value")

            testCase "Can load file and watch" (fun _ ->
                let settings = Settings()
                let tempFile = Path.GetTempFileName()

                try
                    File.Copy(getPath "Settings.yaml", tempFile, overwrite = true)
                    settings.LoadAndWatch tempFile |> ignore
                finally
                    File.Delete tempFile)

            testCase "Can load file and watch and detect errors" (fun _ ->
                let settings = Settings()
                let tempFile = Path.GetTempFileName()
                let mutable err = false
                settings.Error.Add(fun _ -> err <- true)

                try
                    File.Copy(getPath "Settings.yaml", tempFile, overwrite = true)
                    use __ = settings.LoadAndWatch tempFile
                    System.Threading.Thread.Sleep(800)
                    let f = new FileStream(tempFile, FileMode.Append)
                    let data = "<junk:>:asd:DF" |> System.Text.Encoding.ASCII.GetBytes
                    f.Write(data, 0, data.Length)
                    f.Flush()
                    f.Dispose()
                    Threading.Thread.Sleep(800)
                    Expect.isTrue err "error event raised"
                finally
                    File.Delete tempFile)

            testCase "Can load empty lists" (fun _ ->
                let settings = Settings()

                settings.LoadText
                    """
        Mail:
          ErrorNotificationRecipients: []
        """

                Expect.isEmpty settings.Mail.ErrorNotificationRecipients "value")

            testCase "Raises Changed events" (fun _ ->
                let settings = Settings()
                let rootListener = Listener(settings.Changed)
                let mailListener = Listener(settings.Mail.Changed)
                let pop3Listener = Listener(settings.Mail.Pop3.Changed)
                let smtpListener = Listener(settings.Mail.Smtp.Changed)
                let dbListener = Listener(settings.DB.Changed)

                settings.LoadText
                    """
        Mail:
          Pop3:
            CheckPeriod: 00:02:00
        """

                Expect.sequenceEqual
                    [
                        rootListener.Events
                        mailListener.Events
                        pop3Listener.Events
                        smtpListener.Events
                        dbListener.Events
                    ]
                    [ 1; 1; 1; 0; 0 ]
                    "value")

            testCase "Does not raise duplicates of parent Changed events even though several children changed" (fun _ ->
                let settings = Settings()
                let rootListener = Listener settings.Changed
                let mailListener = Listener settings.Mail.Changed
                let pop3Listener = Listener settings.Mail.Pop3.Changed
                let smtpListener = Listener settings.Mail.Smtp.Changed

                settings.LoadText
                    """
        Mail:
          Smtp:
            Port: 4430
          Pop3:
            CheckPeriod: 00:02:00
        """

                Expect.sequenceEqual
                    [
                        rootListener.Events
                        mailListener.Events
                        pop3Listener.Events
                        smtpListener.Events
                    ]
                    [ 1; 1; 1; 1 ]
                    "value")
        ]

type Lists = YamlConfig<"Lists.yaml">

[<Tests>]
let listTests =
    testList
        "Yaml Config Provider tests - lists"
        (Seq.toList
         <| testFixture
             (fun f () -> f(Lists()))
             [
                 "Can load sequence of maps (single item)",
                 fun settings ->
                     settings.LoadText
                         """
            items:
                - part_no:   Test
                  descrip:   Some description
                  price:     347
                  quantity:  14
            """

                     Expect.equal settings.items.Count 1 "value"
                     Expect.equal settings.items.[0].part_no "Test" "value"
                     Expect.equal settings.items.[0].descrip "Some description" "value"
                     Expect.equal settings.items.[0].quantity 14 "value"

                 "Can load sequence of maps (multiple items)",
                 fun settings ->
                     settings.LoadText
                         """
            items:
                - part_no:   Test
                  descrip:   Some description
                  price:     347
                  quantity:  14
                - part_no:   A4786
                  descrip:   Water Bucket (Filled)
                  price:     147
                  quantity:  4

                - part_no:   E1628
                  descrip:   High Heeled "Ruby" Slippers
                  size:      8
                  price:     10027
                  quantity:  1
            """

                     Expect.equal settings.items.Count 3 "value"
                     Expect.equal settings.items.[0].part_no "Test" "value"
                     Expect.equal settings.items.[0].descrip "Some description" "value"
                     Expect.equal settings.items.[0].quantity 14 "value"

                     Expect.equal settings.items.[2].part_no "E1628" "value"
                     Expect.equal settings.items.[2].descrip "High Heeled \"Ruby\" Slippers" "value"
                     Expect.equal settings.items.[2].quantity 1 "value"

                 "Can load nested lists",
                 fun settings ->
                     settings.LoadText
                         """
            Fix82:
              id: "myApp"
              constraints:
                -
                  - "attribute"
                  - "OPERATOR"
                  - "value"
                -
                  - "field"
                  - "OP"
              labels:
                environment: "staging"
            """

                     Expect.equal settings.Fix82.constraints.Count 2 "value"
                     Expect.equal settings.Fix82.constraints.[0].Count 3 "value"
                     Expect.equal settings.Fix82.constraints.[0].[0] "attribute" "value"
                     Expect.equal settings.Fix82.constraints.[0].[1] "OPERATOR" "value"
                     Expect.equal settings.Fix82.constraints.[0].[2] "value" "value"
                     Expect.equal settings.Fix82.constraints.[1].Count 2 "value"
                     Expect.equal settings.Fix82.constraints.[1].[0] "field" "value"
                     Expect.equal settings.Fix82.constraints.[1].[1] "OP" "value"

             //"Check that list defaults are OK", fun settings ->
             //    Expect.equal settings.items.Count 2 "value"
             //    Expect.equal settings.Archive.Count 3 "value"
             ])

type NumericKeys =
    YamlConfig<
        YamlText="""
            1: 10
            2: 20
            3a: foo
            """
     >

type MixedTypes =
    YamlConfig<
        YamlText="""
Items:
    - Item: asdf
    - Item: http://fsharp.org
    - Item: 14
"""
     >

type EmptyNestedList =
    YamlConfig<
        YamlText="""
endpoints:
  - name: first
    api_key: []
"""
     >

type EmptyNestedListWithValues =
    YamlConfig<
        YamlText="""
endpoints:
  - name: first
    api_key: []
  - name: second
    api_key: [1, two]
"""
     >

type CommaSeparatedNumbers =
    YamlConfig<
        YamlText="""
Numbers: 1,2,3,5,6,7,8,9,10
"""
     >

type HexStringsAndGuids =
    YamlConfig<
        YamlText="""
HexString: 77a66425d680d2925eb032ef6bcd1111
HyphenatedGuid: 9d165087-9b74-4313-ab90-89be897d3d93
"""
     >

type MapListDefaults =
    YamlConfig<
        YamlText="""
items:
  - Name: first
    Value: 1
    Nested:
      Label: nested-first
      Values:
        - 2
        - 3
    Groups:
      - - Name: group-first
          Values: [2, 3]
  - Name: second
    Value: 2
    Nested:
      Label: nested-second
      Values:
        - 3
        - 2
    Groups:
      - - Name: group-second
          Values: [3, 2]
"""
     >

type ReadOnlyMapListDefaults =
    YamlConfig<
        YamlText="""
items:
  - Name: first
    Value: 1
    Nested:
      Label: nested-first
      Values:
        - 2
        - 3
    Groups:
      - - Name: group-first
          Values: [2, 3]
  - Name: second
    Value: 2
    Nested:
      Label: nested-second
      Values:
        - 3
        - 2
    Groups:
      - - Name: group-second
          Values: [3, 2]
""",
        ReadOnly=true
     >

type MapListEntryOverrides =
    YamlConfig<
        YamlText="""
items:
  - Name: first
    Value: 1
    Url: https://example.com/#first
    Nested:
      Values: [2]
  - Name: second
    Url: https://example.com/#second
    Nested:
      Values: []
    Extra:
      Name: shadow
"""
     >

[<Tests>]
let mapListDefaultTests =
    testList
        "Yaml Config Provider tests - map list defaults"
        [
            testCase "default map lists initialize every item and its nested values"
            <| fun _ ->
                let settings = MapListDefaults()
                Expect.equal settings.items.Count 2 "item count"
                Expect.equal settings.items.[0].Name "first" "first item"
                Expect.equal settings.items.[0].Value 1 "first item"
                Expect.equal settings.items.[0].Nested.Label "nested-first" "first nested map"
                Expect.equal (List.ofSeq settings.items.[0].Nested.Values) [ 2; 3 ] "first nested list"
                Expect.equal settings.items.[0].Groups.[0].[0].Name "group-first" "first nested map list"
                Expect.equal settings.items.[1].Name "second" "second item"
                Expect.equal settings.items.[1].Value 2 "second item"
                Expect.equal settings.items.[1].Nested.Label "nested-second" "second nested map"
                Expect.equal (List.ofSeq settings.items.[1].Nested.Values) [ 3; 2 ] "second nested list"
                Expect.equal settings.items.[1].Groups.[0].[0].Name "group-second" "second nested map list"
                Expect.equal (List.ofSeq settings.items.[1].Groups.[0].[0].Values) [ 3; 2 ] "second deeply nested list"

            testCase "read-only default map lists initialize every item"
            <| fun _ ->
                let settings = ReadOnlyMapListDefaults()
                Expect.equal settings.items.Count 2 "item count"
                Expect.equal settings.items.[0].Value 1 "first item"
                Expect.equal settings.items.[0].Groups.[0].[0].Name "group-first" "first nested map list"
                Expect.equal settings.items.[1].Name "second" "second item"
                Expect.equal (List.ofSeq settings.items.[1].Nested.Values) [ 3; 2 ] "second nested list"
                Expect.equal settings.items.[1].Groups.[0].[0].Name "group-second" "second nested map list"
                Expect.equal (List.ofSeq settings.items.[1].Groups.[0].[0].Values) [ 3; 2 ] "second deeply nested list"

            testCase "reload accepts empty nested map lists"
            <| fun _ ->
                let settings = MapListDefaults()
                settings.LoadText "items: [{Groups: [[]]}]"
                Expect.equal settings.items.[0].Groups.[0].Count 0 "empty nested map list"

            testCase "later map list items skip unknown keys, keep omitted defaults and assign every scalar"
            <| fun _ ->
                let settings = MapListEntryOverrides()
                Expect.equal settings.items.[1].Name "second" "unknown nested map must not overwrite the item"
                Expect.equal settings.items.[1].Url.OriginalString "https://example.com/#second" "fragment-only difference"
                Expect.equal settings.items.[1].Value 1 "omitted key keeps the first item's default"
                Expect.equal settings.items.[1].Nested.Values.Count 0 "empty nested list uses the first item's inferred type"
        ]

[<Tests>]
let guidInferenceTests =
    testList
        "Yaml Config Provider tests - guid inference"
        [
            testCase "32-digit hex string without hyphens is not inferred as a guid"
            <| fun _ ->
                let settings = HexStringsAndGuids()
                Expect.equal (box settings.HexString) (box "77a66425d680d2925eb032ef6bcd1111") "value"

            testCase "Loading a 32-digit hex value preserves an existing string property"
            <| fun _ ->
                let settings = Settings()
                settings.LoadText "DB:\n  ConnectionString: 77a66425d680d2925eb032ef6bcd1111"
                Expect.equal settings.DB.ConnectionString "77a66425d680d2925eb032ef6bcd1111" "loaded value"

            testCase "hyphenated guid is still inferred as a guid"
            <| fun _ ->
                let settings = HexStringsAndGuids()
                Expect.equal settings.HyphenatedGuid (Guid.Parse "9d165087-9b74-4313-ab90-89be897d3d93") "value"
        ]

[<Tests>]
let numericTests =
    testList
        "Yaml Config Provider - numeric tests"
        [
            testCase "Numeric map keys are OK" (fun _ ->
                let sut = NumericKeys()
                Expect.equal sut.``1`` 10 "value"
                Expect.equal sut.``2`` 20 "value"
                Expect.equal sut.``3a`` "foo" "value")

            testCase "Empty nested list in a list of maps does not fail the type provider" (fun _ ->
                let sut = EmptyNestedList()
                Expect.equal sut.endpoints.Count 1 "endpoint count"
                Expect.equal sut.endpoints.[0].name "first" "endpoint name"
                Expect.equal sut.endpoints.[0].api_key.Count 0 "empty api_key list"

                sut.LoadText
                    """
endpoints:
  - name: first
    api_key: [1, 2]
"""

                Expect.equal sut.endpoints.[0].api_key.Count 2 "reloaded api_key list")

            testCase "Design-time assignment boxes values for an empty nested list schema" (fun _ ->
                let sut = EmptyNestedListWithValues()
                let apiKeys = sut.endpoints.[1].api_key

                Expect.equal apiKeys.Count 2 "second endpoint api_key count"
                Expect.equal apiKeys.[0] (box 1) "boxed integer value"
                Expect.equal (apiKeys.[0].GetType()) typeof<int> "boxed integer type"
                Expect.equal apiKeys.[1] (box "two") "boxed string value"
                Expect.equal (apiKeys.[1].GetType()) typeof<string> "boxed string type")

            testCase "Reloading an empty object list with a map is rejected" (fun _ ->
                let sut = EmptyNestedList()

                let mixedMap =
                    """endpoints:
  - name: first
    api_key: [1, {scope: read}]"""

                let mapOnly =
                    """endpoints:
  - name: first
    api_key: [{scope: read}]"""

                Expect.throwsC (fun () -> sut.LoadText mixedMap) ignore

                Expect.throwsC (fun () -> sut.LoadText mapOnly) ignore)

            testCase "Mixed types are read as strings" (fun _ ->
                let mt = MixedTypes()

                mt.LoadText(
                    """
        Items:
            - Item: asdf
            - Item: http://fsharp.org
            - Item: 14
            """
                )

                Expect.equal mt.Items.[0].Item "asdf" "value"
                Expect.equal mt.Items.[1].Item "http://fsharp.org/" "value"
                Expect.equal mt.Items.[2].Item "14" "value")

            testCase "Comma-separated numbers are read as a string, not a number with thousands separators (#170)"
            <| fun _ ->
                let sut = CommaSeparatedNumbers()
                Expect.equal sut.Numbers "1,2,3,5,6,7,8,9,10" "value"

                let reloaded = CommaSeparatedNumbers()
                reloaded.LoadText(sut.ToString())
                Expect.equal reloaded.Numbers "1,2,3,5,6,7,8,9,10" "round-trips"
        ]
