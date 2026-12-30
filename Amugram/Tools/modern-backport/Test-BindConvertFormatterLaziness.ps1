$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Converters/BindConvert.cs'
$source = [IO.File]::ReadAllText($sourcePath)
$cellPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml.cs'
$cellSource = [IO.File]::ReadAllText($cellPath)

foreach ($name in @(
    'LongDate', 'LongTime', 'MonthFull', 'MonthAbbreviatedDay', 'MonthFullYear',
    'DayMonthFull', 'DayMonthFullYear', 'MonthAbbreviatedYear', 'DayMonthAbbreviatedYear')) {
    if ($source -notmatch "public DateTimeFormatter $name => _\w+\.Value;") {
        throw "Expected $name to use a lazy formatter backing field."
    }
    if ($source -match "$name\s*=\s*new DateTimeFormatter") {
        throw "$name must not be constructed eagerly in BindConvert's constructor."
    }
}

if ($source -notmatch 'ShortDate = new DateTimeFormatter\("shortdate"\);' -or
    $source -notmatch 'ShortTime = new DateTimeFormatter\("shorttime"\);') {
    throw 'Common short date/time formatters must remain immediately available.'
}

if ($cellSource -notmatch 'private string UpdateTimeLabel\(Message message\)\s*\{\s*return BindConvert\.Current\.DateExtended\(message\.Date\);') {
    throw 'ChatCell must keep using the normal DateExtended formatter path.'
}

'PASS: chat date/time formatter startup constructs only the common short formatters; uncommon formatters are lazy and keep the same public API.'
