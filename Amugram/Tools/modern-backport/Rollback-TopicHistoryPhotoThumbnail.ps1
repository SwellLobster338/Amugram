param([string]$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path)
$ErrorActionPreference = 'Stop'
$path = Join-Path $ProjectRoot 'Amugram/Views/Popups/TopicHistoryPopup.cs'
$text = [IO.File]::ReadAllText($path)

$template = "            _items.ItemTemplate = (DataTemplate)XamlReader.Load(`"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><Border Background='{ThemeResource SystemControlBackgroundListLowBrush}' CornerRadius='8' Padding='12' Margin='0,4' HorizontalAlignment='{Binding Alignment}'><StackPanel><Image Source='{Binding Thumbnail}' Visibility='{Binding ThumbnailVisibility}' Height='144' MaxWidth='320' Stretch='UniformToFill' HorizontalAlignment='Left'/><TextBlock Text='{Binding Text}' TextWrapping='Wrap' Margin='0,4,0,0'/><TextBlock Text='{Binding Footer}' FontSize='12' Opacity='0.6' Margin='0,6,0,0'/></StackPanel></Border></DataTemplate>`");"
$basicTemplate = "            _items.ItemTemplate = (DataTemplate)XamlReader.Load(`"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><Border Background='{ThemeResource SystemControlBackgroundListLowBrush}' CornerRadius='8' Padding='12' Margin='0,4' HorizontalAlignment='{Binding Alignment}'><StackPanel><TextBlock Text='{Binding Text}' TextWrapping='Wrap'/><TextBlock Text='{Binding Footer}' FontSize='12' Opacity='0.6' Margin='0,6,0,0'/></StackPanel></Border></DataTemplate>`");"
if (-not $text.Contains($template)) { throw 'Rollback stopped: thumbnail row template was not found.' }
$text = $text.Replace($template, $basicTemplate)
$text = [regex]::Replace($text, '(?m)^\s*public ImageSource Thumbnail \{ get; set; \}\r?\n\s*public Visibility ThumbnailVisibility \{ get; set; \}\r?\n', "`r`n")
$text = [regex]::Replace($text, '(?m)^\s*var thumbnail = GetCachedMediaThumbnail\(message\);\r?\n\s*rows\.Add\(new HistoryRow \{ Message = message, Text = kind \+ text, Footer = DateTimeOffset\.FromUnixTimeSeconds\(message\.Date\)\.LocalDateTime\.ToString\("g"\) \+ state, Alignment = message\.IsOutgoing \? HorizontalAlignment\.Right : HorizontalAlignment\.Left, Thumbnail = thumbnail, ThumbnailVisibility = thumbnail == null \? Visibility\.Collapsed : Visibility\.Visible \}\);', '                rows.Add(new HistoryRow { Message = message, Text = kind + text, Footer = DateTimeOffset.FromUnixTimeSeconds(message.Date).LocalDateTime.ToString("g") + state, Alignment = message.IsOutgoing ? HorizontalAlignment.Right : HorizontalAlignment.Left });')
$text = [regex]::Replace($text, '(?s)\s*private ImageSource GetCachedMediaThumbnail\(Message message\)\s*\{.*?\r?\n        \}\r?\n(?=        private bool BelongsToChat)', "`r`n")
$text = $text.Replace("using Windows.UI.Xaml.Media;`r`nusing Windows.UI.Xaml.Media.Imaging;`r`n", '')
$text = $text.Replace('Closed += (s, e) => { ++_generation; _attachment = null; _aggregator?.Unsubscribe(this); _items.ItemsSource = null; };', 'Closed += (s, e) => { ++_generation; _attachment = null; _aggregator?.Unsubscribe(this); };')
[IO.File]::WriteAllText($path, $text, [Text.UTF8Encoding]::new($false))
'Rolled back TopicHistoryPopup cached media thumbnails.'
