$ErrorActionPreference = 'Stop'

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '../..')
$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$designPath = Join-Path $repoRoot '../DESIGN.md'
$projectPath = Join-Path $projectRoot 'Amugram.csproj'
$appPath = Join-Path $projectRoot 'App.xaml'
$tokensPath = Join-Path $projectRoot 'Themes/AmugramMobileTokens.xaml'

function Read-XmlDocument([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) {
        throw "Required source file is missing: $Path"
    }

    $document = New-Object System.Xml.XmlDocument
    $document.PreserveWhitespace = $true
    $document.Load((Resolve-Path -LiteralPath $Path))
    return $document
}

function Get-AttributeValue([System.Xml.XmlNode]$Node, [string]$LocalName) {
    foreach ($attribute in $Node.Attributes) {
        if ($attribute.LocalName -eq $LocalName) {
            return $attribute.Value
        }
    }

    return $null
}

function Normalize-ProjectInclude([string]$Include) {
    return $Include.Replace('\', '/').TrimStart('./')
}

function Assert-True([string]$Name, [bool]$Condition) {
    if (-not $Condition) {
        throw "FAIL: $Name"
    }

    Write-Output "PASS: $Name"
}

function Test-PageNameUniqueness([System.Xml.XmlDocument]$Document, [string]$PageName) {
    $xamlNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml'
    $namespaces = New-Object System.Xml.XmlNamespaceManager($Document.NameTable)
    $namespaces.AddNamespace('x', $xamlNamespace)
    $namedElements = $Document.SelectNodes('//*[@x:Name]', $namespaces)
    $seen = @()
    $scopedTemplateNames = New-Object System.Collections.ArrayList

    foreach ($element in $namedElements) {
        $name = $element.GetAttribute('Name', $xamlNamespace)
        $scopeNode = $element.ParentNode
        while ($null -ne $scopeNode -and $scopeNode.LocalName -notin @('DataTemplate', 'ControlTemplate', 'ItemsPanelTemplate')) {
            $scopeNode = $scopeNode.ParentNode
        }

        if ($null -eq $scopeNode) {
            $scopeKey = 'Page'
        }
        else {
            $scopeIndex = -1
            for ($i = 0; $i -lt $scopedTemplateNames.Count; $i++) {
                if ([object]::ReferenceEquals($scopeNode, $scopedTemplateNames[$i])) {
                    $scopeIndex = $i
                    break
                }
            }

            if ($scopeIndex -lt 0) {
                [void]$scopedTemplateNames.Add($scopeNode)
                $scopeIndex = $scopedTemplateNames.Count - 1
            }

            $scopeKey = "Template#$scopeIndex"
        }

        foreach ($previous in $seen) {
            if ($previous.Scope -ceq $scopeKey -and $previous.Name -ceq $name) {
                throw "Duplicate x:Name '$name' in $scopeKey of $PageName."
            }
        }

        $seen += [pscustomobject]@{ Scope = $scopeKey; Name = $name }
    }

    return $namedElements.Count
}

# This manifest mirrors the completed Settings/Auth rows in DESIGN.md's source-only tables.
$pagePaths = @(
    'Views/SignIn/SignInPage.xaml',
    'Views/SettingsPage.xaml',
    'Views/Settings/Phone/SettingsPhoneIntroPage.xaml',
    'Views/Settings/Phone/SettingsPhonePage.xaml',
    'Views/Settings/Phone/SettingsPhoneSentCodePage.xaml',
    'Views/Settings/Password/SettingsPasswordIntroPage.xaml',
    'Views/Settings/Password/SettingsPasswordConfirmPage.xaml',
    'Views/Settings/Password/SettingsPasswordCreatePage.xaml',
    'Views/Settings/Password/SettingsPasswordHintPage.xaml',
    'Views/Settings/Password/SettingsPasswordEmailPage.xaml',
    'Views/Settings/Password/SettingsPasswordDonePage.xaml',
    'Views/Settings/SettingsStickersPage.xaml',
    'Views/Settings/SettingsStickersFeaturedPage.xaml',
    'Views/Settings/SettingsStickersArchivedPage.xaml',
    'Views/Settings/SettingsMasksPage.xaml',
    'Views/Settings/SettingsMasksArchivedPage.xaml',
    'Views/Settings/SettingsVoIPPage.xaml',
    'Views/Settings/Privacy/SettingsPrivacyShowPhonePage.xaml',
    'Views/Settings/SettingsNotificationsExceptionsPage.xaml',
    'Views/Settings/SettingsUsernamePage.xaml',
    'Views/Settings/SettingsBackgroundsPage.xaml',
    'Views/Settings/SettingsShortcutsPage.xaml'
)

$design = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $designPath))
$requiredDesignRows = @(
    '^\| Sign-in \| Views/SignIn/SignInPage\.xaml\(\.cs\) \|',
    '^\| Settings landing \| Views/SettingsPage\.xaml(?:;|\s*\|)',
    '^\| Phone change: `SettingsPhoneIntroPage`, `SettingsPhonePage`, `SettingsPhoneSentCodePage` \|',
    '^\| Two-step password: `SettingsPasswordIntroPage`, `ConfirmPage`, `CreatePage`, `HintPage`, `EmailPage`, `DonePage` \|',
    '^\| Stickers and masks: installed, featured, archived lists \|',
    '^\| VoIP settings \|',
    '^\| Privacy phone / notifications exceptions \|',
    '^\| Username \|',
    '^\| Backgrounds \|',
    '^\| SettingsShortcutsPage \|'
)
foreach ($pattern in $requiredDesignRows) {
    if (-not [regex]::IsMatch($design, $pattern, [System.Text.RegularExpressions.RegexOptions]::Multiline)) {
        throw "The source-only DESIGN.md inventory changed or is missing a required row matching: $pattern"
    }
}

