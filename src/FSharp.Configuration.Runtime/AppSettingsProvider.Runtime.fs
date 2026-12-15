module FSharp.Configuration.AppSettings

open FSharp.Configuration.Helper
open ProviderImplementation.ProvidedTypes
open System
open System.Configuration
open System.Collections.Generic
open System.Globalization

let mutable private exePath = Map.empty<string, string>

let setExeFilePath key filePath =
    exePath <- exePath.Add(key, filePath)

let getConfig file =
    let path = exePath

    if path.ContainsKey(file) && System.IO.File.Exists(path.[file]) then
        let selected = path.[file]

        // OpenExeConfiguration appends ".config" to its argument, so a .config file must be mapped directly.
        if System.IO.Path.GetExtension(selected).Equals(".config", StringComparison.OrdinalIgnoreCase) then
            ConfigurationManager.OpenMappedExeConfiguration(ExeConfigurationFileMap(ExeConfigFilename = selected), ConfigurationUserLevel.None)
        else
            ConfigurationManager.OpenExeConfiguration selected
    else
        ConfigurationManager.OpenExeConfiguration ConfigurationUserLevel.None

let getConfigValue(file, key) =
    let conf = getConfig file

    match conf.AppSettings.Settings.[key] with
    | null ->
        raise
        <| KeyNotFoundException(sprintf "Cannot find name %s in <appSettings> section of config file. (%s)" key conf.FilePath)
    | settings -> settings.Value

let setConfigValue(file, key, value) =
    let config = getConfig file
    config.AppSettings.Settings.[key].Value <- value
    config.Save()

let getConnectionString(file, key: string) =
    match getConfig(file).ConnectionStrings.ConnectionStrings.[key] with
    | null ->
        raise
        <| KeyNotFoundException(sprintf "Cannot find name %s in <connectionStrings> section of config file." key)
    | section -> section.ConnectionString

let setConnectionString(file, key: string, value) =
    let config = getConfig file
    config.ConnectionStrings.ConnectionStrings.[key].ConnectionString <- value
    config.Save()
