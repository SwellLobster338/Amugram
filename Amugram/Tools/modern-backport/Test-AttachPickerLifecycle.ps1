$ErrorActionPreference = 'Stop'

function Read-Method([string]$path, [string]$signature) {
    $source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $path))
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing production method: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Missing method body: $signature" }

    $depth = 0
    $end = $open
    while ($end -lt $source.Length) {
        if ($source[$end] -eq '{') { $depth++ }
        elseif ($source[$end] -eq '}') { $depth-- }
        $end++
        if ($depth -eq 0) { break }
    }
    if ($depth -ne 0) { throw "Unbalanced method body: $signature" }
    return $source.Substring($start, $end - $start)
}

$unchecked = Read-Method '../../Amugram/Controls/AttachPickerFlyout.xaml.cs' 'private void CheckBox_Unchecked('
$checked = Read-Method '../../Amugram/Controls/AttachPickerFlyout.xaml.cs' 'private void CheckBox_Checked('
$loaded = Read-Method '../../Amugram/Controls/AttachPickerFlyout.xaml.cs' 'private void CheckBox_Loaded('

$harness = @"
using System;
using System.Collections.Generic;

public sealed class RoutedEventArgs : EventArgs { }
public class FrameworkElement { public object DataContext { get; set; } }
public sealed class CheckBox : FrameworkElement
{
    private bool? _isChecked = false;
    public event EventHandler<RoutedEventArgs> Checked;
    public event EventHandler<RoutedEventArgs> Unchecked;
    public bool? IsChecked
    {
        get { return _isChecked; }
        set
        {
            if (_isChecked == value) return;
            _isChecked = value;
            if (value == true) Checked?.Invoke(this, new RoutedEventArgs());
            else Unchecked?.Invoke(this, new RoutedEventArgs());
        }
    }
}
public sealed class StorageMedia { }
public sealed class MediaSelectedItemsEventArgs : EventArgs
{
    public IList<StorageMedia> SelectedItems { get; private set; }
    public MediaSelectedItemsEventArgs(IList<StorageMedia> items) { SelectedItems = items; }
}
public sealed class AttachPickerProbe
{
    private readonly List<StorageMedia> SelectedItems = new List<StorageMedia>();
    public event EventHandler<MediaSelectedItemsEventArgs> ItemSelectionChanged;
    $unchecked
    $checked
    $loaded

    private void Wire(CheckBox checkBox)
    {
        checkBox.Checked += CheckBox_Checked;
        checkBox.Unchecked += CheckBox_Unchecked;
    }

    public static void Run()
    {
        var picker = new AttachPickerProbe();
        var first = new StorageMedia();
        var selectedAfterRecycle = new StorageMedia();
        var notSelected = new StorageMedia();
        picker.SelectedItems.Add(first);
        picker.SelectedItems.Add(selectedAfterRecycle);

        // A virtualized checkbox previously displaying 'first' is reused for
        // another already selected item. Loading must preserve that selection.
        var recycled = new CheckBox { DataContext = first, IsChecked = true };
        picker.Wire(recycled);
        recycled.DataContext = selectedAfterRecycle;
        picker.CheckBox_Loaded(recycled, new RoutedEventArgs());
        if (recycled.IsChecked != true || !picker.SelectedItems.Contains(selectedAfterRecycle))
            throw new Exception("Recycled checkbox load removed or hid a selected media item");
        if (picker.SelectedItems.Count != 2)
            throw new Exception("Restoring a checked item duplicated the selection");

        // A stale checked visual for an unselected item must be cleared without
        // changing unrelated selections.
        var stale = new CheckBox { DataContext = notSelected, IsChecked = true };
        picker.Wire(stale);
        picker.CheckBox_Loaded(stale, new RoutedEventArgs());
        if (stale.IsChecked != false || picker.SelectedItems.Count != 2)
            throw new Exception("Stale checkbox state changed the selected media set");

        // Simulate a stale unchecked visual for an item still in the selection.
        var staleUnchecked = new CheckBox { DataContext = selectedAfterRecycle, IsChecked = false };
        picker.Wire(staleUnchecked);
        picker.CheckBox_Loaded(staleUnchecked, new RoutedEventArgs());
        if (staleUnchecked.IsChecked != true || picker.SelectedItems.Count != 2)
            throw new Exception("Restoring selection from an unchecked visual duplicated or lost the item");

        staleUnchecked.IsChecked = false;
        if (picker.SelectedItems.Count != 1 || picker.SelectedItems.Contains(selectedAfterRecycle))
            throw new Exception("User uncheck did not remove exactly the selected item");
        if (!picker.SelectedItems.Contains(first))
            throw new Exception("User uncheck removed an unrelated media item");
    }
}
"@

Add-Type -TypeDefinition $harness -CompilerOptions '/nowarn:0067'
[AttachPickerProbe]::Run()
Write-Output 'PASS: recycled gallery checkboxes restore the current item state, preserve selection, and keep check/uncheck updates idempotent.'
