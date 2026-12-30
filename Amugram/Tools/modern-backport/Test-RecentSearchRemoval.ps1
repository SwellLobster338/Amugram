$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Collections/SearchChatsCollection.cs'))
$start=$source.IndexOf('public void RemoveRecentChat(');$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1;while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++}
$stub=@'
using System;using System.Linq;using System.Collections.Generic;
public class Chat{public long Id;}public class SearchResult{public Chat Chat;}
public class Probe{private string _query;private List<object> _local=new List<object>();private List<long> _chats=new List<long>();
'@
$test=@'
 public static void Run(){var p=new Probe();p._local.Add(new SearchResult{Chat=new Chat{Id=1}});p._local.Add(new SearchResult{Chat=new Chat{Id=2}});p._local.Add(new SearchResult());p._chats.AddRange(new long[]{1,2});p.RemoveRecentChat(1);if(p._local.Count!=2||p._chats.Contains(1)||!p._chats.Contains(2))throw new Exception("Single recent removal cleared unrelated entries");p._query="query";p.RemoveRecentChat(2);if(p._local.Count!=2)throw new Exception("Live query results removed");}
}
'@
$compiler = 'E:\amugram\VS2022Community\MSBuild\Current\Bin\Roslyn\csc.exe'
if (-not (Test-Path $compiler)) { throw 'Roslyn csc.exe is required for the C# 7 source probe' }
$sourceFile = Join-Path $env:TEMP "Test-RecentSearchRemoval-$PID.cs"
$assemblyFile = Join-Path $env:TEMP "Test-RecentSearchRemoval-$PID.dll"
try {
    [IO.File]::WriteAllText($sourceFile, $stub + $source.Substring($start,$end-$start) + $test)
    & $compiler /nologo /langversion:7.3 /target:library "/out:$assemblyFile" $sourceFile
    if ($LASTEXITCODE -ne 0) { throw 'Recent search source probe compilation failed' }
    $probeAssembly = [Reflection.Assembly]::LoadFrom($assemblyFile)
    $probeAssembly.GetType('Probe').GetMethod('Run').Invoke($null, @())
}
finally {
    Remove-Item -LiteralPath $sourceFile, $assemblyFile -Force -ErrorAction SilentlyContinue
}
'PASS: actual recent-search removal deletes only the selected chat and leaves live-query results and other recents intact.'
