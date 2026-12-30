$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Views/Chats'
[xml]$xaml = Get-Content -Raw (Join-Path $root 'ChatSharedMediaView.xaml')
$code = Get-Content -Raw (Join-Path $root 'ChatSharedMediaView.xaml.cs')
$vm = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/Chats/ChatSharedMediaViewModel.cs')
$panel = $xaml.SelectSingleNode("//*[@*[local-name()='Name' and namespace-uri()='http://schemas.microsoft.com/winfx/2006/xaml']='FilesLoadState']")
if (!$panel -or $panel.GetAttribute('Grid.RowSpan') -ne '2') { throw 'Files load feedback must cover the content area below search.' }
$ring = $panel.SelectSingleNode("./*[local-name()='ProgressRing' and @*[local-name()='Name']='FilesLoadingRing']")
if (!$ring) { throw 'Files loading ring missing' }
$retry = $panel.SelectSingleNode("./*[local-name()='Button']")
if (!$retry -or !$retry.GetAttribute('Visibility').Contains('ViewModel.Files.HasLoadError') -or $retry.GetAttribute('Click') -ne 'RetryMedia_Click') { throw 'Files failure must show an in-place retry.' }
if (!$code.Contains('var filesSelected = _selectedModernTab == null && ReferenceEquals(Header.SelectedItem, _filesHeader);')) { throw 'Files selected state must follow the actual selected header object.' }
if (!$code.Contains('private void EnsureSelectedLegacyCollection()') -or !$code.Contains('if (ReferenceEquals(Header.SelectedItem, _filesHeader))') -or !$code.Contains('if (viewModel.Files == null) viewModel.Find(new SearchMessagesFilterDocument(), null);')) { throw 'Selected Files header must create its collection by identity.' }
if (!$code.Contains('StartupDiagnostics.Trace("shared.filesState " + filesStateTrace);')) { throw 'Files selection/load state must be traceable.' }
if (!$vm.Contains('Files = new MediaCollection(ProtoService, chat.Id, document, query);') -or !$vm.Contains('RaisePropertyChanged(() => Files);')) { throw 'Files Find path must publish the created collection to the view.' }
Write-Output 'Shared files null/loading/error state and selected-header checks passed'
