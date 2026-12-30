param([string]$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path)
$ErrorActionPreference = 'Stop'
$path = Join-Path $ProjectRoot 'Amugram/Views/Popups/TopicHistoryPopup.cs'
$text = [IO.File]::ReadAllText($path)
$richTemplate = "            _items.ItemTemplate = (DataTemplate)XamlReader.Load(`"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:common='using:Amugram.Common'><Border Background='{ThemeResource SystemControlBackgroundListLowBrush}' CornerRadius='8' Padding='12' Margin='0,4' HorizontalAlignment='{Binding Alignment}'><StackPanel><Image Source='{Binding Thumbnail}' Visibility='{Binding ThumbnailVisibility}' Height='144' MaxWidth='320' Stretch='UniformToFill' HorizontalAlignment='Left'/><TextBlock common:TextBlockHelper.FormattedText='{Binding Formatted}' TextWrapping='Wrap' Margin='0,4,0,0'/><TextBlock Text='{Binding Footer}' FontSize='12' Opacity='0.6' Margin='0,6,0,0'/></StackPanel></Border></DataTemplate>`");"
$plainTemplate = "            _items.ItemTemplate = (DataTemplate)XamlReader.Load(`"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><Border Background='{ThemeResource SystemControlBackgroundListLowBrush}' CornerRadius='8' Padding='12' Margin='0,4' HorizontalAlignment='{Binding Alignment}'><StackPanel><Image Source='{Binding Thumbnail}' Visibility='{Binding ThumbnailVisibility}' Height='144' MaxWidth='320' Stretch='UniformToFill' HorizontalAlignment='Left'/><TextBlock Text='{Binding Text}' TextWrapping='Wrap' Margin='0,4,0,0'/><TextBlock Text='{Binding Footer}' FontSize='12' Opacity='0.6' Margin='0,6,0,0'/></StackPanel></Border></DataTemplate>`");"
if (-not $text.Contains($richTemplate)) { throw 'Rollback stopped: rich template was not found.' }
$text = $text.Replace($richTemplate, $plainTemplate)
$text = [regex]::Replace($text, '(?m)^\s*public FormattedText Formatted \{ get; set; \}\r?\n', '')
$text = $text.Replace('Text = kind + text, Formatted = CreateDisplayText(kind, caption, text), Footer =', 'Text = kind + text, Footer =')
$text = [regex]::Replace($text, '(?s)\s*private static FormattedText CreateDisplayText\(string prefix, FormattedText caption, string plainText\)\s*\{.*?\r?\n        \}\r?\n(?=        private ImageSource GetCachedMediaThumbnail)', "`r`n")
[IO.File]::WriteAllText($path, $text, [Text.UTF8Encoding]::new($false))
'Rolled back TopicHistoryPopup rich caption rendering; cached thumbnails remain.'
