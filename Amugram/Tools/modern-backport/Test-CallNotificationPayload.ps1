$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/Toast.cs'))
function Read-Method([string]$name) {
    $start = $source.IndexOf('        ' + $name)
    if ($start -lt 0) { throw "Method missing: $name" }
    $open = $source.IndexOf('{', $start); $end = $open + 1; $depth = 1
    while ($depth -gt 0) {
        if ($source[$end] -eq '{') { $depth++ }
        if ($source[$end] -eq '}') { $depth-- }
        $end++
    }
    return $source.Substring($start, $end-$start)
}
$methods = (Read-Method 'internal static string LocalImageUri') + (Read-Method 'private static string EscapeXml') + (Read-Method 'internal static string IncomingCallPayload')
$test = @'
 public static void Run() {
  var root = @"C:\app\LocalState";
  var uri = LocalImageUri(root + @"\2\profile_photos\A&B.png", root);
  if (uri != "ms-appdata:///local/2/profile_photos/A%26B.png") throw new Exception("Wrong account or unescaped image path");
  if (LocalImageUri(@"C:\app\LocalStateOther\photo.png", root) != "" || LocalImageUri(root+@"\..\secret.png",root) != "") throw new Exception("External image path allowed");
  var doc = new System.Xml.XmlDocument();
  doc.LoadXml(IncomingCallPayload(2,42,"A<&' B",uri,"Incoming","Answer","Decline"));
  if (doc.DocumentElement.GetAttribute("scenario") != "incomingCall" || doc.SelectSingleNode("//text").InnerText != "A<&' B") throw new Exception("Wrong scenario or XML escaping");
  var answer = (System.Xml.XmlElement)doc.SelectSingleNode("//action[@activationType='foreground']");
  var decline = (System.Xml.XmlElement)doc.SelectSingleNode("//action[@activationType='background']");
  if (answer.GetAttribute("arguments") != "action=answerCall&call_id=42&session=2" || decline.GetAttribute("arguments") != "action=declineCall&call_id=42&session=2") throw new Exception("Call action routing lost account/call identity");
  if (((System.Xml.XmlElement)doc.SelectSingleNode("//audio")).GetAttribute("loop") != "true") throw new Exception("Ringtone does not loop");
  doc.LoadXml(IncomingCallPayload(2,42,"Amugram","","Incoming","Answer","Decline"));
  if (doc.SelectNodes("//image").Count != 0) throw new Exception("Locked notification retained caller image");
 }
}
'@
Add-Type -TypeDefinition ('using System;using System.IO;using System.Linq;public class CallPayloadTest {' + $methods + $test)
[CallPayloadTest]::Run()
Write-Output 'PASS: local image URI preserves account and escapes paths; outside paths rejected; incoming-call XML, foreground answer/background decline, session/call IDs, looping ringtone and redacted image.'