$project = Read-XmlDocument $projectPath
$app = Read-XmlDocument $appPath
$tokens = Read-XmlDocument $tokensPath
$projectItems = $project.SelectNodes("//*[local-name()='Page' or local-name()='Compile'][@Include]")
$tokenKeys = @{}
$xamlNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml'
$tokenNamespaces = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNamespaces.AddNamespace('x', $xamlNamespace)
foreach ($element in $tokens.SelectNodes('//*[@x:Key]', $tokenNamespaces)) {
    $key = $element.GetAttribute('Key', $xamlNamespace)
    $tokenKeys[$key] = $true
}

$tokenDictionarySources = @(
    $app.SelectNodes("//*[local-name()='ResourceDictionary' and @Source]") |
        ForEach-Object { (Get-AttributeValue $_ 'Source') } |
        Where-Object { $_ -match '(^|/)Themes/AmugramMobileTokens\.xaml$' }
)
Assert-True 'App merges the shared mobile-token dictionary once' ($tokenDictionarySources.Count -eq 1)

$missingIncludes = New-Object System.Collections.ArrayList
$xamlTokenReferenceCount = 0
$xamlNameCount = 0
$namesUnique = $true
foreach ($pagePath in $pagePaths) {
    $pageFile = Join-Path $projectRoot $pagePath
    $codeBehindPath = [IO.Path]::ChangeExtension($pagePath, '.xaml.cs')
    $codeBehindFile = Join-Path $projectRoot $codeBehindPath
    $pageInclude = Normalize-ProjectInclude $pagePath
    $codeInclude = Normalize-ProjectInclude $codeBehindPath
    $pageCount = 0
    $compileCount = 0

    foreach ($item in $projectItems) {
        $include = Normalize-ProjectInclude (Get-AttributeValue $item 'Include')
        if ($item.LocalName -eq 'Page' -and [string]::Equals($include, $pageInclude, [StringComparison]::OrdinalIgnoreCase)) {
            $pageCount++
        }
        elseif ($item.LocalName -eq 'Compile' -and [string]::Equals($include, $codeInclude, [StringComparison]::OrdinalIgnoreCase)) {
            $compileCount++
        }
    }

    $pageDocument = Read-XmlDocument $pageFile
    if (-not (Test-Path -LiteralPath $codeBehindFile)) {
        throw "Code-behind file for $pagePath is missing: $codeBehindPath"
    }

    $pageXml = $pageDocument.OuterXml
    $references = @(
        [regex]::Matches($pageXml, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[\w]+)') |
            ForEach-Object { $_.Groups[1].Value } |
            Select-Object -Unique
    )
    foreach ($reference in $references) {
        if (-not $tokenKeys.ContainsKey($reference)) {
            throw "$pagePath refers to missing merged mobile token '$reference'."
        }
    }

    $nameCount = Test-PageNameUniqueness $pageDocument $pagePath
    $xamlNameCount += $nameCount
    $xamlTokenReferenceCount += $references.Count

    if ($pageCount -ne 1 -or $compileCount -ne 1) {
        [void]$missingIncludes.Add("$pagePath (Page=$pageCount, Compile=$compileCount)")
    }
}

if ($missingIncludes.Count -gt 0) {
    throw "Page/Compile includes must occur exactly once:`n$($missingIncludes -join "`n")"
}

$tokenDictionaryRelative = 'Themes/AmugramMobileTokens.xaml'
$tokenPageCount = 0
foreach ($item in $projectItems) {
    if ($item.LocalName -eq 'Page' -and [string]::Equals((Normalize-ProjectInclude (Get-AttributeValue $item 'Include')), $tokenDictionaryRelative, [StringComparison]::OrdinalIgnoreCase)) {
        $tokenPageCount++
    }
}
Assert-True 'Every listed page and code-behind has one project include' ($missingIncludes.Count -eq 0)
Assert-True 'Shared mobile-token dictionary is also compiled as one Page' ($tokenPageCount -eq 1)
Assert-True 'Every listed XAML file has unique x:Name values within its XAML namescopes' $namesUnique
Assert-True 'Mobile-token references in the batch resolve through the merged dictionary' ($xamlTokenReferenceCount -gt 0)

$projectText = [IO.File]::ReadAllText($projectPath)
Assert-True 'Project minimum platform remains Windows 10 15063' ($projectText -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>')
Write-Output "PASS: source-only preflight completed for $($pagePaths.Count) Settings/Auth XAML pages; no build, install, or account operations were performed."
