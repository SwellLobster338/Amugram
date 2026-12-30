$ErrorActionPreference='Stop'
foreach($resource in @('Resources','Additional')) {
    [xml]$document=[IO.File]::ReadAllText((Join-Path $PSScriptRoot "../../Amugram/Strings/ru/$resource.resw"))
    foreach($item in $document.root.data) {
        $key=if($resource -eq 'Resources'){$item.GetAttribute('name')}else{"$resource."+$item.GetAttribute('name')}
        [Amugram.Services.LocaleService]::Current.Values[$key]=$item.SelectSingleNode('value').InnerText
    }
}
